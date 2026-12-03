from pathlib import Path
import os,signal,subprocess,time
root=Path('/content/drive/MyDrive/3D_Studio_Colab/HowToVibeCoder_Floors2_4/ReviewRepair')
pid=int((root/'active_worker_pid.txt').read_text())
cmd=Path('/proc')/str(pid)/'cmdline'
if cmd.exists():
 text=cmd.read_bytes().replace(b'\0',b' ').decode()
 if '/content/vibe_inputs/run_review_head.py' in text or '/content/vibe_inputs/run_review_lod.py' in text:
  os.kill(pid,signal.SIGTERM)
  print('OWNED_WORKER_SIGTERM',pid)
 else:print('PID_NOT_OWNED_NO_SIGNAL',pid)
else:print('OWNED_WORKER_ALREADY_EXITED',pid)
time.sleep(2)
print(subprocess.getoutput('ps -p '+str(pid)+' -o pid,stat,args'))
print(subprocess.getoutput('nvidia-smi --query-gpu=name,memory.total,memory.used,utilization.gpu --format=csv'))
print('SAVED_GLB',[str(p.relative_to(root)) for p in root.glob('**/*.glb')])
print('LOG_TAIL',(root/(root/'active_log.txt').read_text().strip()).read_text()[-1600:])
