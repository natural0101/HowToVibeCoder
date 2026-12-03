from pathlib import Path
import sys,os,subprocess
if '--worker' not in sys.argv:raise SystemExit(subprocess.run([sys.executable,'-X','utf8',__file__,'--worker'],env=dict(os.environ,OPENBLAS_NUM_THREADS='2',OMP_NUM_THREADS='2',MKL_NUM_THREADS='2'),timeout=120).returncode)
import numpy as np,json,math
import matplotlib;matplotlib.use('Agg')
import matplotlib.pyplot as plt
s=Path(__file__).parent;out=Path(os.environ['TEMP'])/'teamon-codex-artifacts/vibecoder-review-characters/viktoria-v7b-installed';m={p.name[12:-4]:dict(np.load(p)) for p in s.glob('predicted_c_*.npz')};inter=json.loads((s/'v10c_predicted_intersections.json').read_text())['results'];names=sorted(m);colors={'Jacket_Body':'#366b9c','Jacket_Collar':'#f29a4a','Shirt_Body':'#d0edbb','Shirt_Cuff_R':'#e0ead8','Shirt_Cuff_L':'#e0ead8','Hand_R':'#d8a28a','Hand_L':'#d8a28a','Jacket_Sleeve_R':'#774b9c','Jacket_Sleeve_L':'#774b9c'}
from matplotlib.colors import to_rgb
views={'cuff':([-13.61486,.9161967,14.7521086],[-13.34454,.9961967,14.9413891],(820,1110,450,670)),'collar':([-13.53245,1.49284351,14.6286449],[-13.000001,1.49284351,15.00147],(740,925,545,660))};reports=[]
for view,(cam,aim,crop) in views.items():
 cam=np.array(cam);forward=np.array(aim)-cam;forward/=np.linalg.norm(forward);right=np.cross([0,1,0],forward);right/=np.linalg.norm(right);up=np.cross(forward,right);f=1080/(2*math.tan(math.radians(21)));x0,x1,y0,y1=crop;w=x1-x0;h=y1-y0;depth=np.full((h,w),np.inf);meshids=np.full((h,w),-1,dtype=int);triids=np.full((h,w),-1,dtype=int)
 def project(p):
  d=np.asarray(p)-cam;z=d@forward;return np.column_stack((960+(d@right)/z*f,540-(d@up)/z*f,z))
 for mi,name in enumerate(names):
  row=m[name];p=row['position'];proj=project(p)
  for ti,ids in enumerate(row['index']):
   t=p[ids];normal=np.cross(t[1]-t[0],t[2]-t[0]);
   if normal@(t.mean(0)-cam)>=0:continue
   q=proj[ids];lo=np.maximum(np.floor(q[:,:2].min(0)).astype(int),[x0,y0]);hi=np.minimum(np.ceil(q[:,:2].max(0)).astype(int),[x1-1,y1-1]);
   if np.any(hi<lo) or q[:,2].min()<=0:continue
   xs,ys=np.meshgrid(np.arange(lo[0],hi[0]+1)+.5,np.arange(lo[1],hi[1]+1)+.5);a,b,c=q;den=(b[1]-c[1])*(a[0]-c[0])+(c[0]-b[0])*(a[1]-c[1]);
   if abs(den)<1e-10:continue
   wa=((b[1]-c[1])*(xs-c[0])+(c[0]-b[0])*(ys-c[1]))/den;wb=((c[1]-a[1])*(xs-c[0])+(a[0]-c[0])*(ys-c[1]))/den;wc=1-wa-wb;inside=(wa>=-1e-7)&(wb>=-1e-7)&(wc>=-1e-7);z=1/(wa/a[2]+wb/b[2]+wc/c[2]);sl=(slice(lo[1]-y0,hi[1]-y0+1),slice(lo[0]-x0,hi[0]-x0+1));mask=inside&(z<depth[sl]);depth[sl][mask]=z[mask];meshids[sl][mask]=mi;triids[sl][mask]=ti
 rgb=np.ones((h,w,3))*.16
 for mi,name in enumerate(names):rgb[meshids==mi]=to_rgb(colors[name])
 fig,ax=plt.subplots(figsize=(11,6),dpi=140);ax.imshow(rgb,extent=(x0,x1,y1,y0),interpolation='nearest');visible=[]
 for group in inter:
  if view=='cuff' and 'Shirt_Cuff_R' not in group['meshes']:continue
  if view=='collar' and group['meshes']!=['Jacket_Collar','Jacket_Body']:continue
  for seg in group['segments']:
   q=project(seg['points']);mid=project(np.mean(seg['points'],axis=0)[None,:])[0];x,y=int(mid[0])-x0,int(mid[1])-y0
   if not (0<=x<w and 0<=y<h):continue
   gap=mid[2]-depth[y,x]
   if abs(gap)<.0015:
    ax.plot(q[:,0],q[:,1],color='#ff254f',lw=1,alpha=.9);visible.append({'meshes':group['meshes'],'pixel':mid[:2].tolist(),'depthGapMm':float(gap*1000),'a':seg['a'],'b':seg['b']})
 ax.set_xlim(x0,x1);ax.set_ylim(y1,y0);ax.set_title(view+' — predicted mesh IDs from measured pose; red = exposed layer intersections');ax.set_xlabel('Screenshot pixel X');ax.set_ylabel('Screenshot pixel Y');fig.tight_layout();png=out/('v10c_predicted_'+view+'_geometry_ids.png');fig.savefig(png);plt.close(fig)
 reports.append({'view':view,'visibleIntersectionSegments':visible,'image':str(png),'visibleMeshes':{name:int((meshids==mi).sum()) for mi,name in enumerate(names) if (meshids==mi).any()}})
 np.savez_compressed(s/('v10c_predicted_'+view+'_raster.npz'),depth=depth,meshids=meshids,triids=triids,crop=crop,names=names)
(s/'v10c_predicted_visible_intersections.json').write_text(json.dumps(reports,indent=2));print(json.dumps([{'view':r['view'],'exposedIntersections':len(r['visibleIntersectionSegments']),'visibleMeshes':r['visibleMeshes'],'image':r['image']} for r in reports],indent=2))
