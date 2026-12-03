"""Portable skeletal support-pose action and exporter-derived Unity deltas."""
from pathlib import Path
import bpy,json,struct,math,hashlib
from mathutils import Quaternion
O=Path(__file__).parent;P=O.parents[1]/'ShotgunPose';P.mkdir(exist_ok=True)
source=O/'Hero_SupportGrip_ContactPreview.blend';bpy.ops.wm.open_mainfile(filepath=str(source));sc=bpy.context.scene;sc.frame_set(1);rig=bpy.data.objects['Armature']
assert rig.animation_data is None
basis={b.name:b.matrix_basis.copy() for b in rig.pose.bones};gun=bpy.data.objects['Shotgun_SawedOff_90s'];weapon=[list(r) for r in gun.matrix_world]
# Export scratch state carries only the freshly authored action. The frozen
# source blend still retains the previous action as historical editable data.
for action in list(bpy.data.actions):bpy.data.actions.remove(action)
for b in rig.pose.bones:
    b.rotation_mode='QUATERNION';b.matrix_basis=basis[b.name]
    for frame in [1,2]:
        for prop in ['location','rotation_quaternion','scale']:b.keyframe_insert(data_path=prop,frame=frame,group=b.name)
rig.animation_data.action.name='Shotgun_SupportGrip16';sc.frame_start=1;sc.frame_end=2;sc.frame_set(1)
error=max(abs(b.matrix_basis[i][j]-basis[b.name][i][j]) for b in rig.pose.bones for i in range(4) for j in range(4));assert error<1e-6,error
bpy.ops.wm.save_as_mainfile(filepath=str(P/'Hero_SupportGrip16_Animated.blend'))
bpy.ops.object.select_all(action='DESELECT')
for ob in bpy.data.objects:
    if ob==rig or ob.name.startswith(('MODULE_','Socket_')):ob.select_set(True)
bpy.context.view_layer.objects.active=rig
out=P/'Hero_SupportGrip16_Animated.glb'
bpy.ops.export_scene.gltf(filepath=str(out),export_format='GLB',use_selection=True,export_yup=True,export_skins=True,export_animations=True,export_frame_range=True,export_force_sampling=True,export_def_bones=False)
def read(path):
    raw=path.read_bytes();ln=struct.unpack_from('<I',raw,12)[0];doc=json.loads(raw[20:20+ln]);return doc,raw[28+ln:]
doc,buf=read(out);rest,_=read(O.parents[1]/'Neutral/Hero_FullShirt14.glb');restnodes={n.get('name'):n for n in rest['nodes']}
assert len(doc['animations'])==1 and doc['animations'][0]['name']=='Shotgun_SupportGrip16',[a.get('name') for a in doc['animations']]
def qnode(n):
    x,y,z,w=n.get('rotation',[0,0,0,1]);return Quaternion((w,x,y,z))
rows=[]
for ch in doc['animations'][0]['channels']:
    if ch['target']['path']!='rotation':continue
    name=doc['nodes'][ch['target']['node']]['name']
    if name not in basis:continue
    sampler=doc['animations'][0]['samplers'][ch['sampler']];a=doc['accessors'][sampler['output']];v=doc['bufferViews'][a['bufferView']]
    x,y,z,w=struct.unpack_from('<4f',buf,v.get('byteOffset',0)+a.get('byteOffset',0));q=Quaternion((w,x,y,z));qr=qnode(restnodes[name]);delta=qr.inverted()@q
    rows.append({'bone':name,'rotationDeltaUnity':{'x':delta.x,'y':-delta.y,'z':-delta.z,'w':delta.w},'reconstructionAngularError':float((qr@delta).rotation_difference(q).angle)})
assert len(rows)==49
r={'status':'ROOT_VISUAL_REVIEW_PENDING_NOT_INSTALLED','sourceSHA256':hashlib.sha256(source.read_bytes()).hexdigest(),'neutralGLB':'../Neutral/Hero_FullShirt14.glb','neutralGLBSHA256':hashlib.sha256((O.parents[1]/'Neutral/Hero_FullShirt14.glb').read_bytes()).hexdigest(),'animatedGLBSHA256':hashlib.sha256(out.read_bytes()).hexdigest(),'bones':49,'skinCount':len(doc['skins']),'animationCount':len(doc['animations']),'keyedBasisMaxDelta':error,'rotations':rows,'weaponWorldBlender':weapon,'geometryChange':False}
(P/'Shotgun_SupportGrip16_Profile.json').write_text(json.dumps(r,indent=2));print(json.dumps({k:v for k,v in r.items() if k not in ['rotations','weaponWorldBlender']}))
