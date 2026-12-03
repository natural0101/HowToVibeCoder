"""Read-only glTF hierarchy reconstruction; derive Unity socket mount exactly."""
from pathlib import Path
import json,struct,numpy as np
O=Path(__file__).parent
raw=(O.parents[1]/'ShotgunPose/Hero_SupportGrip16_Animated.glb').read_bytes();ln=struct.unpack_from('<I',raw,12)[0];doc=json.loads(raw[20:20+ln]);buf=raw[28+ln:]
def quat(q):
    x,y,z,w=q;n=x*x+y*y+z*z+w*w;s=2/n
    return np.array([[1-s*(y*y+z*z),s*(x*y-z*w),s*(x*z+y*w)],[s*(x*y+z*w),1-s*(x*x+z*z),s*(y*z-x*w)],[s*(x*z-y*w),s*(y*z+x*w),1-s*(x*x+y*y)]])
def matrix(n):
    if 'matrix' in n:return np.array(n['matrix']).reshape(4,4).T
    m=np.eye(4);m[:3,:3]=quat(n.get('rotation',[0,0,0,1]))@np.diag(n.get('scale',[1,1,1]));m[:3,3]=n.get('translation',[0,0,0]);return m
nodes=[dict(n) for n in doc['nodes']]
for ch in doc['animations'][0]['channels']:
    path=ch['target']['path'];count={'rotation':4,'translation':3,'scale':3}.get(path)
    if count is None:continue
    s=doc['animations'][0]['samplers'][ch['sampler']];a=doc['accessors'][s['output']];v=doc['bufferViews'][a['bufferView']]
    nodes[ch['target']['node']][path]=struct.unpack_from('<'+'f'*count,buf,v.get('byteOffset',0)+a.get('byteOffset',0))
parents={c:i for i,n in enumerate(nodes) for c in n.get('children',[])};world={}
def getworld(i):
    if i not in world:world[i]=(getworld(parents[i]) if i in parents else np.eye(4))@matrix(nodes[i])
    return world[i]
ix=next(i for i,n in enumerate(nodes) if n.get('name')=='Socket_Weapon_R');X=np.diag([-1,1,1,1]);socket=X@getworld(ix)@X
U=np.array([[-1,0,0,0],[0,0,1,0],[0,-1,0,0],[0,0,0,1]])
profile=json.loads((O.parents[1]/'ShotgunPose/Shotgun_SupportGrip16_Profile.json').read_text());weapon=U@np.array(profile['weaponWorldBlender'])@np.linalg.inv(U);mount=np.linalg.inv(socket)@weapon
# Matrix-to-quaternion with symmetric eigensolve; q order xyzw.
R=mount[:3,:3];K=np.array([[R[0,0]-R[1,1]-R[2,2],R[0,1]+R[1,0],R[0,2]+R[2,0],R[2,1]-R[1,2]],[R[0,1]+R[1,0],R[1,1]-R[0,0]-R[2,2],R[1,2]+R[2,1],R[0,2]-R[2,0]],[R[0,2]+R[2,0],R[1,2]+R[2,1],R[2,2]-R[0,0]-R[1,1],R[1,0]-R[0,1]],[R[2,1]-R[1,2],R[0,2]-R[2,0],R[1,0]-R[0,1],np.trace(R)]])/3
vals,vec=np.linalg.eigh(K);q=vec[:,np.argmax(vals)];q=q if q[3]>=0 else -q
recon=np.eye(4);recon[:3,:3]=quat(q);recon[:3,3]=mount[:3,3];error=float(np.max(np.abs(socket@recon-weapon)));assert error<1e-5,error
r={'status':'GLTF_DERIVED_READ_ONLY_PROPOSAL_UNITY_READBACK_REQUIRED','unityWeaponWorldMatrix':weapon.tolist(),'unitySocketWorldMatrix':socket.tolist(),'socketLocalMountPosition':mount[:3,3].tolist(),'socketLocalMountRotationXYZW':q.tolist(),'socketLocalMountScale':[1,1,1],'reconstructionMaxMatrixError':error,'coordinatePolicy':'BlenderZ-up to Unity=(-x,z,-y); glTFY-up to Unity reflectsX. Uses actual exported animated bone hierarchy atframe1.'}
(O/'runtime_mount_proposal.json').write_text(json.dumps(r,indent=2));print(json.dumps(r))
