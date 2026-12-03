"""Root entry point, one view, CPU2 threads/8 samples/hard90 seconds."""
from pathlib import Path
import os,subprocess,sys
if len(sys.argv)!=3:raise SystemExit('Specify frozen package and one view')
env=dict(os.environ,OMP_NUM_THREADS='2',OPENBLAS_NUM_THREADS='2',MKL_NUM_THREADS='2',CUDA_VISIBLE_DEVICES='',HIP_VISIBLE_DEVICES='')
cmd=[r'C:/Program Files/Blender Foundation/Blender 5.1/blender.exe','-b','-t','2','--python-exit-code','1','--python',str(Path(__file__).with_name('root_rigid_review.py')),'--','--allow-root-render',sys.argv[1],sys.argv[2]]
try:
    result=subprocess.run(cmd,env=env,timeout=90,creationflags=getattr(subprocess,'CREATE_NO_WINDOW',0)|getattr(subprocess,'BELOW_NORMAL_PRIORITY_CLASS',0),stdout=subprocess.PIPE,stderr=subprocess.STDOUT)
    print(result.stdout.decode('utf-8',errors='replace')[-6000:]);sys.exit(result.returncode)
except subprocess.TimeoutExpired:print('ROOT_RENDER_TIMEOUT_90S');sys.exit(124)
