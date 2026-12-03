from pathlib import Path
import subprocess,os
b=Path(__file__).parent
e=dict(os.environ,OMP_NUM_THREADS='2',OPENBLAS_NUM_THREADS='2',MKL_NUM_THREADS='2',CUDA_VISIBLE_DEVICES='',HIP_VISIBLE_DEVICES='')
p=subprocess.run(['C:/Program Files/Blender Foundation/Blender 5.1/blender.exe','-b','-t','2','--python-exit-code','1','-P',str(b/'build_window.py')],env=e,timeout=120,capture_output=True,creationflags=subprocess.CREATE_NO_WINDOW|subprocess.BELOW_NORMAL_PRIORITY_CLASS)
(b/'build.log').write_bytes(p.stdout+p.stderr);print((p.stdout+p.stderr).decode(errors='replace')[-1800:]);raise SystemExit(p.returncode)
