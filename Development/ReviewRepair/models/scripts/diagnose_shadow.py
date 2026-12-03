import bpy,sys,importlib.util,json
from pathlib import Path
root=Path(__file__).parents[1];path,label=sys.argv[sys.argv.index('--')+1:];path=Path(path);out=root/'evidence'/label;out.mkdir(parents=True,exist_ok=True)
spec=importlib.util.spec_from_file_location('reference',root/'scripts/audit_reference.py');m=importlib.util.module_from_spec(spec);spec.loader.exec_module(m);m.OUT_DIR=str(out)
original=m.add_studio_lights
def lights(*args):
 original(*args)
 for light in bpy.data.lights:light.use_shadow=False
m.add_studio_lights=lights
report=m.inspect_and_render(path.stem,str(path),True);(out/'metrics.json').write_text(json.dumps(report,indent=2));print('SHADOW_DIAG_DONE')
