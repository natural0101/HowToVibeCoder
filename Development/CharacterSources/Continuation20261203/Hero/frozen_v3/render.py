from pathlib import Path
import os,sys
S=Path(__file__).parent
if '--allow-render' not in sys.argv:
 raise RuntimeError('Rendering is root-controlled. Explicit --allow-render required; no render started.')
sys.argv.remove('--allow-render')
code=(S.parent/'hero_rebuild/render.py').read_text()
code=code.replace("S/os.environ.get('HERO_GLB','Hero90s_Unity.glb')","S/'Hero_Modular.glb'")
code=code.replace('vibecoder-hero-rebuild','vibecoder-hero-modular-cpu-v2')
start=code.index("prefs=bpy.context.preferences.addons['cycles'].preferences")
end=code.index('sc.render.resolution_x',start)
code=code[:start]+"sc.cycles.device='CPU';sc.render.threads_mode='FIXED';sc.render.threads=2\n"+code[end:]
code=code.replace('sc.cycles.samples=24','sc.cycles.samples=8')
# Root should request one view per externally bounded process; no accidental suite.
if '--' not in sys.argv or len(sys.argv[sys.argv.index('--')+1:])!=1:
 raise RuntimeError('Request exactly one view after --, e.g. -- tailoring')
exec(compile(code,str(S/'render.py'),'exec'))
