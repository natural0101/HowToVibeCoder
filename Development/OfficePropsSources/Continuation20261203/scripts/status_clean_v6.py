#@title Chair export v6 current status
from pathlib import Path
import subprocess,time
out=Path('/content/drive/MyDrive/3D_Studio_Colab/HowToVibeCoder_OfficeProps_20261203')
print('UTC',time.strftime('%Y-%m-%dT%H:%M:%SZ',time.gmtime()))
for p in sorted(out.glob('chair_clean_v6*.log')):
 print(p.name,p.read_text(errors='replace')[-3500:])
print('FILES',[(p.name,p.stat().st_size) for p in (out/'clean_atlas_v6').glob('*')])
print(subprocess.getoutput('nvidia-smi --query-gpu=name,memory.total,memory.used,utilization.gpu --format=csv'))
print(subprocess.getoutput("ps -eo pid,state,etimes,pcpu,rss,args | grep -E 'export_clean_v6|render_clean_v6' | grep -v grep"))

