from pathlib import Path
S=Path(__file__).parent
code=(S/'render.py').read_text().replace("S/'prop_coffee_machine.glb'","S/'prop_coffee_automatic_countertop.glb'")
code=code.replace("('automatic_full',(2,-3,1.8),(0,0,.7),1.65),('automatic_close',(1.2,-3,1.9),(0,-.04,1.12),.88),('automatic_back',(-2,3,1.8),(0,0,.7),1.65)","('countertop_front',(1.2,-3,1.5),(0,-.04,.24),.75),('countertop_back',(-2,3,1.5),(0,0,.24),.75)")
exec(compile(code,str(S/'render.py'),'exec'))
