from pathlib import Path
import argparse,json,hashlib
from datetime import datetime,timezone
args=argparse.ArgumentParser();args.add_argument('--apply',action='store_true');args=args.parse_args()
stage=Path(__file__).parent
patch=json.loads((stage/'patch.json').read_text(encoding='utf-8'));target=Path(patch['target'])
raw=target.read_bytes();text=raw.decode('utf-8-sig').replace('\r\n','\n')
if patch['new'] in text and patch['old'] not in text:print('Already applied');raise SystemExit(0)
if text.count(patch['old'])!=1:raise SystemExit('Placement block changed; no write performed')
result=text.replace(patch['old'],patch['new'])
if args.apply:
    (stage/('before_'+datetime.now(timezone.utc).strftime('%Y%m%d_%H%M%S_%f')+'.txt')).write_bytes(raw)
    target.write_text(result,encoding='utf-8',newline='\n')
    assert target.read_text(encoding='utf-8')==result
    print('Applied/read back one targeted placement block; other current live text preserved')
else:print('DRY RUN: exact block found once; only one desk group will shift +0.8m X')
