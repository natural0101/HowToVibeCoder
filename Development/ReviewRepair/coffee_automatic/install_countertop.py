"""Root only. Installs the new model and applies the exact reviewed F2 replacement."""
from pathlib import Path
import json,hashlib,sys,datetime
S=Path(__file__).parent
P=Path(r'C:\Users\se-20\.gemini\antigravity\scratch\HowToVibeCoder_Unity').resolve()
m=json.loads((S/'manifest_countertop.json').read_text(encoding='utf-8'))
sha=lambda data:hashlib.sha256(data).hexdigest()
data=(S/m['model']).read_bytes();assert sha(data)==m['sha256']
patch=m['sourcePatch'];code=P/patch['path'];before=code.read_bytes()
assert sha(before)==patch['baseSHA'],'Builder changed; review patch against current source'
newline=b'\r\n' if b'\r\n' in before else b'\n'
old=patch['old'].encode().replace(b'\n',newline);new=patch['new'].encode().replace(b'\n',newline)
assert before.count(old)==1
destinations=[P/m['runtime'],P/m['mirror']]
for dst in destinations:
 assert dst.resolve().is_relative_to(P)
 assert not dst.exists() or sha(dst.read_bytes())==m['sha256'],('Existing model differs',str(dst))
print('COUNTERTOP_PREFLIGHT_PASS model + F2 source patch')
if '--apply' not in sys.argv:raise SystemExit(0)
backup=S/'backup_countertop'/datetime.datetime.now().strftime('%Y%m%d_%H%M%S_%f');backup.mkdir(parents=True)
for dst in [code]+destinations:
 if dst.exists():
  b=backup/dst.relative_to(P);b.parent.mkdir(parents=True,exist_ok=True);b.write_bytes(dst.read_bytes())
for dst in destinations:
 dst.parent.mkdir(parents=True,exist_ok=True);dst.write_bytes(data);assert dst.read_bytes()==data
after=before.replace(old,new);code.write_bytes(after);assert code.read_bytes()==after
print('COUNTERTOP_INSTALL_READBACK_PASS',backup)
