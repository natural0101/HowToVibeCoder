from pathlib import Path
import os,ast,bpy
b=Path(__file__).parent
os.environ['FLOOR2_OUT']=str(b/'payload')
s=(b/'generate_floor2_cad.py').read_text(encoding='utf-8')
t=ast.parse(s);t.body=[n for n in t.body if not isinstance(n,ast.For)]
exec(compile(t,str(b/'generate_floor2_cad.py'),'exec'),globals())
bpy.ops.wm.read_factory_settings(use_empty=True);materials();glazing()
bpy.ops.wm.save_as_mainfile(filepath=str(b/'Window_Clearance.blend'))
export_cad('f2_window_bay')
print(REPORT)
