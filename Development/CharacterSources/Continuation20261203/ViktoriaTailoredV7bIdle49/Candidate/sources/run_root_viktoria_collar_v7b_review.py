"""Root entry point only: LOD, frame, one view; CPU 2 threads/8 samples/90s."""
from pathlib import Path
import os,subprocess,sys
if len(sys.argv)!=4 or sys.argv[1] not in ['0','1','2'] or sys.argv[2] not in ['1','10','19','28','37','46','55','64','73'] or sys.argv[3] not in ['modular_front','modular_profile','modular_full','modular_deform']:raise SystemExit('Specify LOD frame view')
env=dict(os.environ,OMP_NUM_THREADS='2',OPENBLAS_NUM_THREADS='2',MKL_NUM_THREADS='2',CUDA_VISIBLE_DEVICES='',HIP_VISIBLE_DEVICES='')
cmd=['C:/Program Files/Blender Foundation/Blender 5.1/blender.exe','-b','-t','2','--python-exit-code','1','--python',str(Path(__file__).with_name('root_viktoria_collar_v7b_review.py')),'--','--allow-root-render',*sys.argv[1:]]
try:
 result=subprocess.run(cmd,env=env,timeout=90,creationflags=getattr(subprocess,'CREATE_NO_WINDOW',0),stdout=subprocess.PIPE,stderr=subprocess.STDOUT)
 print(result.stdout.decode('utf-8',errors='replace')[-6000:]);sys.exit(result.returncode)
except subprocess.TimeoutExpired:print('ROOT_RENDER_TIMEOUT_90S');sys.exit(124)
