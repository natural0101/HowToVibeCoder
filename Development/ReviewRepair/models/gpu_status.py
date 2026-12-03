import pathlib,subprocess,time
root=pathlib.Path('/content/drive/MyDrive/3D_Studio_Colab/HowToVibeCoder_Floors2_4/ReviewRepair')
pid=(root/'active_worker_pid.txt').read_text().strip()
print('STATUS',time.time())
print((root/(root/'active_log.txt').read_text().strip()).read_text()[-1200:])
print(subprocess.getoutput('nvidia-smi --query-gpu=name,memory.total,memory.used,utilization.gpu --format=csv'))
print(subprocess.getoutput('ps -p '+pid+' -o pid,etimes,pcpu,rss,args'))
print('CANDIDATES',[str(p.relative_to(root)) for p in root.glob('**/*.glb')])
