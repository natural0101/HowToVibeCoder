from pathlib import Path
import os
os.environ['OPENBLAS_NUM_THREADS']='2'
os.environ['OMP_NUM_THREADS']='2'
import ast,json,re,struct,math
import numpy as np
BASE=Path(__file__).parent
ROOT=Path('C:/Users/se-20/.gemini/antigravity/scratch/HowToVibeCoder_Unity')
tree=ast.parse((BASE/'audit_frame_overlap.py').read_text(encoding='utf-8'))
exec(compile(ast.Module(body=[n for n in tree.body if isinstance(n,ast.FunctionDef)],type_ignores=[]),'<glb>','exec'))
scene=(ROOT/'Assets/Scenes/Floor2_HR.unity').read_text(encoding='utf-8-sig')
instances=[]
for name in ['f2_window_bay','f2_ceiling_tile']:
    asset=ROOT/('Assets/Models/Floor2_CAD/'+name+'.glb')
    guid=re.search(r'guid: (\w+)',Path(str(asset)+'.meta').read_text()).group(1)
    j,acc=glb(asset)
    assert j['nodes']==[{'mesh':0,'name':name}],j['nodes']
    parts=[]
    for prim in j['meshes'][0]['primitives']:
        parts.append((j['materials'][prim['material']]['name'],acc(prim['attributes']['POSITION'])[acc(prim['indices']).reshape(-1,3)].astype(float)))
    for block in re.split(r'(?m)^--- ',scene):
        if not block.startswith('!u!1001 ') or 'guid: '+guid not in block:continue
        v=dict(re.findall(r'propertyPath: ([^\r\n]+)\s+value: ([^\r\n]*)',block))
        pos=np.array([float(v.get('m_LocalPosition.'+a,0)) for a in 'xyz'])
        scale=np.array([float(v.get('m_LocalScale.'+a,1)) for a in 'xyz'])
        x,y,z,w=[float(v.get('m_LocalRotation.'+a,1 if a=='w' else 0)) for a in 'xyzw']
        r=np.array([[1-2*(y*y+z*z),2*(x*y-z*w),2*(x*z+y*w)],[2*(x*y+z*w),1-2*(x*x+z*z),2*(y*z-x*w)],[2*(x*z-y*w),2*(y*z+x*w),1-2*(x*x+y*y)]])
        for material,tris in parts:instances.append((name,pos,material,(tris*scale)@r.T+pos))
origin=np.array([0,1.66,19.]);forward=np.array([-7,-.06,-13.]);forward/=np.linalg.norm(forward)
right=np.cross([0,1,0],forward);right/=np.linalg.norm(right);up=np.cross(forward,right)
rows=[]
for px,py in [(1815,80),(1824,96),(1830,100),(1805,73),(1820,60),(1810,100)]:
    focal=540/math.tan(math.radians(40));direction=forward+right*((px-960)/focal)+up*((540-py)/focal);direction/=np.linalg.norm(direction)
    hits=[]
    for name,pos,material,tr in instances:
        e1=tr[:,1]-tr[:,0];e2=tr[:,2]-tr[:,0];h=np.cross(np.broadcast_to(direction,e2.shape),e2);det=np.einsum('ij,ij->i',e1,h)
        safe=np.abs(det)>1e-10;inv=1/np.where(safe,det,1);svec=origin-tr[:,0];u=inv*np.einsum('ij,ij->i',svec,h);q=np.cross(svec,e1);v=inv*np.einsum('ij,j->i',q,direction);distance=inv*np.einsum('ij,ij->i',e2,q)
        for ix in np.flatnonzero(safe&(u>=0)&(v>=0)&(u+v<=1)&(distance>0)):
            hits.append(dict(asset=name,instance=pos.tolist(),material=material,triangle=int(ix),distance=float(distance[ix]),point=(origin+direction*distance[ix]).tolist(),frontFacing=bool(det[ix]>0),vertices=tr[ix].tolist()))
    rows.append(dict(pixel=[px,py],hits=sorted(hits,key=lambda h:h['distance'])[:6]))
out=dict(status='CPU_SAVED_SCENE_WINDOW_CEILING_RAYS',rows=rows)
(BASE/'window_ceiling_ray_receipt.json').write_text(json.dumps(out,indent=2))
print(json.dumps([dict(pixel=r['pixel'],hits=[{k:v for k,v in h.items() if k!='vertices'} for h in r['hits'][:3]]) for r in rows],indent=2))
