"""Retarget the existing coffee CAD PBR materials without touching geometry."""
from pathlib import Path
import json,struct,hashlib,io
import numpy as np
from PIL import Image
S=Path(__file__).parent
source=Path(r'C:/Users/se-20/.gemini/antigravity/scratch/HowToVibeCoder/assets/models/prop_coffee_machine.glb')
b=source.read_bytes();ln=struct.unpack_from('<I',b,12)[0];d=json.loads(b[20:20+ln]);blob=b[28+ln:]
original=json.loads(json.dumps(d));oldviews=d['bufferViews'];newblob=bytearray();views=[]
# Keep accessor buffer views byte-for-byte; only unused material images disappear.
imageviews={im['bufferView'] for im in d['images']}
mapping={}
for i,v in enumerate(oldviews):
 if i in imageviews:continue
 mapping[i]=len(views);nv=dict(v);nv['byteOffset']=len(newblob);newblob+=blob[v.get('byteOffset',0):v.get('byteOffset',0)+v['byteLength']];newblob+=b'\0'*((-len(newblob))%4);views.append(nv)
for a in d['accessors']:
 if 'bufferView' in a:a['bufferView']=mapping[a['bufferView']]
settings={
 'MatteObsidian':((.025,.030,.035),0,.68),
 'PolishedBrass':((.60,.39,.15),.88,.38),
 'DarkWalnut':((1,1,1),0,.62),
 'DarkMarble':((1,1,1),0,.44),
 'MirrorChrome':((.65,.68,.70),.95,.28),
 'BurgundyEnamel':((.22,.018,.030),0,.46),
 'BrushedSteel':((.53,.56,.58),.9,.40),
 'WarmGlow':((.62,.35,.08),0,.42),
 'BrandPlaque':((.52,.34,.13),.65,.43),
 'GaugeDial':((1,1,1),0,.58),
 'RubyJewel':((.30,.012,.008),0,.34),
 'CreamPorcelain':((.82,.77,.65),0,.32),
 'PorcelainStripe':((.24,.050,.035),0,.40),
 'EspressoCrema':((.24,.105,.032),0,.42),
 'RoastedBeans':((.038,.017,.007),0,.52),
 'SmokedHopper':((.10,.075,.05),0,.45),
}
images=[];textures=[]
for m in d['materials']:
 name=m['name'];c,metal,rough=settings[name];p=m['pbrMetallicRoughness'];oldtex=p.pop('baseColorTexture',None)
 p.update(baseColorFactor=[*c,1],metallicFactor=metal,roughnessFactor=rough)
 m['doubleSided']=False;m.pop('extensions',None);m.pop('emissiveFactor',None)
 if name in ['DarkWalnut','DarkMarble','GaugeDial']:
  oldim=d['images'][d['textures'][oldtex['index']]['source']];v=oldviews[oldim['bufferView']];raw=blob[v.get('byteOffset',0):v.get('byteOffset',0)+v['byteLength']]
  im=Image.open(io.BytesIO(raw)).convert('RGB');arr=np.asarray(im).astype(np.float32)/255
  if name=='DarkWalnut':arr=np.clip(arr,0,1)**.60
  if name=='DarkMarble':arr=np.clip(arr,0,1)**.75
  out=io.BytesIO();Image.fromarray(np.uint8(np.clip(arr,0,1)*255)).save(out,format='PNG');payload=out.getvalue()
  imageidx=len(images);images.append({'name':'CoffeeUnity_'+name,'mimeType':'image/png','bufferView':len(views)})
  views.append({'buffer':0,'byteOffset':len(newblob),'byteLength':len(payload)});newblob+=payload;newblob+=b'\0'*((-len(newblob))%4)
  p['baseColorTexture']={'index':len(textures)};textures.append({'source':imageidx})
 if name=='WarmGlow':m['emissiveFactor']=[.18,.075,.018]
 if name=='RubyJewel':m['emissiveFactor']=[.11,.008,.004]
d['images']=images;d['textures']=textures;d['bufferViews']=views;d['buffers']=[{'byteLength':len(newblob)}]
d.pop('extensionsUsed',None);d.pop('extensionsRequired',None)
j=json.dumps(d,separators=(',',':')).encode();j+=b' '*((-len(j))%4)
dest=S/'prop_coffee_machine.glb';dest.write_bytes(struct.pack('<III',0x46546c67,2,28+len(j)+len(newblob))+struct.pack('<II',len(j),0x4e4f534a)+j+struct.pack('<II',len(newblob),0x004e4942)+newblob)
for oa,na in zip(original['accessors'],d['accessors']):
 ov=oldviews[oa['bufferView']];nv=views[na['bufferView']]
 assert blob[ov.get('byteOffset',0):ov.get('byteOffset',0)+ov['byteLength']]==newblob[nv['byteOffset']:nv['byteOffset']+nv['byteLength']]
assert original['nodes']==d['nodes'] and original['meshes']==d['meshes']
report={'source':str(source),'sourceSha256':hashlib.sha256(b).hexdigest(),'stagedSha256':hashlib.sha256(dest.read_bytes()).hexdigest(),'bytes':dest.stat().st_size,'geometryByteIdentical':True,'nodesByteIdentical':True,'triangles':sum(d['accessors'][p['indices']]['count']//3 for me in d['meshes'] for p in me['primitives']),'materials':d['materials'],'images':d['images'],'status':'PASS_STATIC'}
(S/'audit.json').write_text(json.dumps(report,indent=2));print(json.dumps({k:v for k,v in report.items() if k not in ['materials','images']}))
