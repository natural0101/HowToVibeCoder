"""CPU-only canonical Idle delta retarget; immutable reviewed neutral geometry."""
from pathlib import Path
import bpy,json,math,hashlib,struct,shutil
from mathutils import Matrix,Quaternion
S=Path(__file__).parent;BASE=S.parent/'models/candidates';SOURCE=BASE/'viktoria_optimized_v5b_20261203';O=BASE/'viktoria_idle49_v1_20261203';O.mkdir(exist_ok=True)
CANON=Path('C:/Users/se-20/.gemini/antigravity/scratch/HowToVibeCoder_Unity/Assets/Models/Floor4_Characters/f4_hr_viktoria.glb')
sha=lambda p:hashlib.sha256(p.read_bytes()).hexdigest()
from io_scene_gltf2.blender.exp.primitive_extract import PrimitiveCreator
fn=PrimitiveCreator._PrimitiveCreator__get_bone_data;assert .0001 in fn.__code__.co_consts
fn.__code__=fn.__code__.replace(co_consts=tuple(1e-8 if isinstance(c,float) and c==.0001 else c for c in fn.__code__.co_consts))
bpy.ops.wm.read_factory_settings(use_empty=True);bpy.ops.import_scene.gltf(filepath=str(CANON));old=next(o for o in bpy.data.objects if o.type=='ARMATURE');action=old.animation_data.action
assert action.name=='Idle';start,end=map(int,action.frame_range);fps=bpy.context.scene.render.fps;bpy.context.scene.frame_set(start)
base={p.name:p.matrix_basis.to_quaternion().copy() for p in old.pose.bones};rest={b.name:b.matrix_local.to_quaternion().copy() for b in old.data.bones}
samples=[];maxangles={p.name:0 for p in old.pose.bones};translations=0.;scales=0.
for frame in range(start,end+1):
 bpy.context.scene.frame_set(frame);row={}
 for p in old.pose.bones:
  q=p.matrix_basis.to_quaternion()@base[p.name].inverted();q.normalize()
  if q.w<0:q.negate()
  world=rest[p.name]@q@rest[p.name].inverted();world.normalize();row[p.name]=list(world)
  maxangles[p.name]=max(maxangles[p.name],math.degrees(q.angle));translations=max(translations,p.matrix_basis.to_translation().length);scales=max(scales,max(abs(x-1) for x in p.matrix_basis.to_scale()))
 samples.append({'frame':frame,'rotationsArmatureSpace':row})
assert translations<1e-6 and scales<1e-5,(translations,scales)
moving=[n for n,a in maxangles.items() if a>.0001]
source={'canonicalGlb':str(CANON),'canonicalSha256':sha(CANON),'fps':fps,'frames':[start,end],'durationSeconds':(end-start)/fps,'movingBones':moving,'maxDeltaDegrees':maxangles,'samples':samples,
 'method':'Remove canonical first-frame local rotation; conjugate bone delta through canonical armature-rest rotation, then into target rest axes. No source static offset copied.'}
