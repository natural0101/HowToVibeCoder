"""CPU audit of serialized F2 box colliders; not a substitute for live capsule physics."""
from pathlib import Path
import re,yaml,json,math,hashlib
import numpy as np
BASE=Path(__file__).parent
ROOT=Path(r'C:\Users\se-20\.gemini\antigravity\scratch\HowToVibeCoder_Unity')
scene=ROOT/'Assets/Scenes/Floor2_HR.unity';text=scene.read_text(encoding='utf-8-sig');docs={};types={};stripped=set()
for block in re.split(r'(?m)^--- ',text):
    m=re.match(r'!u!(\d+) &(-?\d+)( stripped)?\n',block)
    if not m:continue
    key=int(m[2]);types[key]=int(m[1]);docs[key]=next(iter(yaml.safe_load(block[m.end():]).values()))
    if m[3]:stripped.add(key)
def vec(d,default):return np.array([d.get(a,default[i])for i,a in enumerate('xyz')],float)
def rotation(q):
    x,y,z,w=[q.get(k,1 if k=='w'else 0)for k in'xyzw']
    return np.array([[1-2*(y*y+z*z),2*(x*y-z*w),2*(x*z+y*w)],[2*(x*y+z*w),1-2*(x*x+z*z),2*(y*z-x*w)],[2*(x*z-y*w),2*(y*z+x*w),1-2*(x*x+y*y)]])
go_to_transform={};transforms={}
for key,d in docs.items():
    if types[key]!=4:continue
    if key not in stripped:
        go_to_transform[d['m_GameObject']['fileID']]=key
        transforms[key]=(vec(d['m_LocalPosition'],[0,0,0]),rotation(d['m_LocalRotation']),vec(d['m_LocalScale'],[1,1,1]),d['m_Father']['fileID'])
    else:
        pid=d['m_PrefabInstance']['fileID'];mod=docs[pid]['m_Modification'];values={p['propertyPath']:p['value']for p in mod['m_Modifications']}
        def prop(name,axes,defaults):return {a:float(values.get(name+'.'+a,defaults[i]))for i,a in enumerate(axes)}
        transforms[key]=(vec(prop('m_LocalPosition','xyz',[0,0,0]),[0,0,0]),rotation(prop('m_LocalRotation','xyzw',[0,0,0,1])),vec(prop('m_LocalScale','xyz',[1,1,1]),[1,1,1]),mod['m_TransformParent']['fileID'])
        gos=[g for g,v in docs.items()if types[g]==1 and g in stripped and v.get('m_PrefabInstance',{}).get('fileID')==pid]
        if len(gos)==1:go_to_transform[gos[0]]=key
cache={}
def matrix(key):
    if not key:return np.eye(4)
    if key in cache:return cache[key]
    p,r,s,parent=transforms[key];m=np.eye(4);m[:3,:3]=r@np.diag(s);m[:3,3]=p
    cache[key]=matrix(parent)@m;return cache[key]
obstacles=[];missing=[]
for key,d in docs.items():
    if types[key]!=65 or d.get('m_IsTrigger',0) or not d.get('m_Enabled',1):continue
    go=d['m_GameObject']['fileID'];tid=go_to_transform.get(go)
    if tid is None:missing.append(key);continue
    m=matrix(tid);center=(m@np.append(vec(d['m_Center'],[0,0,0]),1))[:3];size=vec(d['m_Size'],[1,1,1])
    corners=np.array([(m@np.append(vec(d['m_Center'],[0,0,0])+np.array([x,y,z])*size*.5,1))[:3]for x in[-1,1]for y in[-1,1]for z in[-1,1]])
    if corners[:,1].max()<.10 or corners[:,1].min()>1.70:continue
    name=docs[go].get('m_Name','prefab')
    # Conservative XZ AABB handles yawed chair colliders without understating blockers.
    obstacles.append(dict(id=key,name=name,min=corners.min(0).tolist(),max=corners.max(0).tolist()))
report=dict(sceneSha256=hashlib.sha256(scene.read_bytes()).hexdigest(),method='Serialized nontrigger BoxCollider world AABB, conservative for rotated furniture; live CapsuleCast remains authoritative',obstacles=obstacles,unmappedColliderIds=missing)
(BASE/'scene_obstacles.json').write_text(json.dumps(report,indent=2),encoding='utf-8')
homes=[[-18,8],[13,8],[21,3],[-18,-16],[13,-6]]
for x,z in homes:
    hit=[o['id']for o in obstacles if o['min'][0]-.35<x<o['max'][0]+.35 and o['min'][2]-.35<z<o['max'][2]+.35]
    print('HOME',x,z,'conservative blockers',hit)
print('boxes',len(obstacles),'unmapped',missing)
