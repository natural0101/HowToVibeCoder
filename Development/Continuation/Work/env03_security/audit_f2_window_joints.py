from pathlib import Path
import ast,json,re,struct,itertools,os,sys,subprocess,time
for name in ('OMP_NUM_THREADS','OPENBLAS_NUM_THREADS','MKL_NUM_THREADS','NUMEXPR_NUM_THREADS','VECLIB_MAXIMUM_THREADS'):
    os.environ[name]='2'
if '--worker' not in sys.argv:
    result=subprocess.run([sys.executable,__file__,'--worker'],env=os.environ.copy(),timeout=120)
    raise SystemExit(result.returncode)
import numpy as np
started=time.monotonic()
BASE=Path(__file__).parent
ROOT=Path(r'C:/Users/se-20/.gemini/antigravity/scratch/HowToVibeCoder_Unity')
tree=ast.parse((BASE/'audit_frame_overlap.py').read_text())
exec(compile(ast.Module(body=[n for n in tree.body if isinstance(n,ast.FunctionDef)],type_ignores=[]),'<audit helpers>','exec'))
j,acc=glb(ROOT/'Assets/Models/Floor2_CAD/f2_window_bay.glb')
local=[];all_local=[];all_normals=[];all_materials=[]
for prim in j['meshes'][0]['primitives']:
    inds=acc(prim['indices']).reshape(-1,3)
    tris=acc(prim['attributes']['POSITION'])[inds].astype(float)
    norms=acc(prim['attributes']['NORMAL'])[inds].astype(float)
    all_local.extend(tris);all_normals.extend(norms);all_materials.extend([j['materials'][prim['material']]['name']]*len(tris))
    if j['materials'][prim['material']]['name']!='Black anodized frame':continue
    local.extend(acc(prim['attributes']['POSITION'])[acc(prim['indices']).reshape(-1,3)].astype(float))
instances=[]
for b in re.split(r'(?m)^--- ',(ROOT/'Assets/Scenes/Floor2_HR.unity').read_text(encoding='utf-8-sig')):
    if not b.startswith('!u!1001 ') or 'guid: 0ad4b71b650d9ce4aa20d0059618d4ba' not in b:continue
    v=dict(re.findall(r'propertyPath: ([^\r\n]+)\s+value: ([^\r\n]*)',b))
    p=np.array([float(v.get('m_LocalPosition.'+a,0)) for a in 'xyz'])
    s=np.array([float(v.get('m_LocalScale.'+a,1)) for a in 'xyz'])
    x,y,z,w=[float(v.get('m_LocalRotation.'+a,1 if a=='w' else 0)) for a in 'xyzw']
    r=np.array([[1-2*(y*y+z*z),2*(x*y-z*w),2*(x*z+y*w)],[2*(x*y+z*w),1-2*(x*x+z*z),2*(y*z-x*w)],[2*(x*z-y*w),2*(y*z+x*w),1-2*(x*x+y*y)]])
    tris=np.array(local)*s@r.T+p
    normals=np.cross(tris[:,1]-tris[:,0],tris[:,2]-tris[:,0]);magnitudes=np.linalg.norm(normals,axis=1)
    normals=normals/np.maximum(magnitudes[:,None],1e-30)
    axes=np.argmax(np.abs(normals),axis=1);groups={}
    for axis in range(3):
        eligible=np.flatnonzero((axes==axis)&(np.abs(normals[:,axis])>.99999)&(magnitudes>1e-10)&(np.ptp(tris[:,:,axis],axis=1)<1e-5))
        for index in eligible:
            key=(axis,round(float(tris[index,0,axis])/1e-5))
            groups.setdefault(key,[]).append(int(index))
    parent=re.search(r'm_TransformParent: \{fileID: ([^}]+)',b).group(1)
    instances.append(dict(id=b.splitlines()[0],parent=parent,pos=p.tolist(),scale=s.tolist(),tris=tris,groups=groups,normals=normals,rotation=r))
