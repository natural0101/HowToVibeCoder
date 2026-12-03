"""Rebuild the one module from the staged native generator definitions. CPU only/no render."""
from pathlib import Path
import os,importlib.util,json,bpy
root=Path(__file__).parent
os.environ['UPPER_OUT']=str(root/'source_rebuild/Assets/Models')
spec=importlib.util.spec_from_file_location('cpu_module',root/'build_cpu_modules.py');module=importlib.util.module_from_spec(spec);spec.loader.exec_module(module)
module.OUT=root/'source_rebuild/Assets/Models';module.OUT.mkdir(parents=True,exist_ok=True)
source=root/'generate_upper_floors_cad.py';ns={'__file__':str(source),'__name__':'source_verification'}
exec(compile(source.read_text(encoding='utf-8').split('\nSPECS=')[0],str(source),'exec'),ns)
bpy.ops.wm.read_factory_settings(use_empty=True);ns['materials']()
def material_state(m):
    p=m.node_tree.nodes['Principled BSDF']
    return dict(name=m.name,color=list(m.diffuse_color),baseColor=list(p.inputs['Base Color'].default_value),
        metallic=p.inputs['Metallic'].default_value,roughness=p.inputs['Roughness'].default_value)
shared_before={key:material_state(ns[key])for key in ('white','black')}
ns['f4wall']()
shared_after={key:material_state(ns[key])for key in ('white','black')}
assert shared_before==shared_after,'Wall builder mutated shared material'
cassette=bpy.data.materials['Security cassette powdercoat']
assert cassette!=ns['white'],'Cassette reuses shared white'
module.export('f4_wall','Floor4_CAD')
(root/'shared_material_isolation_receipt.json').write_text(json.dumps(dict(status='PASS',before=shared_before,after=shared_after,cassette=material_state(cassette)),indent=2),encoding='utf-8')
(root/'source_rebuild_receipt.json').write_text(json.dumps(module.REPORT,indent=2),encoding='utf-8')
print('SOURCE_REBUILD_CPU_COMPLETE')
