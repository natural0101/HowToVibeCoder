#@title Pause owned chair generation for transfer
from pathlib import Path
import os,signal,json,time,subprocess
out=Path('/content/drive/MyDrive/3D_Studio_Colab/HowToVibeCoder_OfficeProps_20261203')
pid=16837
proc=Path('/proc')/str(pid)
receipt={'pid':pid,'utc':time.strftime('%Y-%m-%dT%H:%M:%SZ',time.gmtime())}
if proc.exists():
 cmd=(proc/'cmdline').read_bytes().replace(b'\0',b' ').decode()
 receipt['cmd']=cmd
 if cmd:
  assert 'run_clean_chair.py' in cmd and '--job office_boucle_chair_clean_lods' in cmd,'PID ownership changed'
  os.kill(pid,signal.SIGSTOP)
  time.sleep(.5)
 receipt['status']=(proc/'status').read_text().splitlines()[:3]
else:receipt['status']='terminal_process_absent'
receipt['last_stage']=(out/'chair_clean_generation.log').read_text(errors='replace').splitlines()[-15:]
receipt['files']=[(p.name,p.stat().st_size) for p in (out/'office_boucle_chair_clean_lods').glob('*')]
print(json.dumps(receipt,indent=2))
(out/'pause_transfer_receipt.json').write_text(json.dumps(receipt,indent=2))

