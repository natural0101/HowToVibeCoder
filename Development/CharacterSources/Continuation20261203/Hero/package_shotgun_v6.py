"""Prepare posed review scene, baked preview GLB, skeletal GLB, exporter-derived profile.
No renderer is invoked. Original frozen_v3 is read-only.
"""
from pathlib import Path
import bpy,json,struct,math,hashlib
from mathutils import Matrix,Vector,Quaternion
from mathutils.bvhtree import BVHTree
S=Path(__file__).parent;G=S/'grip_candidate';O=G/'review_shotgun_v6';O.mkdir(exist_ok=True)
bpy.ops.wm.open_mainfile(filepath=str(O/'Hero_Shotgun_ReweightedPose.blend'));rig=bpy.data.objects['Armature'];gun=bpy.data.objects['Shotgun_SawedOff_90s'];scene=bpy.context.scene
scene.frame_start=1;scene.frame_end=2;scene.frame_set(1)
deliver=[o for o in bpy.data.objects if o.name.startswith('MODULE_') or o==rig or o==gun or o.name.startswith('Socket_')]
camera_specs=[{'name':'Grip_LeftFront','position':[-.62,-.80,1.52],'target':[-.04,-.235,1.27],'ortho':.56},{'name':'Grip_RightFront','position':[.57,-.72,1.48],'target':[-.04,-.235,1.27],'ortho':.56}]
for spec in camera_specs:
 if spec['name'] in bpy.data.objects:bpy.data.objects.remove(bpy.data.objects[spec['name']],do_unlink=True)
 cam=bpy.data.cameras.new(spec['name']);obj=bpy.data.objects.new(spec['name'],cam);scene.collection.objects.link(obj);obj.location=Vector(spec['position']);obj.rotation_euler=(Vector(spec['target'])-obj.location).to_track_quat('-Z','Y').to_euler();cam.type='ORTHO';cam.ortho_scale=spec['ortho'];cam.clip_start=.01;cam.clip_end=30
scene.camera=bpy.data.objects['Grip_LeftFront']
vs=[gun.matrix_world@v.co for v in gun.data.vertices];tree=BVHTree.FromPolygons(vs,[tuple(f.vertices) for f in gun.data.polygons]);deps=bpy.context.evaluated_depsgraph_get();contacts=[]
for short in ['L','R']:
 o=bpy.data.objects['MODULE_Hand_'+short];eo=o.evaluated_get(deps);me=eo.to_mesh();stats={};negative=[]
 for v in me.vertices:
  p=eo.matrix_world@v.co;q,n,_,dist=tree.find_nearest(p);group=max(o.data.vertices[v.index].groups,key=lambda g:g.weight);bn=o.vertex_groups[group.group].name;a=stats.setdefault(bn,{'vertices':0,'within3mm':0,'deeper2mm':0,'maxDepth':0.});a['vertices']+=1
  if dist<.003:a['within3mm']+=1
  if (p-q).dot(n)<0:
   a['maxDepth']=max(a['maxDepth'],dist)
   if dist>.002:a['deeper2mm']+=1;negative.append(v.index)
 contacts.append({'side':short,'deeper2mm':len(negative),'groups':stats});eo.to_mesh_clear()
# Preserve the actual articulated scene. Keyed pose provides a portable glTF action.
basis={b.name:b.matrix_basis.copy() for b in rig.pose.bones}
locals={b.name:(b.parent.matrix.inverted()@b.matrix if b.parent else b.matrix.copy()) for b in rig.pose.bones}
for b in rig.pose.bones:
 b.rotation_mode='QUATERNION';b.matrix_basis=basis[b.name]
 for frame in [1,2]:
  for prop in ['location','rotation_quaternion','scale']:b.keyframe_insert(data_path=prop,frame=frame,group=b.name)
