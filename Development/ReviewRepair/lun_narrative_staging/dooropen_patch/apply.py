from pathlib import Path
import argparse,json,hashlib
p=argparse.ArgumentParser();p.add_argument('--apply',action='store_true');args=p.parse_args()
base=Path(__file__).parent
patch=json.loads((base/'patch.json').read_text(encoding='utf-8'));target=Path(patch['path']);raw=target.read_bytes();text=raw.decode('utf-8-sig')
assert text.count(patch['old'])==1,'Expected single unpatched DoorOpen expression'
new=text.replace(patch['old'],patch['new'])
if args.apply:
    backup=base/'before.DoorOpen.cs.txt';assert not backup.exists(),'Already applied: backup exists'
    backup.write_bytes(raw);target.write_text(new,encoding='utf-8')
receipt=dict(applied=args.apply,sourceSha256=hashlib.sha256(raw).hexdigest(),outputSha256=hashlib.sha256(target.read_bytes()).hexdigest(),path=str(target))
(base/('applied_receipt.json' if args.apply else 'dry_run.json')).write_text(json.dumps(receipt,indent=2),encoding='utf-8')
print(json.dumps(receipt))
