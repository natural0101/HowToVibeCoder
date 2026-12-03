"""CPU export of separate optimized candidates. Immutable source stays outside Assets."""
from pathlib import Path
import bpy,json,hashlib,struct,ast
from io_scene_gltf2.blender.exp.primitive_extract import PrimitiveCreator
bone_data=PrimitiveCreator._PrimitiveCreator__get_bone_data;assert .0001 in bone_data.__code__.co_consts
bone_data.__code__=bone_data.__code__.replace(co_consts=tuple(1e-8 if isinstance(c,float) and c==.0001 else c for c in bone_data.__code__.co_consts))
S=Path(__file__).parent;O=S.parent/'models/candidates/viktoria_optimized_v5b_20261203';(O/'modules_lod0').mkdir(exist_ok=True)
source=ast.parse((S/'package_viktoria_v5.py').read_text());exec(compile(ast.Module(body=[n for n in source.body if isinstance(n,ast.FunctionDef) and n.name=='export'],type_ignores=[]),'<verified-gltf-export>','exec'))
lods=[]
for level in [0,1,2]:
 bpy.ops.wm.open_mainfile(filepath=str(O/f'Viktoria_LOD{level}.blend'));rig=bpy.data.objects['Armature'];bpy.context.scene.frame_set(1)
 objects=sorted([o for o in bpy.context.scene.objects if o.type=='MESH' and o.parent==rig and not o.name.startswith('REFERENCE')],key=lambda o:o.name);assert len(objects)==29 and len(rig.data.bones)==49
 stats=export(O/f'Viktoria_LOD{level}.glb',objects);rows=[]
 for o in objects:
  row={'name':o.name,'vertices':len(o.data.vertices),'triangles':sum(len(f.vertices)-2 for f in o.data.polygons),'uvLayers':[uv.name for uv in o.data.uv_layers]}
  if level==0:row.update({'moduleFile':'modules_lod0/'+o.name+'.glb',**export(O/'modules_lod0'/(o.name+'.glb'),[o])})
  rows.append(row)
 lods.append({'level':level,'blend':f'Viktoria_LOD{level}.blend','glb':f'Viktoria_LOD{level}.glb','triangles':sum(r['triangles'] for r in rows),'commonRigBones':49,'independentModules':29,'modules':rows,**stats})
report={'status':'OPTIMIZED_CANDIDATES_FRESH_ROOT_REVIEW_REQUIRED','sourceArchive':'../viktoria_tailored_modular_v5_20261203','sourceVisualStatus':'v5 source profile/deform partial pass only','lods':lods,'hairCapPreservedExactly':True,'clothingMethod':'weld shared seams, reduce one connected garment, restore source weights, adapt bend triangles, partition shared surface','sharedMaterialUVPolicy':'No new atlases or rebaking; all LODs preserve source UV layers/materials','limitations':['Fresh root profile and deformation review required after optimization','Small jacket/collar edge marks remain a runtime visual gate','No Unity/Assets/standalone installation performed'],'rendersByWorker':0}
(O/'optimized_manifest.json').write_text(json.dumps(report,indent=2));print('OPTIMIZED_PACKAGE',[(r['level'],r['triangles'],r['bytes']) for r in lods])

