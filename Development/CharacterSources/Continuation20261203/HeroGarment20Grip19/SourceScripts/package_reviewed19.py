"""CPU export of one explicitly selected frozen review into a new staging package.

Run only after root pixel acceptance. Does not install Assets or update the repo.
Uses exporter rotation channels, never hand-written coordinate conversion alone.
"""
from pathlib import Path
import bpy,json,sys,struct,hashlib,copy
from mathutils import Matrix,Quaternion
O=Path(__file__).parent
args=sys.argv[sys.argv.index('--')+1:] if '--' in sys.argv else []
# The fixed wrapper variant supplies REVIEW_PACKAGE when run by run_cpu.ps1.
review=globals().get('REVIEW_PACKAGE')
if review is None:raise RuntimeError('Prepare an explicit root-reviewed wrapper with REVIEW_PACKAGE')
review=Path(review);manifest=json.loads((review/'manifest.json').read_text());source=review/manifest['sourceFile']
assert hashlib.sha256(source.read_bytes()).hexdigest()==manifest['sourceSha256']
package=O/('package_'+review.name);package.mkdir(exist_ok=False)
bpy.ops.wm.open_mainfile(filepath=str(source));rig=bpy.data.objects['Armature'];rig.animation_data_clear()
assert len(rig.data.bones)==49
for bone in rig.pose.bones:bone.matrix_basis=Matrix.Identity(4)
modules=[o for o in bpy.data.objects if o.type=='MESH' and o.name.startswith('MODULE_')]
assert len(modules)==33
bpy.ops.object.select_all(action='DESELECT')
for ob in modules+[rig]+[o for o in bpy.data.objects if o.name.startswith('Socket_')]:ob.hide_set(False);ob.select_set(True)
bpy.context.view_layer.objects.active=rig
neutral=package/'Hero90s_Unity.glb'
bpy.ops.export_scene.gltf(filepath=str(neutral),export_format='GLB',use_selection=True,export_yup=True,export_skins=True,export_animations=False,export_def_bones=False)
def read(path):
    raw=path.read_bytes();length=struct.unpack_from('<I',raw,12)[0]
    return json.loads(raw[20:20+length]),raw[28+length:]
doc,_=read(neutral);rest={n.get('name'):n for n in doc['nodes']}
basis=json.loads((review/'bone_basis.json').read_text());scene=bpy.context.scene
for action in list(bpy.data.actions):bpy.data.actions.remove(action)
for bone in rig.pose.bones:
    bone.rotation_mode='QUATERNION';bone.matrix_basis=Matrix(basis[bone.name])
    for frame in [1,2]:
        for prop in ['location','rotation_quaternion','scale']:bone.keyframe_insert(data_path=prop,frame=frame,group=bone.name)
rig.animation_data.action.name='Shotgun_Grip19';scene.frame_start=1;scene.frame_end=2;scene.frame_set(1)
# Keep sockets and the identical mesh/skin layout in the portable action source.
animated=package/'Hero_Shotgun19_Animated.glb'
bpy.ops.export_scene.gltf(filepath=str(animated),export_format='GLB',use_selection=True,export_yup=True,export_skins=True,export_animations=True,export_frame_range=True,export_force_sampling=True,export_def_bones=False)
anim,buf=read(animated);assert len(anim['animations'])==1
deltas={}
for channel in anim['animations'][0]['channels']:
    if channel['target']['path']!='rotation':continue
    name=anim['nodes'][channel['target']['node']]['name']
    if name not in basis:continue
    sampler=anim['animations'][0]['samplers'][channel['sampler']];accessor=anim['accessors'][sampler['output']];view=anim['bufferViews'][accessor['bufferView']]
    x,y,z,w=struct.unpack_from('<4f',buf,view.get('byteOffset',0)+accessor.get('byteOffset',0));q=Quaternion((w,x,y,z))
    x,y,z,w=rest[name].get('rotation',[0,0,0,1]);qr=Quaternion((w,x,y,z));delta=qr.inverted()@q
    deltas[name]={'x':delta.x,'y':-delta.y,'z':-delta.z,'w':delta.w}
assert len(deltas)==49
old=json.loads((O.parent/'hero_runtime_v1/Config/hero_shotgun_grip_v16.json').read_text())
profile=copy.deepcopy(old);profile['modelSha256']=hashlib.sha256(neutral.read_bytes()).hexdigest()
parents={c:i for i,n in enumerate(doc['nodes']) for c in n.get('children',[])}
for entry in profile['bones']:
    name=entry['name'];node=rest[name];i=next(i for i,n in enumerate(doc['nodes']) if n.get('name')==name)
    pos=node.get('translation',[0,0,0]);rot=node.get('rotation',[0,0,0,1])
    expected_pos=[-pos[0],pos[1],pos[2]];expected_rot=[rot[0],-rot[1],-rot[2],rot[3]]
    assert max(abs(entry['restPosition'][k]-v) for k,v in zip('xyz',expected_pos))<1e-6
    assert max(abs(entry['restRotation'][k]-v) for k,v in zip('xyzw',expected_rot))<1e-6
    assert entry['parent']==doc['nodes'][parents[i]]['name']
    entry['rotationDelta']=deltas[name]
# Both hand frames and the gun moved by the same world translation; socket-local
# mount remains the same. A separate exported-hierarchy audit verifies this.
(package/'hero_shotgun_grip_v16.json').write_text(json.dumps(profile,indent=2))
report={'status':'EXPORTED_ROOT_IMPORT_AND_ROUNDTRIP_PENDING','sourceReview':review.name,'sourceSha256':manifest['sourceSha256'],
 'neutralSha256':profile['modelSha256'],'animatedSha256':hashlib.sha256(animated.read_bytes()).hexdigest(),
 'moduleCount':len(doc['meshes']),'primitiveCount':sum(len(m['primitives']) for m in doc['meshes']),'boneCount':len(doc['skins'][0]['joints']),
 'sourceBoneBasis':basis,'weaponWorldBlender':manifest['weaponWorldMatrix'],'assetsInstalled':False}
(package/'export_receipt.json').write_text(json.dumps(report,indent=2));print(json.dumps({k:v for k,v in report.items() if k not in ['sourceBoneBasis','weaponWorldBlender']}))
