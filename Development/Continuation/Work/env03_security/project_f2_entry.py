"""CPU projection of saved F2 architecture; no Unity launch."""
from pathlib import Path
import re,json,math,itertools,ast,struct
import numpy as np
BASE=Path(__file__).parent
ROOT=Path(r'C:\Users\se-20\.gemini\antigravity\scratch\HowToVibeCoder_Unity')
source=ast.parse((BASE/'audit_frame_overlap.py').read_text(encoding='utf-8'))
exec(compile(ast.Module(body=[n for n in source.body if isinstance(n,ast.FunctionDef)],type_ignores=[]),'<shared glb>','exec'))
scene=(ROOT/'Assets/Scenes/Floor2_HR.unity').read_text(encoding='utf-8-sig')
camera=np.array([0,1.66,19]);target=np.array([-7,1.6,6]);forward=target-camera;forward/=np.linalg.norm(forward)
right=np.cross([0,1,0],forward);right/=np.linalg.norm(right);up=np.cross(forward,right)
def screen(v):
    d=np.array(v)-camera;depth=float(d@forward);f=1080/(2*math.tan(math.radians(40)))
    return [960+f*(d@right)/depth,540-f*(d@up)/depth,depth]
def rotation(q):
    x,y,z,w=q
    return np.array([[1-2*(y*y+z*z),2*(x*y-z*w),2*(x*z+y*w)],[2*(x*y+z*w),1-2*(x*x+z*z),2*(y*z-x*w)],[2*(x*z-y*w),2*(y*z+x*w),1-2*(x*x+y*y)]])
items=[]
for name in ['f2_door_portal','f2_window_bay']:
    asset=ROOT/('Assets/Models/Floor2_CAD/'+name+'.glb')
    guid=re.search(r'guid: (\w+)',Path(str(asset)+'.meta').read_text()).group(1)
    j,acc=glb(asset)
    for block in re.split(r'(?m)^--- ',scene):
        if not block.startswith('!u!1001 ')or 'guid: '+guid not in block:continue
        values=dict(re.findall(r'propertyPath: ([^\r\n]+)\s+value: ([^\r\n]*)',block))
        pos=np.array([float(values.get('m_LocalPosition.'+axis,0))for axis in'xyz'])
        quat=[float(values.get('m_LocalRotation.'+axis,1 if axis=='w'else 0))for axis in'xyzw']
        scale=np.array([float(values.get('m_LocalScale.'+axis,1))for axis in'xyz']);r=rotation(quat)
        # Candidate actual upper corners/rails projected from bounds; assets symmetric in X.
        low=np.min([acc(p['attributes']['POSITION']).min(0)for p in j['meshes'][0]['primitives']],0)
        high=np.max([acc(p['attributes']['POSITION']).max(0)for p in j['meshes'][0]['primitives']],0)
        local=[np.array([x,y,z])for x in[low[0],high[0]]for y in([3.165,3.235,4.4]if name=='f2_door_portal'else[4.34,4.4])for z in[low[2],high[2]]]
        world=[r@(v*scale)+pos for v in local];pixels=[screen(v)for v in world]
        if not any(p[2]>.1 and 0<p[0]<1920 and -100<p[1]<1080 for p in pixels):continue
        items.append(dict(name=name,prefabInstance=block.splitlines()[0],guid=guid,position=pos.tolist(),rotation=quat,scale=scale.tolist(),
            parent=re.search(r'm_TransformParent: (.*)',block).group(1),overrides=[k for k in values if 'm_Mesh'in k or 'm_Material'in k],
            corners=[dict(world=w.tolist(),pixel=p)for w,p in zip(world,pixels)]))
report=dict(camera=camera.tolist(),lookAt=target.tolist(),verticalFov=80,resolution=[1920,1080],instances=items)
parentBlock=next(b for b in re.split(r'(?m)^--- ',scene)if b.startswith('!u!4 &371711207'))
for line in ['m_LocalRotation: {x: 0, y: 0, z: 0, w: 1}','m_LocalPosition: {x: 0, y: 0, z: 0}','m_LocalScale: {x: 1, y: 1, z: 1}','m_Father: {fileID: 0}']:
    assert line in parentBlock,'Scene parent is not identity: '+line
report['architectureParentVerifiedIdentity']=True
report['defectObservedPixelRegion']=[1790,50,1825,135]
report['portalExclusion']='Nearest portal at (-9,0,18) projects entirely below y141 at its top; observed upper-right triangle is at y50..135. It is not the portal.'
report['junctionWorldX']=-5.875
report['junctionTopPixels']=[screen([-5.875,y,z])for y in[4.34,4.4]for z in[17.935,18.065]]
report['junctionUpperPostPixels']=[screen([-5.875,y,z])for y in[4.0,4.4]for z in[17.935,18.065]]
report['pixelCausalityBoundary']='This identifies the window-bay junction, not a fully proven shading cause. Original rail/post coplanar overlap occupies only the top 60mm. The longer sawtooth patch may be a cast-shadow artifact and needs the root same-pose current-asset/shadows-off A/B.'
(BASE/'f2_entry_projection.json').write_text(json.dumps(report,indent=2),encoding='utf-8')
for i in [i for i in items if i['position'] in [[-9.0,0.0,18.0],[-4.9375,0.0,18.0],[-6.8125,0.0,18.0]]]:
    p=np.array([x['pixel']for x in i['corners']]);print(i['name'],i['position'],'screen',p.min(0).round(1),p.max(0).round(1))
