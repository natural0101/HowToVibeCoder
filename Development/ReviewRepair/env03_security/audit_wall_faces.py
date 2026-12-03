from pathlib import Path
import ast,json,struct,itertools
import numpy as np
ROOT=Path(__file__).parent
source=ast.parse((ROOT/'audit_frame_overlap.py').read_text(encoding='utf-8'))
exec(compile(ast.Module(body=[n for n in source.body if isinstance(n,ast.FunctionDef)],type_ignores=[]),'<shared glb audit functions>','exec'))
path=ROOT/'Assets/Models/Floor4_CAD/f4_wall.glb';j,acc=glb(path);groups={}
for prim in j['meshes'][0]['primitives']:
    pos=acc(prim['attributes']['POSITION']);inds=acc(prim['indices']).reshape(-1,3)
    for ids in inds:
        t=pos[ids].astype(float);n=np.cross(t[1]-t[0],t[2]-t[0]);length=np.linalg.norm(n)
        if length<1e-12:continue
        n/=length;axis=int(np.argmax(abs(n)))
        if abs(n[axis])<.99999 or np.ptp(t[:,axis])>1e-6:continue
        key=(axis,round(float(t[0,axis]),6),1 if n[axis]>0 else -1)
        projection=t[:,[i for i in range(3)if i!=axis]]
        groups.setdefault(key,[]).append(projection)
bad=[]
for key,tri in groups.items():
    for a,b in itertools.combinations(range(len(tri)),2):
        p,q=tri[a],tri[b]
        if np.any(np.minimum(p.max(0),q.max(0))-np.maximum(p.min(0),q.min(0))<=0):continue
        area=clipped(p,q)
        if area>1e-7:bad.append(dict(plane=key,triangleA=a,triangleB=b,areaM2=area))
report=dict(status='PASS'if not bad else'FAIL',scope='same-facing axis-aligned coplanar faces; opposite-facing internal contact surfaces excluded',
    planarGroups=len(groups),positiveAreaOverlapPairs=len(bad),overlaps=bad)
(ROOT/'wall_face_audit.json').write_text(json.dumps(report,indent=2),encoding='utf-8');print(json.dumps(report))
assert not bad
