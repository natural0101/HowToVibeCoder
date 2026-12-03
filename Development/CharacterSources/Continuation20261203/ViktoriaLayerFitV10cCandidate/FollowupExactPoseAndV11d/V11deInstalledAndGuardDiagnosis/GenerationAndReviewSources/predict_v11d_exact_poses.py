"""CPU exact-pose raster attribution and independently validated skin matrices. PNG only TEMP."""
from pathlib import Path
import sys,os,subprocess
if '--worker' not in sys.argv:raise SystemExit(subprocess.run([sys.executable,'-X','utf8',__file__,'--worker'],env=dict(os.environ,OPENBLAS_NUM_THREADS='2',OMP_NUM_THREADS='2',MKL_NUM_THREADS='2'),timeout=120).returncode)
import numpy as np,json,struct,math,collections
from PIL import Image
import matplotlib;matplotlib.use('Agg')
import matplotlib.pyplot as plt
from matplotlib.colors import to_rgb
s=Path(__file__).parent;temp=Path(os.environ['TEMP'])/'teamon-codex-artifacts/vibecoder-review-characters/viktoria-v7b-installed'
exec((s/'verify_scoped_v8.py').read_text(encoding='utf-8-sig').split('old=GLB(')[0]);glb=GLB(s.parents[1]/'models/candidates/viktoria_layer_fit_v10c_20261203/Viktoria_LOD0_Idle_Time0.glb')
def load(label):
 data=(s/f'v10c_{label}_actual_pose.bin').read_bytes();offset=0
 def read(fmt):
  nonlocal offset
  z=struct.unpack_from(fmt,data,offset);offset+=struct.calcsize(fmt);return z
 magic,count=read('<ii');assert magic==0x39504f53 and count==15;meshes={}
 for k in range(count):
  n=read('<i')[0];name=data[offset:offset+n].decode();offset+=n;nv,ni=read('<ii');row={}
  for key in ['rest','position','normal']:
   row[key]=np.frombuffer(data,dtype='<f4',count=nv*3,offset=offset).reshape(-1,3).astype(float);offset+=nv*12
  row['index']=np.frombuffer(data,dtype='<i4',count=ni,offset=offset).reshape(-1,3).copy();offset+=ni*4;meshes[name]=row
 assert offset==len(data)
 sk=json.loads((s/f'v10c_{label}_actual_pose.skin.json').read_text());mats=np.asarray(sk['worldSkinMatrices']).reshape(49,4,4).transpose(0,2,1);errors={}
 assert sk['jointNames']==[glb.j['nodes'][i]['name'] for i in glb.j['skins'][0]['joints']];predictions={}
 for name,row in meshes.items():
  p=glb.mesh(name)['primitives'][0];a=p['attributes'];rest=glb.acc(a['POSITION']).astype(float);rest[:,0]*=-1;assert np.max(abs(rest-row['rest']))<1e-7
  idx=glb.acc(p['indices']).reshape(-1,3)[:,[0,2,1]];assert np.array_equal(idx,row['index']);j=glb.acc(a['JOINTS_0']);w=glb.acc(a['WEIGHTS_0']);h=np.column_stack([rest,np.ones(len(rest))]);pred=np.zeros((len(rest),4))
  for k in range(4):pred+=np.einsum('vij,vj->vi',mats[j[:,k]],h)*w[:,k,None]
  predictions[name]=pred[:,:3];errors[name]=float(np.max(np.linalg.norm(pred[:,:3]-row['position'],axis=1)));np.savez_compressed(s/f'v10c_{label}_actual_{name}.npz',**row)
 x=np.concatenate([np.column_stack([predictions[n],np.ones(len(predictions[n]))])[::3] for n in meshes]);y=np.concatenate([meshes[n]['position'][::3] for n in meshes]);affine=np.linalg.lstsq(x,y,rcond=None)[0];corrected={n:float(np.max(np.linalg.norm(np.column_stack([predictions[n],np.ones(len(predictions[n]))])@affine-meshes[n]['position'],axis=1))) for n in meshes}
 (s/f'v10c_{label}_skin_matrix_validation.json').write_text(json.dumps({'rawWorldSkinMatrixErrors':errors,'fitSingleCommonAffine':affine.tolist(),'commonAffineHoldoutAndTrainingErrors':corrected,'policy':'BakeMesh(false) transformed to world introduces a common scale relative to GPU skinning. Raster uses exact captured bone.localToWorldMatrix*bindpose LBS, verified against BakeMesh with a single common affine and20micrometre holdout bound. Both representations retained; screenshot alignment required.'},indent=2))
 assert max(corrected.values())<2e-5,corrected
 for n,row in meshes.items():
  row['bakePosition']=row['position'].copy();row['position']=predictions[n];np.savez_compressed(s/f'v10c_{label}_render_{n}.npz',**row)
 candidate=GLB(s.parents[1]/'models/candidates/viktoria_inner_shirt_fit_v11d_20261203/Viktoria_LOD0_Idle_Time0.glb')
 for name in meshes:
  a=candidate.mesh(name)['primitives'][0];attrs=a['attributes'];rest=candidate.acc(attrs['POSITION']).astype(float);rest[:,0]*=-1;normal=candidate.acc(attrs['NORMAL']).astype(float);normal[:,0]*=-1;j=candidate.acc(attrs['JOINTS_0']);w=candidate.acc(attrs['WEIGHTS_0']);h=np.column_stack([rest,np.ones(len(rest))]);pred=np.zeros((len(rest),4));norm=np.zeros((len(rest),3))
  for k in range(4):
   pred+=np.einsum('vij,vj->vi',mats[j[:,k]],h)*w[:,k,None];norm+=np.einsum('vij,vj->vi',mats[j[:,k],:3,:3],normal)*w[:,k,None]
  norm/=np.linalg.norm(norm,axis=1)[:,None];idx=candidate.acc(a['indices']).reshape(-1,3)[:,[0,2,1]];meshes[name]={'rest':rest,'position':pred[:,:3],'normal':norm,'index':idx};np.savez_compressed(s/f'v11d_{label}_render_{name}.npz',**meshes[name])
 return meshes,errors