(O/'canonical_idle_samples.json').write_text(json.dumps(source,indent=2))
reports=[]
for lod in [0,1,2]:
 bpy.ops.wm.open_mainfile(filepath=str(SOURCE/f'Viktoria_LOD{lod}.blend'));rig=bpy.data.objects['Armature'];rig.animation_data_clear()
 for p in rig.pose.bones:p.matrix_basis.identity()
 for a in list(bpy.data.actions):bpy.data.actions.remove(a)
 bpy.context.scene.frame_start=start;bpy.context.scene.frame_end=end;bpy.context.scene.render.fps=fps;bpy.context.scene.frame_set(start)
 assert all(n in rig.pose.bones for n in moving),moving
 meshes=sorted([o for o in bpy.context.scene.objects if o.type=='MESH' and o.parent==rig and not o.name.startswith('REFERENCE')],key=lambda o:o.name)
 signatures={o.name:hashlib.sha256(b''.join(struct.pack('3f',*v.co) for v in o.data.vertices)).hexdigest() for o in meshes}
 bpy.context.preferences.filepaths.save_version=0
 bpy.ops.wm.save_as_mainfile(filepath=str(O/f'Viktoria_LOD{lod}_Neutral.blend'))
 shutil.copy2(SOURCE/f'Viktoria_LOD{lod}.glb',O/f'Viktoria_LOD{lod}_Neutral.glb')
 mapped={n:rig.data.bones[n].matrix_local.to_quaternion() for n in moving};last={};errors=[]
 for sample in samples:
  for name in moving:
   world=Quaternion(sample['rotationsArmatureSpace'][name]);q=mapped[name].inverted()@world@mapped[name];q.normalize()
   if name in last and last[name].dot(q)<0:q.negate()
   p=rig.pose.bones[name];p.rotation_mode='QUATERNION';p.rotation_quaternion=q;p.keyframe_insert(data_path='rotation_quaternion',frame=sample['frame'],group=name);last[name]=q.copy()
   recovered=mapped[name]@q@mapped[name].inverted();errors.append(max(abs(recovered.to_matrix()[i][j]-world.to_matrix()[i][j]) for i in range(3) for j in range(3)))
 rig.animation_data.action.name='Idle'
 for layer in rig.animation_data.action.layers:
  for strip in layer.strips:
   for bag in strip.channelbags:
    for curve in bag.fcurves:
     for key in curve.keyframe_points:key.interpolation='LINEAR'
 bpy.context.scene.frame_set(start);bpy.context.view_layer.update()
 assert signatures=={o.name:hashlib.sha256(b''.join(struct.pack('3f',*v.co) for v in o.data.vertices)).hexdigest() for o in meshes}
 bpy.ops.wm.save_as_mainfile(filepath=str(O/f'Viktoria_LOD{lod}_Idle.blend'))
 bpy.ops.object.select_all(action='DESELECT');rig.select_set(True)
 for o in meshes:o.select_set(True)
 bpy.context.view_layer.objects.active=rig
 path=O/f'Viktoria_LOD{lod}_Idle.glb'
 bpy.ops.export_scene.gltf(filepath=str(path),export_format='GLB',use_selection=True,export_skins=True,export_animations=True,export_animation_mode='ACTIVE_ACTIONS',export_nla_strips_merged_animation_name='Idle',export_force_sampling=True,export_frame_range=True,export_frame_step=1)
 data=path.read_bytes();length,kind=struct.unpack_from('<II',data,12);doc=json.loads(data[20:20+length]);assert len(doc.get('animations',[]))==1 and doc['animations'][0]['name']=='Idle';assert len(doc['skins'][0]['joints'])==49
 targets={doc['nodes'][c['target']['node']]['name'] for c in doc['animations'][0]['channels']};assert set(moving)<=targets
 reports.append({'lod':lod,'neutralGlbSha256':sha(O/f'Viktoria_LOD{lod}_Neutral.glb'),'neutralMatchesReviewedCandidate':sha(O/f'Viktoria_LOD{lod}_Neutral.glb')==sha(SOURCE/f'Viktoria_LOD{lod}.glb'),
 'animatedGlbSha256':sha(path),'bones':49,'meshes':len(meshes),'geometryRestCoordinatesUnchanged':True,'maxAxisMappingMatrixError':max(errors),'animationName':'Idle','animatedTargets':sorted(targets)})
 print('IDLE_EXPORTED',lod,flush=True)
(O/'idle_retarget_manifest.json').write_text(json.dumps({'status':'STAGED_IDLE_CPU_DIAGNOSTICS_PENDING','source':{k:v for k,v in source.items() if k!='samples'},'lods':reports,'rootVisualAcceptance':False,'unityInstalled':False},indent=2))
print('IDLE_CANDIDATES_READY',moving,maxangles)
