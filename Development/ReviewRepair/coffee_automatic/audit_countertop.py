from pathlib import Path
S=Path(__file__).parent
code=(S/'audit_export.py').read_text().replace("p=S/'prop_coffee_machine.glb'","p=S/'prop_coffee_automatic_countertop.glb'").replace("S/'audit_export.json'","S/'audit_countertop.json'")
exec(compile(code,str(S/'audit_export.py'),'exec'))