colors={'Jacket_Body':'#366b9c','Jacket_Collar':'#f29a4a','Shirt_Body':'#d0edbb','Shirt_Cuff_R':'#e0ead8','Shirt_Cuff_L':'#e0ead8','Hand_R':'#d8a28a','Hand_L':'#d8a28a','Jacket_Sleeve_R':'#774b9c','Jacket_Sleeve_L':'#774b9c','Shirt_CollarStand':'#ffe66d','Shirt_CollarLeaf_L':'#e0e080','Shirt_CollarLeaf_R':'#e0e080','Jacket_Lapel_L':'#64c0c6','Jacket_Lapel_R':'#64c0c6','Trousers':'#c67090'}
reports=[]
for label,view,crop in [('extreme','v10c_ext_collar_extreme',(1140,1320,570,650)),('idle_mid','v10c_ext_hem_mid',(500,1400,300,800))]:
 meshes,errors=load(label);names=sorted(meshes);capture=json.loads((temp/(view+'.json')).read_text());cam=np.asarray(capture['camera']);forward=np.asarray(capture['aim'])-cam;forward/=np.linalg.norm(forward);right=np.cross([0,1,0],forward);right/=np.linalg.norm(right);up=np.cross(forward,right);f=1080/(2*math.tan(math.radians(21)));x0,x1,y0,y1=crop;w=x1-x0;h=y1-y0;depth=np.full((h,w),np.inf);meshids=np.full((h,w),-1,dtype=int);triids=np.full((h,w),-1,dtype=int);barys=np.zeros((h,w,3))
 def project(p):
  d=p-cam;z=d@forward;return np.column_stack((960+(d@right)/z*f,540-(d@up)/z*f,z))
 for mi,name in enumerate(names):
  row=meshes[name];p=row['position'];proj=project(p)
  for ti,ids in enumerate(row['index']):
   t=p[ids];normal=np.cross(t[1]-t[0],t[2]-t[0])
   if normal@(t.mean(0)-cam)>=0:continue
   q=proj[ids];lo=np.maximum(np.floor(q[:,:2].min(0)).astype(int),[x0,y0]);hi=np.minimum(np.ceil(q[:,:2].max(0)).astype(int),[x1-1,y1-1])
   if np.any(hi<lo) or q[:,2].min()<=0:continue
   xs,ys=np.meshgrid(np.arange(lo[0],hi[0]+1)+.5,np.arange(lo[1],hi[1]+1)+.5);a,b,c=q;den=(b[1]-c[1])*(a[0]-c[0])+(c[0]-b[0])*(a[1]-c[1])
   if abs(den)<1e-10:continue
   wa=((b[1]-c[1])*(xs-c[0])+(c[0]-b[0])*(ys-c[1]))/den;wb=((c[1]-a[1])*(xs-c[0])+(a[0]-c[0])*(ys-c[1]))/den;wc=1-wa-wb;inside=(wa>=-1e-7)&(wb>=-1e-7)&(wc>=-1e-7);z=1/(wa/a[2]+wb/b[2]+wc/c[2]);sl=(slice(lo[1]-y0,hi[1]-y0+1),slice(lo[0]-x0,hi[0]-x0+1));mask=inside&(z<depth[sl]);depth[sl][mask]=z[mask];meshids[sl][mask]=mi;triids[sl][mask]=ti;barys[sl][mask]=np.stack([wa/a[2]*z,wb/b[2]*z,wc/c[2]*z],axis=-1)[mask]
 rgb=np.ones((h,w,3))*.16
 for mi,name in enumerate(names):rgb[meshids==mi]=to_rgb(colors[name])
 fig,ax=plt.subplots(figsize=(12,5),dpi=140);ax.imshow(rgb,extent=(x0,x1,y1,y0),interpolation='nearest');ax.set_title(label+' — V11d candidate predicted with captured Unity skin matrices');ax.set_xlabel('Screenshot pixel X');ax.set_ylabel('Screenshot pixel Y');fig.tight_layout();png=temp/f'v11d_{label}_predicted_geometry_ids.png';fig.savefig(png);plt.close(fig)
 img=np.asarray(Image.open(temp/(view+'.png')).convert('RGB'))[y0:y1,x0:x1];bright=(img.min(2)>75)&(img.max(2)-img.min(2)<60)&(meshids>=0)
 pixels=[]
 if label=='extreme':
  yy,xx=np.indices((h,w));bright&=(yy+y0>=600)&(yy+y0<=620)&(xx+x0>=1160)&(xx+x0<=1280)
  for yy,xx in zip(*np.where(bright)):
   name=names[meshids[yy,xx]];row=meshes[name];ti=int(triids[yy,xx]);ids=row['index'][ti];source=barys[yy,xx]@row['rest'][ids];pixels.append({'pixel':[int(xx+x0),int(yy+y0)],'mesh':name,'triangle':ti,'sourceUnity':source.tolist(),'sourceBlender':[-source[0],-source[2],source[1]]})
 np.savez_compressed(s/f'v11d_{label}_predicted_raster.npz',depth=depth,meshids=meshids,triids=triids,barys=barys,crop=crop,names=names)
 reports.append({'view':label,'skinMatrixMaxErrorsMetres':errors,'image':str(png),'visibleMeshes':{name:int((meshids==mi).sum()) for mi,name in enumerate(names) if (meshids==mi).any()},'brightToothAttributionCounts':dict(collections.Counter(p['mesh'] for p in pixels)),'brightToothPixels':pixels})
(s/'v11d_predicted_surface_attribution.json').write_text(json.dumps(reports,indent=2));print(json.dumps([{k:v for k,v in r.items() if k not in ['brightToothPixels','skinMatrixMaxErrorsMetres']} for r in reports],indent=2))
