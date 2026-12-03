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
url='https://files.makehumancommunity.org/asset_packs/suits01/suits01_cc0.zip'
r=RemoteZip(url)
with zipfile.ZipFile(r) as z:
 entries=[{'name':i.filename,'bytes':i.file_size,'compressed':i.compress_size} for i in z.infolist()]
 print(json.dumps(entries));(O/'suits01_entries.json').write_text(json.dumps({'url':url,'entries':entries,'metadata_download_bytes':r.bytes_read},indent=2))
