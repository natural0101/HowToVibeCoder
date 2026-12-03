from pathlib import Path
import runpy
source=Path(r"C:\Users\se-20\.gemini\antigravity\scratch\HowToVibeCoder\generate_anatomy.py")
s=source.read_text().replace('str(OUT/(filename+".glb"))','str(VERIFY/(filename+".glb"))')
out=Path(__file__).parent/'verified';out.mkdir(exist_ok=True)
g={'__file__':str(source),'__name__':'verify_source','VERIFY':out}
exec(compile(s,str(source),'exec'),g)
g['export']('fps_shotgun','fps_hands_shotgun')
