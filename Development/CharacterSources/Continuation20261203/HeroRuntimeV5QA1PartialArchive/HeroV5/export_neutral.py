"""Bounded CPU export of root-reviewed26b; no source or Assets changes."""
from pathlib import Path
import bpy,json,hashlib,struct
from mathutils import Matrix
S=Path(__file__).parent;source=S/'Source/Hero_Garment26b_Neutral.blend'
sha=lambda p:hashlib.sha256(p.read_bytes()).hexdigest()
manifest=json.loads((S/'Source/manifest.json').read_text());assert sha(source)==manifest['sourceSha256']
target=S/'Models/Hero90s_Unity.glb';assert not target.exists()
bpy.ops.wm.open_mainfile(filepath=str(source));rig=bpy.data.objects['Armature'];rig.animation_data_clear()
for bone in rig.pose.bones:bone.matrix_basis=Matrix.Identity(4)
modules=[o for o in bpy.data.objects if o.type=='MESH' and o.name.startswith('MODULE_')]
assert len(modules)==33 and len(rig.data.bones)==49
bpy.ops.object.select_all(action='DESELECT')
for ob in modules+[rig]+[o for o in bpy.data.objects if o.name.startswith('Socket_')]:ob.hide_set(False);ob.select_set(True)
bpy.context.view_layer.objects.active=rig
bpy.ops.export_scene.gltf(filepath=str(target),export_format='GLB',use_selection=True,export_yup=True,export_skins=True,export_animations=False,export_def_bones=False)
profile=json.loads((S.parent/'hero_runtime_v4/Config/hero_shotgun_grip_v16.json').read_text());profile['modelSha256']=sha(target)
(S/'Config/hero_shotgun_grip_v16.json').write_text(json.dumps(profile,indent=2))
raw=target.read_bytes();ln=struct.unpack_from('<I',raw,12)[0];doc=json.loads(raw[20:20+ln])
report={'status':'EXPORTED_INDEPENDENT_CHECKS_PENDING','modelSha256':sha(target),'sourceSha256':sha(source),'bones':len(doc['skins'][0]['joints']),'modules':len(doc['meshes']),'primitives':sum(len(m['primitives']) for m in doc['meshes']),'configChangeOnly':'modelSha256','assetsWritten':False,'sourceChanged':sha(source)!=manifest['sourceSha256']}
(S/'export_receipt.json').write_text(json.dumps(report,indent=2));print(json.dumps(report))
