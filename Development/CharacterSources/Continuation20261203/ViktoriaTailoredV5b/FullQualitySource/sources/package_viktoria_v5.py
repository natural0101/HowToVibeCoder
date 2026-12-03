"""CPU-only partial candidate package. Never copies into Unity Assets."""
from pathlib import Path
import bpy,bmesh,json,hashlib,struct
# Preserve the source's up-to-four skin weights exactly. Blender 5.1's exporter
# hard-codes a 1e-4 cutoff; it discarded weak weights and moved the posed cloth
# by 43 micrometres. Override only this function's constant in this process.
# No installed Blender files, source mesh weights, or system config is changed.
from io_scene_gltf2.blender.exp.primitive_extract import PrimitiveCreator
bone_data=PrimitiveCreator._PrimitiveCreator__get_bone_data
assert .0001 in bone_data.__code__.co_consts
bone_data.__code__=bone_data.__code__.replace(co_consts=tuple(1e-8 if isinstance(c,float) and c==.0001 else c for c in bone_data.__code__.co_consts))
O=Path(__file__).parent.parent/'models/candidates/viktoria_tailored_modular_v5_20261203';(O/'modules').mkdir(exist_ok=True)
bpy.ops.wm.open_mainfile(filepath=str(O/'Viktoria_Tailored_Modular_v5.blend'));rig=bpy.data.objects['Armature'];bpy.context.scene.frame_set(1)
objects=sorted([o for o in bpy.context.scene.objects if o.type=='MESH' and o.parent==rig and not o.name.startswith('REFERENCE')],key=lambda o:o.name)
assert len(rig.data.bones)==49 and len(objects)==29
assert len({o.data.as_pointer() for o in objects})==len(objects)
def export(path,meshes):
 bpy.ops.object.select_all(action='DESELECT');rig.select_set(True)
 for o in meshes:o.select_set(True)
 bpy.context.view_layer.objects.active=rig
 bpy.ops.export_scene.gltf(filepath=str(path),export_format='GLB',use_selection=True,export_skins=True,export_animations=False)
 data=path.read_bytes();length,kind=struct.unpack_from('<II',data,12);doc=json.loads(data[20:20+length]);assert doc.get('skins') and all(len(s['joints'])==49 for s in doc['skins'])
 return {'bytes':len(data),'sha256':hashlib.sha256(data).hexdigest(),'skins':len(doc['skins']),'joints':49}
combined=export(O/'Viktoria_Tailored_Modular_v5.glb',objects);rows=[]
for o in objects:
 bm=bmesh.new();bm.from_mesh(o.data);zero=sum(f.calc_area()<1e-14 for f in bm.faces);nonman=sum(len(e.link_faces)>2 for e in bm.edges);bm.free()
 invalid=sum(abs(sum(g.weight for g in v.groups)-1)>1e-4 or len([g for g in v.groups if g.weight>1e-6])>4 for v in o.data.vertices)
 assert zero==nonman==invalid==0,(o.name,zero,nonman,invalid)
 stats=export(O/'modules'/(o.name+'.glb'),[o]);rows.append({'name':o.name,'vertices':len(o.data.vertices),'triangles':sum(len(f.vertices)-2 for f in o.data.polygons),'file':'modules/'+o.name+'.glb','zeroArea':zero,'internalNonmanifold':nonman,'invalidWeights':invalid,**stats})
manifest={'status':'PARTIAL_VISUAL_PASS_NOT_INSTALLED','visualPass':['root v5 deformation: axilla tears removed, shoulder bends smoothly'],'openVisualFindings':['small white marks on upper jacket collar require intersection diagnosis','root v5 profile verdict pending when packaged'],'editableBlend':'Viktoria_Tailored_Modular_v5.blend','combinedRestGlb':{'file':'Viktoria_Tailored_Modular_v5.glb',**combined},'commonRigBones':49,'independentModules':len(rows),'totalTriangles':sum(r['triangles'] for r in rows),'modules':rows,'rendersByWorker':0,'copiedToAssets':False,'runtimeAccepted':False}
(O/'module_manifest.json').write_text(json.dumps(manifest,indent=2));print('V5_PARTIAL_PACKAGE',len(rows),'modules',49,'bones',manifest['totalTriangles'],'triangles')
