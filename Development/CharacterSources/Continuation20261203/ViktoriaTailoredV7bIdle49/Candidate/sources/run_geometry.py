"""One bounded geometry worker; no render entry point, no local GPU."""
import os,subprocess,sys
from pathlib import Path
base=Path(__file__).parent.resolve();script=Path(sys.argv[1]).resolve()
if not script.is_relative_to(base) or 'render' in script.name.lower():raise SystemExit('Only hero staging geometry scripts allowed')
env=dict(os.environ,OMP_NUM_THREADS='2',OPENBLAS_NUM_THREADS='2',MKL_NUM_THREADS='2',CUDA_VISIBLE_DEVICES='',HIP_VISIBLE_DEVICES='')
cmd=[r'C:/Program Files/Blender Foundation/Blender 5.1/blender.exe','-b','-t','2','--python-exit-code','1','--python',str(script)]
try:
 r=subprocess.run(cmd,env=env,timeout=120,creationflags=getattr(subprocess,'CREATE_NO_WINDOW',0)|getattr(subprocess,'BELOW_NORMAL_PRIORITY_CLASS',0),stdout=subprocess.PIPE,stderr=subprocess.STDOUT)
 print(r.stdout.decode('utf-8',errors='replace')[-7000:]);sys.exit(r.returncode)
except subprocess.TimeoutExpired:print('CPU_GEOMETRY_TIMEOUT_120S');sys.exit(124)
