from pathlib import Path
import json,struct,hashlib,itertools,argparse
import numpy as np
p=argparse.ArgumentParser();p.add_argument('--root',default=r'C:\Users\se-20\.gemini\antigravity\scratch\HowToVibeCoder_Unity');p.add_argument('--out',default='frame_overlap_audit.json');args=p.parse_args()
ROOT=Path(args.root)
OUT=Path(__file__).parent
def glb(path):
    b=path.read_bytes();n=struct.unpack_from('<I',b,12)[0];j=json.loads(b[20:20+n]);data=b[28+n:]
    def acc(i):
        a=j['accessors'][i];v=j['bufferViews'][a['bufferView']];dtype={5126:'<f4',5125:'<u4',5123:'<u2'}[a['componentType']]
        size={'SCALAR':1,'VEC3':3,'VEC2':2,'VEC4':4}[a['type']]
        offset=v.get('byteOffset',0)+a.get('byteOffset',0);stride=v.get('byteStride',np.dtype(dtype).itemsize*size)
        return np.ndarray((a['count'],size),dtype=dtype,buffer=data,offset=offset,strides=(stride,np.dtype(dtype).itemsize)).copy()
    return j,acc
def cross(a,b):return float(a[0]*b[1]-a[1]*b[0])
def clipped(subject,clip):
    area=sum(cross(clip[(i+1)%3],clip[i]) for i in range(3));sign=-1 if area>0 else 1
    poly=list(subject)
    for i in range(3):
        a,b=clip[i],clip[(i+1)%3];edge=b-a;old=poly;poly=[]
        if not old:break
        for p,q in zip(old,old[1:]+old[:1]):
            fp=sign*cross(edge,p-a);fq=sign*cross(edge,q-a);insideP=fp>=-1e-10;insideQ=fq>=-1e-10
            if insideP:poly.append(p)
            if insideP!=insideQ:poly.append(p+(q-p)*(fp/(fp-fq)))
    if len(poly)<3:return 0
    return abs(sum(cross(poly[i],poly[(i+1)%len(poly)]) for i in range(len(poly))))*.5
results=[]
for rel,material in [('Assets/Models/Floor2_CAD/f2_window_bay.glb','Black anodized frame'),('Assets/Models/Floor3_CAD/f3_server_cage.glb','Gunmetal anodized')]:
    path=ROOT/rel;j,acc=glb(path);tri=[]
    for prim in j['meshes'][0]['primitives']:
        if j['materials'][prim['material']]['name']!=material:continue
        pos=acc(prim['attributes']['POSITION']);inds=acc(prim['indices']).reshape(-1,3)
        for ids in inds:
            t=pos[ids].astype(float)
            if np.ptp(t[:,2])<1e-7 and abs(abs(t[0,2])-.065)<1e-6:
                tri.append(t)
    overlaps=[]
    for a,b in itertools.combinations(range(len(tri)),2):
        p,q=tri[a],tri[b]
        if abs(p[0,2]-q[0,2])>1e-7:continue
        area=clipped(p[:,:2],q[:,:2])
        if area>1e-7:
            overlaps.append(dict(triangleA=a,triangleB=b,areaM2=area,planeZ=float(p[0,2]),boundsMin=np.minimum(p.min(0),q.min(0)).tolist(),boundsMax=np.maximum(p.max(0),q.max(0)).tolist()))
    results.append(dict(asset=rel,sha256=hashlib.sha256(path.read_bytes()).hexdigest(),coplanarFrameTriangles=len(tri),positiveAreaOverlapPairs=len(overlaps),overlaps=overlaps))
(OUT/args.out).write_text(json.dumps(results,indent=2),encoding='utf-8')
print(json.dumps([dict(asset=r['asset'],overlappingPairs=r['positiveAreaOverlapPairs'])for r in results]))
