"""Inspection contact sheets; originals are copied unchanged alongside them."""
import json,os,shutil
from pathlib import Path
from PIL import Image,ImageDraw
root=Path(r'D:\Codex\2026-11-30\x20')
source=Path(os.environ['TEMP'])/'teamon-codex-artifacts/vibecoder-review-fps'
dest=root/'outputs/review_repair/evidence/FPS-01'
for stage in ['before-verified','after-verified']:
 records=json.loads((source/stage/'index.json').read_text())
 sheet=Image.new('RGB',(2600,5*414),(24,24,24));d=ImageDraw.Draw(sheet)
 out=dest/stage;out.mkdir(parents=True,exist_ok=True)
 for n,r in enumerate(records):
  state=json.loads(r['state'])
  assert state['weapon']==r['weapon'],r
  p=Path(r['shot']);im=Image.open(p).convert('RGB');assert im.size==(1920,1080)
  shutil.copy2(p,out/p.name)
  x=(n%4)*650;y=(n//4)*414
  sheet.paste(im.crop((620,300,1920,1080)).resize((650,390)),(x,y+24))
  d.text((x+10,y+5),f"{r['weapon']} / {r['fov']} / {'wall' if r['wall'] else 'clear'}",fill=(255,255,255))
 shutil.copy2(source/stage/'index.json',out/'index.json')
 sheet.save(dest/f'{stage}-inspection.png')
print(json.dumps({'screenshots':40,'contact_sheets':2,'destination':str(dest)}))
