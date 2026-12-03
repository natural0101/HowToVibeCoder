from pathlib import Path
import os,sys,subprocess
if '--worker' not in sys.argv:raise SystemExit(subprocess.run([sys.executable,'-X','utf8',__file__,'--worker'],env=dict(os.environ,OPENBLAS_NUM_THREADS='2',OMP_NUM_THREADS='2'),timeout=120).returncode)
import numpy as np,json,math
s=Path(__file__).parent;r=np.load(s/'v11d_idle_mid_predicted_raster.npz');x0,x1,y0,y1=r['crop'];names=r['names'];rows=[]
for x,y in [(850,505),(865,505),(880,505),(900,505),(915,505),(930,505),(950,505),(875,475),(875,485),(875,495),(900,490),(900,480)]:
 yy=y-y0;xx=x-x0;name=str(names[r['meshids'][yy,xx]]);m=np.load(s/f'v11d_idle_mid_render_{name}.npz');ti=int(r['triids'][yy,xx]);ids=m['index'][ti];p=m['position'][ids];face=np.cross(p[1]-p[0],p[2]-p[0]);face/=np.linalg.norm(face);n=m['normal'][ids];n/=np.linalg.norm(n,axis=1)[:,None];b=r['barys'][yy,xx];normal=b@n;normal/=np.linalg.norm(normal);rest=b@m['rest'][ids]
 rows.append({'pixel':[x,y],'module':name,'triangle':ti,'exportVertexIDs':ids.tolist(),'sourceBlender':[-rest[0],-rest[2],rest[1]],'geometricNormal':face.tolist(),'shadingNormal':normal.tolist(),'normalFaceAngleDeg':math.degrees(math.acos(np.clip(normal@face,-1,1))),'cornerNormalFaceAngleDeg':np.degrees(np.arccos(np.clip(n@face,-1,1))).tolist(),'sourceVertexPositionsBlender':[[-p[0],-p[2],p[1]] for p in m['rest'][ids]]})
(s/'v11d_hem_normal_attribution.json').write_text(json.dumps(rows,indent=2));print(json.dumps(rows,indent=2))