overlaps=[]
candidate_pairs=0
for a,b in itertools.chain(itertools.combinations(instances,2),[(instances[0],instances[0])]):
    if np.any(np.minimum(a['tris'].max((0,1)),b['tris'].max((0,1)))-np.maximum(a['tris'].min((0,1)),b['tris'].min((0,1))) < -1e-5):continue
    for (axis,plane_bin),ids_a in a['groups'].items():
        ids_b=sum((b['groups'].get((axis,plane_bin+d),[]) for d in (-1,0,1)),[])
        if not ids_b:continue
        other=[i for i in range(3) if i!=axis]
        ta=a['tris'][ids_a];tb=b['tris'][ids_b]
        pa=ta[:,:,other];pb=tb[:,:,other]
        amin,amax=pa.min(1),pa.max(1);bmin,bmax=pb.min(1),pb.max(1)
        candidates=np.all(np.minimum(amax[:,None],bmax[None])-np.maximum(amin[:,None],bmin[None])>1e-8,axis=2)
        candidates &= np.abs(ta[:,None,0,axis]-tb[None,:,0,axis])<=1e-5
        for ia,ib in np.argwhere(candidates):
            if a is b and ids_a[ia]>=ids_b[ib]:continue
            candidate_pairs+=1;area=clipped(pa[ia],pb[ib])
            if area<=1e-7:continue
            na=a['normals'][ids_a[ia],axis];nb=b['normals'][ids_b[ib],axis]
            overlaps.append(dict(internal=a is b,a=a['pos'],b=b['pos'],idA=a['id'],idB=b['id'],triangleA=ids_a[ia],triangleB=ids_b[ib],axis=axis,plane=float(ta[ia,0,axis]),area=float(area),sameFacing=bool(na*nb>0),overlapBoundsMin=np.maximum(ta[ia].min(0),tb[ib].min(0)).tolist(),overlapBoundsMax=np.minimum(ta[ia].max(0),tb[ib].max(0)).tolist()))
origin=np.array([0,1.66,19.]);forward=np.array([-7,-.06,-13.]);forward/=np.linalg.norm(forward)
right=np.cross([0,1,0],forward);right/=np.linalg.norm(right);up=np.cross(forward,right)
pixel_hits=[]
for px,py in [(1755,40),(1790,65),(1815,80),(1824,96),(1805,73)]:
    focal=540/np.tan(np.deg2rad(40));direction=forward+right*((px-960)/focal)+up*((540-py)/focal);direction/=np.linalg.norm(direction)
    hits=[]
    for inst in instances:
        if not(-8<inst['pos'][0]<=-4 and inst['pos'][2]>16):continue
        tr=np.array(all_local)*np.array(inst['scale'])@inst['rotation'].T+np.array(inst['pos'])
        normals=np.array(all_normals)/np.array(inst['scale'])@inst['rotation'].T
        normals/=np.maximum(np.linalg.norm(normals,axis=2)[:,:,None],1e-30)
        e1=tr[:,1]-tr[:,0];e2=tr[:,2]-tr[:,0];h=np.cross(np.broadcast_to(direction,e2.shape),e2);det=np.einsum('ij,ij->i',e1,h)
        safe=np.abs(det)>1e-10;inv=1/np.where(safe,det,1);svec=origin-tr[:,0];u=inv*np.einsum('ij,ij->i',svec,h);q=np.cross(svec,e1);v=inv*np.einsum('ij,j->i',q,direction);distance=inv*np.einsum('ij,ij->i',e2,q)
        for ix in np.flatnonzero(safe&(u>=0)&(v>=0)&(u+v<=1)&(distance>0)):
            face=np.cross(e1[ix],e2[ix]);face/=np.linalg.norm(face)
            shade=normals[ix,0]*(1-u[ix]-v[ix])+normals[ix,1]*u[ix]+normals[ix,2]*v[ix];shade/=np.linalg.norm(shade)
            hits.append(dict(instance=inst['pos'],material=all_materials[ix],triangle=int(ix),distance=float(distance[ix]),point=(origin+direction*distance[ix]).tolist(),faceDotNormal=float(np.dot(face,shade)),faceNormal=face.tolist(),shadingNormal=shade.tolist(),vertices=tr[ix].tolist()))
    pixel_hits.append(dict(pixel=[px,py],hits=sorted(hits,key=lambda h:h['distance'])[:6]))
near=[o for o in overlaps if o['sameFacing'] and o['a'][0]==-4.9375 and o['b'][0]==-4]
out=dict(elapsedSeconds=time.monotonic()-started,candidateTrianglePairs=candidate_pairs,glbNodes=j.get('nodes'),pixelHits=pixel_hits,instances=[{k:v for k,v in a.items() if k not in ('tris','groups','normals','rotation')} for a in instances],overlaps=overlaps)
(BASE/'f2_window_joints.json').write_text(json.dumps(out,indent=2))
print(json.dumps(dict(elapsedSeconds=out['elapsedSeconds'],candidateTrianglePairs=candidate_pairs,instances=len(instances),overlaps=len(overlaps),sameFacingNearCorner=len(near),internalOverlaps=sum(o['internal'] for o in overlaps),pixelHits=[dict(pixel=p['pixel'],nearest=[{k:v for k,v in h.items() if k not in ('vertices','faceNormal','shadingNormal')} for h in p['hits'][:1]]) for p in pixel_hits]),indent=2))