if rig.animation_data and rig.animation_data.action:rig.animation_data.action.name='Shotgun_Equipped_Review'
scene.frame_set(1);bpy.context.view_layer.update()
bpy.ops.wm.save_as_mainfile(filepath=str(O/'Hero_Shotgun_Review.blend'))
bpy.ops.object.select_all(action='DESELECT')
for o in deliver:o.select_set(True)
bpy.context.view_layer.objects.active=rig
bpy.ops.export_scene.gltf(filepath=str(O/'Hero_Shotgun_Rigged.glb'),export_format='GLB',use_selection=True,export_yup=True,export_skins=True,export_animations=True,export_frame_range=True,export_force_sampling=True,export_def_bones=False)
def glb(path):
 raw=path.read_bytes();length=struct.unpack_from('<I',raw,12)[0];doc=json.loads(raw[20:20+length]);off=20+length;return doc,raw[off+8:]
doc,buf=glb(O/'Hero_Shotgun_Rigged.glb');rest,_=glb(G/'rig_rest_v6/Hero_Fingers.glb');restnodes={n.get('name'):n for n in rest['nodes']}
def quat(n):
 x,y,z,w=n.get('rotation',[0,0,0,1]);return Quaternion((w,x,y,z))
def first(accessor):
 a=doc['accessors'][accessor];view=doc['bufferViews'][a['bufferView']];return struct.unpack_from('<4f',buf,view.get('byteOffset',0)+a.get('byteOffset',0))
exported={}
for anim in doc.get('animations',[]):
 for c in anim['channels']:
  if c['target']['path']!='rotation':continue
  n=doc['nodes'][c['target']['node']]['name'];x,y,z,w=first(anim['samplers'][c['sampler']]['output']);exported[n]=Quaternion((w,x,y,z))
profile=[];errors=[];plainerrors=[];C=Matrix.Rotation(math.pi/2,3,'X')
for name,qpose in exported.items():
 if name not in basis:continue
 qr=quat(restnodes[name]);delta=qr.inverted()@qpose
 qraw=basis[name].to_quaternion();plainerrors.append(abs(delta.rotation_difference(qraw).angle))
 reconstructed=qr@delta;error=min(abs(reconstructed.rotation_difference(qpose).angle),abs(2*math.pi-reconstructed.rotation_difference(qpose).angle));errors.append(error)
 profile.append({'bone':name,'rotationDeltaUnity':{'x':delta.x,'y':-delta.y,'z':-delta.z,'w':delta.w}})
assert len(profile)==49,('Missing exported rotations',len(profile))
# Export baked evaluated meshes as a static assembled preview for viewers without actions.
deps=bpy.context.evaluated_depsgraph_get();baked=[]
for o in deliver:
 if o.type!='MESH':continue
 me=bpy.data.meshes.new_from_object(o.evaluated_get(deps),depsgraph=deps);copy=bpy.data.objects.new('POSED_'+o.name,me);scene.collection.objects.link(copy);copy.matrix_world=o.matrix_world.copy();baked.append(copy)
bpy.ops.object.select_all(action='DESELECT')
for o in baked:o.select_set(True)
bpy.context.view_layer.objects.active=baked[0]
bpy.ops.export_scene.gltf(filepath=str(O/'Hero_Shotgun_PosedPreview.glb'),export_format='GLB',use_selection=True,export_yup=True,export_skins=False,export_animations=False)
for o in baked:bpy.data.objects.remove(o,do_unlink=True)
report={'status':'ROOT_VISUAL_REVIEW_REQUIRED','sourceBlend':str(O/'Hero_Shotgun_ReweightedPose.blend'),'contacts':contacts,'cameras':camera_specs,'profileRotationCount':len(profile),'maxExporterReconstructionErrorRadians':max(errors),'maxRawBasisDifferenceRadians':max(plainerrors),'rotations':profile,'weaponWorldBlender':[list(r) for r in gun.matrix_world],'frozenV3sha256':hashlib.sha256((S/'frozen_v3/Hero_Modular.glb').read_bytes()).hexdigest()}
(O/'Shotgun_Review_Profile.json').write_text(json.dumps(report,indent=2));print('PACKAGED',json.dumps({'contacts':[{k:v for k,v in c.items() if k!='groups'} for c in contacts],'rotations':len(profile),'exportError':max(errors),'basisDifference':max(plainerrors),'output':str(O)}))
