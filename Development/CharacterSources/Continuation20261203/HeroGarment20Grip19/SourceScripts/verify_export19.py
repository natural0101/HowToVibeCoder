from pathlib import Path
import sys,json,struct,hashlib,numpy as np
O=Path(sys.argv[1])
sha=lambda p:hashlib.sha256(p.read_bytes()).hexdigest()
profile=json.loads((O/"hero_shotgun_grip_v16.json").read_text())
receipt=json.loads((O/"export_receipt.json").read_text())
def read(p):
    raw=p.read_bytes();ln=struct.unpack_from('<I',raw,12)[0];return json.loads(raw[20:20+ln]),raw[28+ln:]
neutral,_=read(O/'Hero90s_Unity.glb');anim,buf=read(O/'Hero_Shotgun19_Animated.glb')
def rot(q):
    x,y,z,w=q;n=x*x+y*y+z*z+w*w;s=2/n
    return np.array([[1-s*(y*y+z*z),s*(x*y-z*w),s*(x*z+y*w)],[s*(x*y+z*w),1-s*(x*x+z*z),s*(y*z-x*w)],[s*(x*z-y*w),s*(y*z+x*w),1-s*(x*x+y*y)]])
qv=lambda q:[q[k] for k in ['x','y','z','w']]
vv=lambda v:[v[k] for k in ['x','y','z']]
entries={b['name']:b for b in profile['bones']};X=np.diag([-1,1,1,1])
def transform(n):
    m=np.eye(4);m[:3,:3]=rot(n.get('rotation',[0,0,0,1]))@np.diag(n.get('scale',[1,1,1]));m[:3,3]=n.get('translation',[0,0,0]);return X@m@X
anodes=[dict(n) for n in anim['nodes']]
for ch in anim['animations'][0]['channels']:
    kind=ch['target']['path'];count={'rotation':4,'translation':3,'scale':3}.get(kind)
    if count is None:continue
    sm=anim['animations'][0]['samplers'][ch['sampler']];a=anim['accessors'][sm['output']];v=anim['bufferViews'][a['bufferView']]
    anodes[ch['target']['node']][kind]=struct.unpack_from('<'+'f'*count,buf,v.get('byteOffset',0)+a.get('byteOffset',0))
expected={n['name']:n for n in anodes};parents={c:i for i,n in enumerate(neutral['nodes']) for c in n.get('children',[])};aparents={c:i for i,n in enumerate(anodes) for c in n.get('children',[])};world={};aworld={}
def getworld(i):
    if i not in world:
        n=neutral['nodes'][i];m=transform(n)
        if n['name'] in entries:
            b=entries[n['name']]
            assert np.max(np.abs(m[:3,3]-vv(b['restPosition'])))<1e-7
            qx,qy,qz,qw=n.get('rotation',[0,0,0,1]);restrot=rot([qx,-qy,-qz,qw])
            assert np.max(np.abs(restrot-rot(qv(b['restRotation']))))<1e-7
            if b['driven']:m[:3,:3]=restrot@rot(qv(b['rotationDelta']))@np.diag(n.get('scale',[1,1,1]))
        world[i]=(getworld(parents[i]) if i in parents else np.eye(4))@m
    return world[i]
def agetworld(i):
    if i not in aworld:aworld[i]=(agetworld(aparents[i]) if i in aparents else np.eye(4))@transform(anodes[i])
    return aworld[i]
amap={n['name']:i for i,n in enumerate(anodes)};rows=[]
for i in neutral['skins'][0]['joints']:
    name=neutral['nodes'][i]['name'];err=float(np.max(np.abs(getworld(i)-agetworld(amap[name]))));assert err<5e-6,(name,err);rows.append({'bone':name,'maxWorldMatrixError':err})
si=next(i for i,n in enumerate(neutral['nodes']) if n.get('name')=='Socket_Weapon_R');mount=np.eye(4);mount[:3,:3]=rot(qv(profile['mountRotation']));mount[:3,3]=vv(profile['mountPosition']);U=np.array([[-1,0,0,0],[0,0,1,0],[0,-1,0,0],[0,0,0,1]]); expectedmount={'unityWeaponWorldMatrix':U@np.array(receipt['weaponWorldBlender'])@np.linalg.inv(U)}
mount_error=float(np.max(np.abs(getworld(si)@mount-np.array(expectedmount['unityWeaponWorldMatrix']))));assert mount_error<5e-6,mount_error
assert len(neutral['skins'])==1 and len(neutral['skins'][0]['joints'])==49 and not neutral.get('animations')
assert len(profile['modules'])==33 and sum(len(m['primitives']) for m in neutral['meshes'])==39
assert sha(O/'Hero90s_Unity.glb')==profile['modelSha256']==receipt['neutralSha256']

report={"pass":True,"boneWorldMaxError":max(r["maxWorldMatrixError"] for r in rows),"mountWorldMaxError":mount_error,"bones":49,"modules":33,"primitives":39}
(O/"profile_mount_audit.json").write_text(json.dumps(report,indent=2));print(json.dumps(report))
