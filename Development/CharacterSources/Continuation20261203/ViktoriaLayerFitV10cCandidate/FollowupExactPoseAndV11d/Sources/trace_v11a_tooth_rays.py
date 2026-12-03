from pathlib import Path
import os,sys,subprocess
if '--worker' not in sys.argv:raise SystemExit(subprocess.run([sys.executable,'-X','utf8',__file__,'--worker'],env=dict(os.environ,OPENBLAS_NUM_THREADS='2',OMP_NUM_THREADS='2'),timeout=120).returncode)
import numpy as np,json,math
s=Path(__file__).parent;t=Path(os.environ['TEMP'])/'teamon-codex-artifacts/vibecoder-review-characters/viktoria-v7b-installed';cap=json.loads((t/'v10c_ext_collar_extreme.json').read_text());cam=np.asarray(cap['camera']);f=np.asarray(cap['aim'])-cam;f/=np.linalg.norm(f);r=np.cross([0,1,0],f);r/=np.linalg.norm(r);u=np.cross(f,r);rows=[]
for prefix in ['v10c','v11a']:
 for x,y in [(1185,607),(1214,608),(1243,610)]:
  ray=f+r*((2*(x+.5)/1920-1)*math.tan(math.radians(21))*16/9)+u*((1-2*(y+.5)/1080)*math.tan(math.radians(21)));ray/=np.linalg.norm(ray);hits=[]
  for name in ['Jacket_Body','Jacket_Collar','Shirt_Body']:
   m=np.load(s/f'{prefix}_extreme_render_{name}.npz');tri=m['position'][m['index']];e1=tri[:,1]-tri[:,0];e2=tri[:,2]-tri[:,0];h=np.cross(ray,e2);det=np.einsum('ij,ij->i',e1,h);safe=np.abs(det)>1e-14;inv=np.zeros(len(det));inv[safe]=1/det[safe];tv=cam-tri[:,0];a=np.einsum('ij,ij->i',tv,h)*inv;q=np.cross(tv,e1);b=(q@ray)*inv;dist=np.einsum('ij,ij->i',e2,q)*inv;ok=safe&(a>=0)&(b>=0)&(a+b<=1)&(dist>0)
   for i in np.flatnonzero(ok):
    rest=np.array([1-a[i]-b[i],a[i],b[i]])@m['rest'][m['index'][i]];hits.append({'mesh':name,'triangle':int(i),'distance':float(dist[i]),'frontFacing':bool(det[i]>0),'sourceBlender':[-rest[0],-rest[2],rest[1]]})
  rows.append({'candidate':prefix,'pixel':[x,y],'hits':sorted(hits,key=lambda h:h['distance'])[:10]})
(s/'v11a_tooth_ray_diagnosis.json').write_text(json.dumps(rows,indent=2));print(json.dumps(rows,indent=2))
