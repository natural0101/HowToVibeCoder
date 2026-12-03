"""CPU-only corrections for the actual doorway joints; no scene changes or render."""
from pathlib import Path
import importlib.util,bpy,json
root=Path(__file__).parent
spec=importlib.util.spec_from_file_location('cpu_module',root/'build_cpu_modules.py');m=importlib.util.module_from_spec(spec);spec.loader.exec_module(m)
m.OUT=root/'portal_fix/Assets/Models';m.OUT.mkdir(parents=True,exist_ok=True)
for name,folder in [('f4_room_header','Floor4_CAD'),('f2_door_portal','Floor2_CAD')]:
    bpy.ops.wm.read_factory_settings(use_empty=True)
    if name=='f4_room_header':
        steel=m.mat('Brushed stainless',(157,162,165),.85,.27);dark=m.mat('Graphite anodized alloy',(43,47,50),.65,.32)
        for x in [-1.25,1.25]:m.box('Suite entry upright',(x,0,1.255),(.06,.12,2.51),steel,.008,3)
        m.box('Suite lintel',(0,0,2.65),(2.56,.20,.28),dark,.01,3)
        m.box('Lintel brushed reveal',(0,-.106,2.79),(2.5,.018,.012),steel,.003,3)
    else:
        black=m.mat('Black anodized frame',(31,37,39),.72,.35);white=m.mat('Warm white mineral plaster',(231,231,218),0,.74)
        for x in [-1.25,1.25]:m.box('Door portal jamb',(x,0,1.5825),(.07,.17,3.165),black,.007,3)
        m.box('Door portal head',(0,0,3.2),(2.57,.17,.07),black,.007,3)
        m.box('Door transom infill',(0,0,3.8175),(2.57,.16,1.165),white,.012,3)
    m.export(name,folder)
(root/'portal_cpu_receipt.json').write_text(json.dumps(m.REPORT,indent=2),encoding='utf-8')
print('PORTALS_CPU_COMPLETE')
