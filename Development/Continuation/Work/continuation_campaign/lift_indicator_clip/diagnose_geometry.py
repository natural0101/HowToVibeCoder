"""CPU-only ray/triangle evidence against actual GLBs; no Blender/Unity or asset writes."""
from pathlib import Path
import json,struct,math,hashlib
BASE=Path(__file__).parent
ROOT=Path('C:/Users/se-20/.gemini/antigravity/scratch/HowToVibeCoder_Unity')
def sha(p):return hashlib.sha256(p.read_bytes()).hexdigest()
def sub(a,b):return tuple(x-y for x,y in zip(a,b))
def dot(a,b):return sum(x*y for x,y in zip(a,b))
def cross(a,b):return (a[1]*b[2]-a[2]*b[1],a[2]*b[0]-a[0]*b[2],a[0]*b[1]-a[1]*b[0])
triangles=[];models=[]
for name,pos,scale,yaw in [('elevator_cabin_interior',(0,0,0),(1,1.24,1),0),('elevator_cabin_upper_shell',(0,0,0),(1,1,1),0),('elevator_lobby_facade',(0,0,-4.5),(1,1,1),180)]:
    path=ROOT/'Assets/Models/Environment'/(name+'.glb');raw=path.read_bytes();length=struct.unpack_from('<I',raw,12)[0];g=json.loads(raw[20:20+length]);binary=raw[28+length:]
    def read(index):
        a=g['accessors'][index];v=g['bufferViews'][a['bufferView']];code={5126:'f',5125:'I',5123:'H',5121:'B'}[a['componentType']];n={'VEC3':3,'SCALAR':1}[a['type']];fmt='<'+code*n;stride=v.get('byteStride',struct.calcsize(fmt));start=v.get('byteOffset',0)+a.get('byteOffset',0)
        return [struct.unpack_from(fmt,binary,start+i*stride) for i in range(a['count'])]
    for node in g['nodes']:
        if 'mesh' not in node:continue
        assert not any(k in node for k in ['translation','rotation','scale','matrix']),node.get('name')
        mesh=g['meshes'][node['mesh']];meshname=node.get('name','mesh')
        if name=='elevator_lobby_facade' and meshname.endswith('_marquee'):continue
        for prim in mesh['primitives']:
            verts=read(prim['attributes']['POSITION']);inds=[i[0] for i in read(prim['indices'])]
            def transform(v):return (pos[0]+v[0]*scale[0]*(-1 if yaw else 1),pos[1]+v[1]*scale[1],pos[2]+v[2]*scale[2]*(-1 if yaw else 1))
            verts=[transform(v) for v in verts]
            for i in range(0,len(inds),3):
                a,b,c=(verts[inds[i+j]] for j in range(3));triangles.append((meshname,a,sub(b,a),sub(c,a)))
    models.append({'name':name,'sha256':sha(path)})
origin=(0,1.65,-2.05)
def hits(target):
    direction=sub(target,origin);results=[]
    for name,a,e1,e2 in triangles:
        h=cross(direction,e2);det=dot(e1,h)
        if abs(det)<1e-10:continue
        inv=1/det;s=sub(origin,a);u=dot(s,h)*inv
        if not 0<=u<=1:continue
        q=cross(s,e1);v=dot(direction,q)*inv
        if v<0 or u+v>1:continue
        t=dot(e2,q)*inv
        if 0<t<1:results.append({'mesh':name,'t':t,'point':[origin[j]+direction[j]*t for j in range(3)],'det':det})
    return sorted(results,key=lambda h:h['t'])[:3]
samples=[]
for y in [2.55,2.60,2.65,2.70,2.75,2.80,2.82,2.84,2.86,2.90,2.95,3.0,3.05]:
    target=(0,y,-4.39);samples.append({'label_y':y,'screen_y_at1080':540-(y-1.65)/(2.34*math.tan(math.radians(65/2)))*540,'occluders':hits(target)})
candidate=[]
for x in [-.7,0,.7]:
    for y in [2.68,2.78,2.88]:candidate.append({'point':[x,y,-4.32],'occluders':hits((x,y,-4.32))})
receipt={'status':'CPU_GEOMETRY_DIAGNOSIS','models':models,'triangle_count':len(triangles),'camera_local':origin,'source_label_local':[0,2.82,-4.39],'current_samples':samples,'proposed_front_surface_samples':candidate,'assumptions':['GLB mesh local transforms as stored; runtime yaw/scale applied as owning source','Two-sided geometric rays; rendering sidedness and actual TMP glyph bounds require root readback'],'owning_source_sha256':sha(ROOT/'Assets/Scripts/Runtime/Core/CampaignLiftTransition.cs'),'Assets_changed':False}
(BASE/'geometry_receipt.json').write_text(json.dumps(receipt,indent=2),encoding='utf-8')
print(json.dumps({'triangles':len(triangles),'current_occlusion':[{'y':s['label_y'],'first':s['occluders'][0] if s['occluders'] else None} for s in samples],'proposed_blocked_samples':sum(bool(s['occluders']) for s in candidate)},indent=2))
