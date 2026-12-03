"""CPU verification export only; not an installed/runtime release payload."""
from pathlib import Path
import bpy,json,hashlib
from mathutils import Matrix
O=Path(__file__).parent;D=O/'candidate_neck28';m=json.loads((D/'manifest.json').read_text());source=D/m['sourceFile'];assert hashlib.sha256(source.read_bytes()).hexdigest()==m['sourceSha256']
V=D/'verification';V.mkdir(exist_ok=True);target=V/'Hero90s_Unity.glb';assert not target.exists()
bpy.ops.wm.open_mainfile(filepath=str(source));rig=bpy.data.objects['Armature'];rig.animation_data_clear()
for bone in rig.pose.bones:bone.matrix_basis=Matrix.Identity(4)
modules=[o for o in bpy.data.objects if o.type=='MESH' and o.name.startswith('MODULE_')];assert len(modules)==33 and len(rig.data.bones)==49
bpy.ops.object.select_all(action='DESELECT')
for ob in modules+[rig]+[o for o in bpy.data.objects if o.name.startswith('Socket_')]:ob.hide_set(False);ob.select_set(True)
bpy.context.view_layer.objects.active=rig
bpy.ops.export_scene.gltf(filepath=str(target),export_format='GLB',use_selection=True,export_yup=True,export_skins=True,export_animations=False,export_def_bones=False)
r={'status':'ANALYSIS_EXPORT_NOT_INSTALLED','sourceSHA':m['sourceSha256'],'modelSHA':hashlib.sha256(target.read_bytes()).hexdigest(),'rootUnityAcceptance':False,'assetsWritten':False};(V/'export_receipt.json').write_text(json.dumps(r,indent=2));print(json.dumps(r))
