import io,urllib.request,zipfile,json
from pathlib import Path
O=Path(__file__).parent
class RemoteZip(io.RawIOBase):
 def __init__(self,url):
  self.url=url;self.pos=0;self.total=int(urllib.request.urlopen(urllib.request.Request(url,method='HEAD'),timeout=20).headers['Content-Length']);self.bytes_read=0
 def seekable(self):return True
 def readable(self):return True
 def tell(self):return self.pos
 def seek(self,offset,whence=0):
  self.pos=offset if whence==0 else self.pos+offset if whence==1 else self.total+offset;return self.pos
 def read(self,n=-1):
  if n<0:n=self.total-self.pos
  n=min(n,self.total-self.pos)
  if not n:return b''
  r=urllib.request.urlopen(urllib.request.Request(self.url,headers={'Range':f'bytes={self.pos}-{self.pos+n-1}'}),timeout=30)
  assert r.status==206,'Server must honor range, no full-pack download'
  b=r.read(n);self.pos+=len(b);self.bytes_read+=len(b);return b
if __name__=='__main__':
 import hashlib
 wanted=['male_elegantsuit01','male_casualsuit05']
 r=RemoteZip('https://files.makehumancommunity.org/asset_packs/makehuman_system_assets/makehuman_system_assets_cc0.zip');receipt=[]
 with zipfile.ZipFile(r) as z:
  for n in z.namelist():
   if (any('/'+name+'/' in n for name in wanted) and n.endswith(('.obj','.mhclo','.mhmat','.thumb'))) or n=='packs/makehuman_system_assets.json':
    p=O/'sources'/n;p.parent.mkdir(parents=True,exist_ok=True);data=z.read(n);p.write_bytes(data);receipt.append({'entry':n,'bytes':len(data),'sha256':hashlib.sha256(data).hexdigest()})
 print(json.dumps({'network_bytes':r.bytes_read,'files':receipt}));(O/'system_download_receipt.json').write_text(json.dumps({'source':r.url,'network_bytes':r.bytes_read,'files':receipt},indent=2))
