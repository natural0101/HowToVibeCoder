from pathlib import Path
import ast,json,struct,itertools,re,argparse
import numpy as np
BASE=Path(__file__).parent
parser=argparse.ArgumentParser();parser.add_argument('--root',default=r'C:\Users\se-20\.gemini\antigravity\scratch\HowToVibeCoder_Unity');parser.add_argument('--out',default='portal_joint_before.json');args=parser.parse_args();ROOT=Path(args.root)
source=ast.parse((BASE/'audit_frame_overlap.py').read_text(encoding='utf-8'))
exec(compile(ast.Module(body=[n for n in source.body if isinstance(n,ast.FunctionDef)],type_ignores=[]),'<shared glb audit>','exec'))
results=[]
for rel in ['Assets/Models/Floor4_CAD/f4_room_header.glb','Assets/Models/Floor2_CAD/f2_door_portal.glb']:
    j,acc=glb(ROOT/rel);groups={}
    for prim in j['meshes'][0]['primitives']:
        pos=acc(prim['attributes']['POSITION']);inds=acc(prim['indices']).reshape(-1,3)
        for ids in inds:
            t=pos[ids].astype(float);n=np.cross(t[1]-t[0],t[2]-t[0]);length=np.linalg.norm(n)
            if length<1e-12:continue
            n/=length;axis=int(np.argmax(abs(n)))
            if abs(n[axis])<.99999 or np.ptp(t[:,axis])>1e-6:continue
            key=(axis,round(float(t[0,axis]),6),1 if n[axis]>0 else -1)
            groups.setdefault(key,[]).append((t[:,[i for i in range(3)if i!=axis]],j['materials'][prim['material']]['name']))
    bad=[]
    for key,tri in groups.items():
        for a,b in itertools.combinations(range(len(tri)),2):
            p,pm=tri[a];q,qm=tri[b]
            if np.any(np.minimum(p.max(0),q.max(0))-np.maximum(p.min(0),q.min(0))<=0):continue
            area=clipped(p,q)
            if area>1e-7:bad.append(dict(plane=key,triangleA=a,triangleB=b,materialA=pm,materialB=qm,areaM2=area))
    results.append(dict(asset=rel,positiveAreaOverlapPairs=len(bad),overlaps=bad))
(BASE/args.out).write_text(json.dumps(results,indent=2),encoding='utf-8')
print(json.dumps([dict(asset=r['asset'],overlaps=r['positiveAreaOverlapPairs'])for r in results]))
