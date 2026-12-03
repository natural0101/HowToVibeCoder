from pathlib import Path
import os,sys,subprocess
if '--worker' not in sys.argv:raise SystemExit(subprocess.run([sys.executable,'-X','utf8',__file__,'--worker'],env=dict(os.environ,OPENBLAS_NUM_THREADS='2',OMP_NUM_THREADS='2'),timeout=120).returncode)
s=Path(__file__).parent
exec((s/'verify_scoped_v11d.py').read_text().split('old=GLB(')[0]);rows=[]
snap=json.loads((s/'v10c_extreme_actual_pose.skin.json').read_text());mats=np.asarray(snap['worldSkinMatrices']).reshape(49,4,4).transpose(0,2,1)
for lod,name in [(1,'Jacket_Sleeve_R'),(2,'Jacket_Sleeve_L')]:
 for stage,folder,filename in [('v7b','viktoria_collar_v7b_20261203',f'Viktoria_LOD{lod}_Neutral.glb'),('v10c','viktoria_layer_fit_v10c_lods_20261203',f'Viktoria_LOD{lod}_Idle_Time0.glb'),('v11d','viktoria_inner_shirt_fit_v11d_lods_20261203',f'Viktoria_LOD{lod}_Neutral.glb')]:
  g=GLB(base/folder/filename);p=g.mesh(name)['primitives'][0];a=p['attributes'];rest=g.acc(a['POSITION']).astype(float);rest[:,0]*=-1;ix=g.acc(p['indices']).reshape(-1,3)[:,[0,2,1]];j=g.acc(a['JOINTS_0']);w=g.acc(a['WEIGHTS_0']);h=np.column_stack([rest,np.ones(len(rest))]);pos=np.zeros((len(rest),4));mat=np.zeros((len(rest),3,3))
  for k in range(4):pos+=np.einsum('vij,vj->vi',mats[j[:,k]],h)*w[:,k,None];mat+=mats[j[:,k],:3,:3]*w[:,k,None,None]
  pos=pos[:,:3];n=np.cross(rest[ix[:,1]]-rest[ix[:,0]],rest[ix[:,2]]-rest[ix[:,0]]);pn=np.cross(pos[ix[:,1]]-pos[ix[:,0]],pos[ix[:,2]]-pos[ix[:,0]]);expected=np.einsum('tij,tj->ti',mat[ix].mean(axis=1),n);badix=np.flatnonzero(np.einsum('ti,ti->t',pn,expected)<-1e-14)
  row={'lod':lod,'stage':stage,'module':name,'badTriangles':badix.tolist(),'restAreaMm2':(.5*np.linalg.norm(n[badix],axis=1)*1e6).tolist(),'posedAreaMm2':(.5*np.linalg.norm(pn[badix],axis=1)*1e6).tolist(),'geometryWeightSha256':hashlib.sha256(rest[ix].tobytes()+j[ix].tobytes()+w[ix].tobytes()).hexdigest()};rows.append(row)
for lod in [1,2]:assert len(set(r['geometryWeightSha256'] for r in rows if r['lod']==lod))==1
report={'status':'TWO_PREEXISTING_EXTREME_POSE_FAR_SLEEVE_INVERSIONS_CONFIRMED','v11dIntroducedInversions':0,'rows':rows,'acceptance':'Root decision and real pixels pending; do not mark whole model pass.'};(s/'v11d_far_extreme_baseline_receipt.json').write_text(json.dumps(report,indent=2));print(json.dumps(report))
