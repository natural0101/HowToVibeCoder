from pathlib import Path
import sys,os,subprocess
if '--worker' not in sys.argv:raise SystemExit(subprocess.run([sys.executable,'-X','utf8',__file__,'--worker'],env=dict(os.environ,OPENBLAS_NUM_THREADS='2',OMP_NUM_THREADS='2',MKL_NUM_THREADS='2'),timeout=120).returncode)
import numpy as np,json,struct,hashlib
s=Path(__file__).parent
exec((s/'verify_scoped_v8.py').read_text(encoding='utf-8-sig').split('old=GLB(')[0])
base=s.parent.parent/'models/candidates';old=GLB(base/'viktoria_wrist_neckline_v9_20261203/Viktoria_LOD0_Idle_Time0.glb');new=GLB(base/'viktoria_layer_fit_v10c_20261203/Viktoria_LOD0_Idle_Time0.glb')
def meshdata(glb,name):
 p=glb.mesh(name)['primitives'][0];a=p['attributes'];rest=glb.acc(a['POSITION']).astype(float);rest[:,0]*=-1;n=glb.acc(a['NORMAL']).astype(float);n[:,0]*=-1;idx=glb.acc(p['indices']).reshape(-1,3);idx=idx[:,[0,2,1]];return rest,n,idx,glb.acc(a['JOINTS_0']),glb.acc(a['WEIGHTS_0'])
def matrix(rest,joints,weights):
 h=np.column_stack([rest,np.ones(len(rest))]);a=np.zeros((len(rest),49,4));rows=np.arange(len(rest))
 for k in range(4):a[rows,joints[:,k]]+=h*weights[:,k,None]
 return a.reshape(len(rest),196)
names=sorted(p.name[7:-4] for p in s.glob('actual_*.npz'));aa=[];yy=[];allsets=[]
for name in names:
 p=np.load(s/('actual_'+name+'.npz'));rest,n,idx,j,w=meshdata(old,name);assert np.max(abs(p['rest']-rest))<1e-7 and np.array_equal(idx,p['index']),name;a=matrix(rest,j,w);allsets.append((name,a,p));aa.append(a[::3]);yy.append(p['position'][::3])
a=np.concatenate(aa);y=np.concatenate(yy);coef,res,rank,svals=np.linalg.lstsq(a,y,rcond=1e-10);errors={name:float(np.max(np.linalg.norm(a@coef-p['position'],axis=1))) for name,a,p in allsets};assert max(errors.values())<2e-5,errors
_,singular,vt=np.linalg.svd(a,full_matrices=False);null=vt[rank:].T;null_activation={}
for name in names:
 r,n,ix,j,w=meshdata(new,name);null_activation[name]=float(np.max(np.linalg.norm(matrix(r,j,w)@null,axis=1)))
assert max(null_activation.values())<1e-7,null_activation
binpath=s/'v10c_predicted_pose.bin'
with binpath.open('wb') as f:
 f.write(struct.pack('<ii',0x39504f53,len(names)))
 for name in names:
  rest,n,idx,j,w=meshdata(new,name);position=matrix(rest,j,w)@coef;namebytes=name.encode();f.write(struct.pack('<i',len(namebytes)));f.write(namebytes);f.write(struct.pack('<ii',len(rest),idx.size))
  for array in [rest,position,n]:f.write(np.asarray(array,dtype='<f4').tobytes())
  f.write(np.asarray(idx,dtype='<i4').tobytes())
report={'status':'V10_PREDICTED_FROM_MEASURED_SKIN_FIELD_NOT_FRESH_UNITY_ACCEPTANCE','newWeightFieldNullspaceActivation':null_activation,'rank':int(rank),'columns':196,'holdoutAndTrainingMaxErrorMetres':errors,'predictionBinary':str(binpath)};(s/'v10c_measured_skin_prediction.json').write_text(json.dumps(report,indent=2));print(json.dumps(report,indent=2))
