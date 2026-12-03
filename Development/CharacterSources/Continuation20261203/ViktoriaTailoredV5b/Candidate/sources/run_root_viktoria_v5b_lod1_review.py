"""Root entry point: one CPU view, two threads, 8 samples, hard 90 seconds."""
import os,subprocess,sys
from pathlib import Path
if len(sys.argv)!=2 or sys.argv[1] not in {'modular_front','modular_profile','modular_deform','modular_full'}:raise SystemExit('Specify one approved view')
env=dict(os.environ,OMP_NUM_THREADS='2',OPENBLAS_NUM_THREADS='2',MKL_NUM_THREADS='2',CUDA_VISIBLE_DEVICES='',HIP_VISIBLE_DEVICES='')
cmd=[r'C:/Program Files/Blender Foundation/Blender 5.1/blender.exe','-b','-t','2','--python-exit-code','1','--python',str(Path(__file__).with_name('root_viktoria_v5b_lod1_review.py')),'--','--allow-root-render',sys.argv[1]]
try:
 result=subprocess.run(cmd,env=env,timeout=90,creationflags=getattr(subprocess,'CREATE_NO_WINDOW',0),stdout=subprocess.PIPE,stderr=subprocess.STDOUT)
 print(result.stdout.decode('utf-8',errors='replace')[-6000:]);sys.exit(result.returncode)
except subprocess.TimeoutExpired:print('ROOT_RENDER_TIMEOUT_90S');sys.exit(124)







