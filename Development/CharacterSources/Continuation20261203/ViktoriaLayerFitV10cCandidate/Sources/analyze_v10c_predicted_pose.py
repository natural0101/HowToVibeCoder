"""CPU projection and intersections from exact Unity BakeMesh binary, never starts Unity."""
from pathlib import Path
import sys,os,subprocess
if '--worker' not in sys.argv:raise SystemExit(subprocess.run([sys.executable,'-X','utf8',__file__,'--worker'],env=dict(os.environ,OPENBLAS_NUM_THREADS='2',OMP_NUM_THREADS='2',MKL_NUM_THREADS='2'),timeout=120).returncode)
import numpy as np,json,struct,itertools
s=Path(__file__).parent;data=(s/'v10c_predicted_pose.bin').read_bytes();offset=0
def read(fmt):
 global offset
 z=struct.unpack_from(fmt,data,offset);offset+=struct.calcsize(fmt);return z
magic,count=read('<ii');assert magic==0x39504f53 and count==9;meshes={}
for k in range(count):
 length=read('<i')[0];name=data[offset:offset+length].decode();offset+=length;nv,ni=read('<ii');arr={}
 for key in ['rest','position','normal']:
  arr[key]=np.frombuffer(data,dtype='<f4',count=nv*3,offset=offset).reshape(-1,3).astype(float);offset+=nv*12
 arr['index']=np.frombuffer(data,dtype='<i4',count=ni,offset=offset).reshape(-1,3).copy();offset+=ni*4;meshes[name]=arr
assert offset==len(data)
# Exact segment/triangle test; same-surface adjacent triangles excluded below.
def segment_triangle(p,q,tri):
 d=q-p;e1=tri[1]-tri[0];e2=tri[2]-tri[0];h=np.cross(d,e2);det=e1@h
 if abs(det)<1e-14:return None
 inv=1/det;t=p-tri[0];u=(t@h)*inv
 if u< -1e-7 or u>1.0000001:return None
 z=np.cross(t,e1);v=(d@z)*inv
 if v< -1e-7 or u+v>1.0000001:return None
 f=(e2@z)*inv
 return p+f*d if -1e-7<=f<=1.0000001 else None
def intersections(an,bn):
 a=meshes[an];b=meshes[bn];ta=a['position'][a['index']];tb=b['position'][b['index']];alo=ta.min(1);ahi=ta.max(1);blo=tb.min(1);bhi=tb.max(1);segments=[];pairs=0
 for ia,t in enumerate(ta):
  candidates=np.flatnonzero(np.all(bhi>=alo[ia]-1e-9,axis=1)&np.all(blo<=ahi[ia]+1e-9,axis=1))
  for ib in candidates:
   if an==bn and (ib<=ia or len(set(a['index'][ia])&set(b['index'][ib]))):continue
   pairs+=1;points=[]
   for source,target in [(t,tb[ib]),(tb[ib],t)]:
    for e in [(0,1),(1,2),(2,0)]:
     hit=segment_triangle(source[e[0]],source[e[1]],target)
     if hit is not None and all(np.linalg.norm(hit-v)>1e-6 for v in points):points.append(hit)
   if len(points)>=2:
    distances=[(np.linalg.norm(x-y),x,y) for x,y in itertools.combinations(points,2)];length,x,y=max(distances,key=lambda z:z[0])
    if length>1e-5:segments.append({'a':int(ia),'b':int(ib),'lengthMm':float(length*1000),'points':[x.tolist(),y.tolist()]})
 return {'meshes':[an,bn],'candidatePairs':pairs,'segments':segments,'count':len(segments),'totalLengthMm':sum(z['lengthMm'] for z in segments)}
results=[]
for a,b in [('Shirt_Cuff_R','Shirt_Cuff_R'),('Shirt_Cuff_R','Jacket_Sleeve_R'),('Shirt_Cuff_R','Hand_R'),('Jacket_Collar','Jacket_Body')]:
 r=intersections(a,b);results.append(r);print(a,b,'segments',r['count'],'mm',r['totalLengthMm'],flush=True)
(s/'v10c_predicted_intersections.json').write_text(json.dumps({'status':'PREDICTED_GEOMETRY_INTERSECTIONS_FROM_MEASURED_SKIN_FIELD','results':results},indent=2))
# Save exact world/rest data for subsequent cheap CPU views; screenshots remain TEMP.
for name,m in meshes.items():np.savez_compressed(s/('predicted_c_'+name+'.npz'),**m)
print('POSED_GEOMETRY_SAVED',len(meshes))
