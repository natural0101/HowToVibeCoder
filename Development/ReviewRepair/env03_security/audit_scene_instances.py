from pathlib import Path
import re,json,math,struct,itertools
import numpy as np
BASE=Path(__file__).parent
ROOT=Path(r'C:\Users\se-20\.gemini\antigravity\scratch\HowToVibeCoder_Unity')
text=(ROOT/'Assets/Scenes/Floor4_Security.unity').read_text(encoding='utf-8-sig')
guids={'f3_server_cage':'60d0113087430974084c3f8e4db3d216','f4_room_header':'099046c1937370f4d8fb635f387f27c0'}
items=[]
for block in re.split(r'(?m)^--- ',text):
    if not block.startswith('!u!1001 '):continue
    name=next((k for k,g in guids.items()if 'guid: '+g in block),None)
    if not name:continue
    values=dict(re.findall(r'propertyPath: ([^\r\n]+)\s+value: ([^\r\n]*)',block))
    pos=[float(values.get('m_LocalPosition.'+axis,0))for axis in'xyz']
    quat=[float(values.get('m_LocalRotation.'+axis,1 if axis=='w' else 0))for axis in'xyzw']
    scale=[float(values.get('m_LocalScale.'+axis,1))for axis in'xyz']
    items.append(dict(name=name,prefabInstance=block.splitlines()[0],guid=guids[name],position=pos,rotation=quat,scale=scale,
        meshOrMaterialOverrides=[k for k in values if 'm_Mesh'in k or 'm_Material'in k],sourcePrefab=re.search(r'm_SourcePrefab: (.*)',block).group(1)))
def rotation(q):
    x,y,z,w=q
    return np.array([[1-2*(y*y+z*z),2*(x*y-z*w),2*(x*z+y*w)],[2*(x*y+z*w),1-2*(x*x+z*z),2*(y*z-x*w)],[2*(x*z-y*w),2*(y*z+x*w),1-2*(x*x+y*y)]])
bounds=[]
for item in items:
    if item['name']!='f3_server_cage':continue
    # Actual imported GLB envelope. Asymmetric marker only increases conservative Z extent.
    low=np.array([-1.5,0,-.065]);high=np.array([1.5,3,.078]);r=rotation(item['rotation'])
    corners=np.array([r@(np.array(c)*item['scale'])+item['position']for c in itertools.product(*zip(low,high))])
    bounds.append((item,corners.min(0),corners.max(0)))
overlaps=[]
for (a,al,ah),(b,bl,bh)in itertools.combinations(bounds,2):
    extent=np.minimum(ah,bh)-np.maximum(al,bl)
    if min(extent)>1e-5:overlaps.append(dict(a=a['position'],b=b['position'],extent=extent.tolist()))
camera=np.array([-12,1.66,-4]);target=np.array([-18,1.5,-7]);forward=target-camera;forward/=np.linalg.norm(forward)
right=np.cross([0,1,0],forward);right/=np.linalg.norm(right);up=np.cross(forward,right)
def screen(v):
    d=np.array(v)-camera;f=1080/(2*math.tan(math.radians(76/2)));depth=np.dot(d,forward)
    return [960+f*np.dot(d,right)/depth,540-f*np.dot(d,up)/depth]
corners=[[-13.72,y,z]for y in[2.51,2.74]for z in[-4.06,-3.94]]
report=dict(scene='Floor4_Security',instances=items,cagePairPositiveAabbOverlaps=overlaps,
    caveat='Prefab references follow imported asset by GUID; actual live sharedMesh instance still requires root readback.',
    defectiveHeaderSideFaceWorldCorners=corners,projectedPixels=[screen(c)for c in corners],
    proof='The nearby screen-right post is the standalone room header, not a cage instance. Header outer side faces coincide at x=-13.72 over y2.51..2.74.')
(BASE/'scene_instance_audit.json').write_text(json.dumps(report,indent=2),encoding='utf-8')
print(json.dumps(dict(cages=sum(x['name']=='f3_server_cage'for x in items),headers=sum(x['name']=='f4_room_header'for x in items),positiveCageOverlaps=len(overlaps),projectedPixels=report['projectedPixels'])))
