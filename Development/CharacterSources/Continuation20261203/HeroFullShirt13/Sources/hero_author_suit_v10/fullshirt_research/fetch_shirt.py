from pathlib import Path
import sys,zipfile,json,hashlib
O=Path(__file__).parent
sys.path.insert(0,str(O.parent.parent/'hero_tailoring_v9/source_research'))
from fetch_system_selected import RemoteZip
url='https://files.makehumancommunity.org/asset_packs/makehuman_system_assets/makehuman_system_assets_cc0.zip'
r=RemoteZip(url);rows=[]
with zipfile.ZipFile(r) as z:
    for n in z.namelist():
        if '/male_casualsuit03/' in n and n.endswith(('.obj','.mhclo','.mhmat','.thumb')):
            data=z.read(n);p=O/'sources'/n;p.parent.mkdir(parents=True,exist_ok=True);p.write_bytes(data);rows.append({'entry':n,'bytes':len(data),'sha256':hashlib.sha256(data).hexdigest()})
(O/'source_receipt.json').write_text(json.dumps({'source':url,'networkBytes':r.bytes_read,'files':rows},indent=2));print(json.dumps(rows))
