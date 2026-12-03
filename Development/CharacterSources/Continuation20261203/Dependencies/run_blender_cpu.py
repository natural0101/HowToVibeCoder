"""Bounded geometry-only runner. Every invocation waits for Blender to terminate."""
import os,subprocess,sys
env=dict(os.environ,OMP_NUM_THREADS='2',OPENBLAS_NUM_THREADS='2')
cmd=[r'C:\Program Files\Blender Foundation\Blender 5.1\blender.exe','-b','-t','2','--python-exit-code','1','--python',sys.argv[1]]
if len(sys.argv)>2:cmd+=['--']+sys.argv[2:]
try:
    result=subprocess.run(cmd,env=env,timeout=120,creationflags=getattr(subprocess,'CREATE_NO_WINDOW',0),stdout=subprocess.PIPE,stderr=subprocess.STDOUT)
    print(result.stdout.decode('utf-8',errors='replace')[-6000:],flush=True)
    sys.exit(result.returncode)
except subprocess.TimeoutExpired:
    print('CPU_GEOMETRY_TIMEOUT_120S',flush=True);sys.exit(124)
