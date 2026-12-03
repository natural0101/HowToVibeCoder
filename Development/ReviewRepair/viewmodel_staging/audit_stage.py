import runpy,sys,json,os
from pathlib import Path
S=Path(__file__).parent
ns=runpy.run_path(str(S.parents[1]/'independent_review/audit_models_blender.py'))
g=ns['inspect_and_render'].__globals__
g['PROJ']=str(S/'models');g['OUT_DIR']=str(S/'qa');os.makedirs(g['OUT_DIR'],exist_ok=True)
names=sys.argv[sys.argv.index('--')+1:]
if names==['all']:names=[p.stem for p in (S/'models').glob('*.glb')]
result=[]
for name in names:
 r=ns['inspect_and_render'](name,name+'.glb',name=='Hero90s_Unity');result.append(r)
 (S/'qa'/(name+'.metrics.json')).write_text(json.dumps(r,indent=2))
 print('AUDIT_READY',name,r['triangles'],r['vram_bc7_mb'],flush=True)
