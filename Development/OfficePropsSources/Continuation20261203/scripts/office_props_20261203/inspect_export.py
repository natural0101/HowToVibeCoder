#@title Inspect clean export implementation
from pathlib import Path
import subprocess
p=Path('/content/TRELLIS.2')
for f in p.rglob('postprocess.py'):
 print('SOURCE',f)
 print(f.read_text()[:35000])
print('PID16837',Path('/proc/16837/status').read_text()[:120] if Path('/proc/16837/status').exists() else 'absent')
