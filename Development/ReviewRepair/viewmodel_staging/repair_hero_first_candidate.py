import bpy,json,hashlib,struct
from pathlib import Path
S=Path(__file__).parent
P=Path(r'C:\Users\se-20\.gemini\antigravity\scratch\HowToVibeCoder_Unity')
source=P/'Assets/Models/Hero/Hero90s_Unity.glb'
bpy.ops.wm.read_factory_settings(use_empty=True);bpy.ops.import_scene.gltf(filepath=str(source))
o=next(o for o in bpy.context.scene.objects if o.type=='MESH')
def smooth(a,b,x):
 t=max(0,min(1,(x-a)/(b-a)));return t*t*(3-2*t)
vm={}
for p in o.data.polygons:
 for v in p.vertices:vm.setdefault(v,set()).add(o.data.materials[p.material_index].name)
changed=0
for v in o.data.vertices:
 mats=vm.get(v.index,set());x,y,z=v.co;ax=abs(x)
 if not mats.intersection({'Mat_Hero_Blazer','Mat_Hero_Lapel','Mat_Hero_Tie','Mat_Hero_PocketSquare'}):continue
 old={o.vertex_groups[g.group].name:g.weight for g in v.groups}
 side='Left' if x>0 else 'Right'
 # Waist and coat tails must follow pelvis, never the moving thighs.
 chest=smooth(1.13,1.25,z);spine=(1-chest)*smooth(.96,1.08,z)
 weights={'Chest':chest,'Spine':spine,'Hips':1-chest-spine}
 # Continuous shoulder cap: torso contribution falls across shoulder width.
 # Avoid assigning clavicle twist to the full chest and collar.
 arm=smooth(.178,.255,ax) if 'Mat_Hero_Blazer' in mats else 0
 if z>1.405:arm*=1-smooth(1.405,1.46,z)
 if arm>0:
  lower=1-smooth(1.025,1.13,z);hand=(1-smooth(.855,.900,z))*.3
  for k in weights:weights[k]*=1-arm
  weights[side+'UpperArm']=arm*(1-lower)
  weights[side+'LowerArm']=arm*lower*(1-hand)
  weights[side+'Hand']=arm*lower*hand
  if z<.99 and ax<.215:weights=old
 weights={k:w for k,w in weights.items() if w>.0001}
 weights=dict(sorted(weights.items(),key=lambda kv:-kv[1])[:4]);total=sum(weights.values())
 for g in list(v.groups):o.vertex_groups[g.group].remove([v.index])
 for k,w in weights.items():o.vertex_groups[k].add([v.index],w/total,'REPLACE')
 changed+=1
for m in bpy.data.materials:m.use_backface_culling=True
for im in bpy.data.images:
 if im.size[0]>1024 or im.size[1]>1024:
  scale=min(1024/im.size[0],1024/im.size[1]);im.scale(round(im.size[0]*scale),round(im.size[1]*scale));im.pack()
bpy.ops.object.select_all(action='SELECT');target=S/'models/Hero90s_Unity.glb';bpy.ops.export_scene.gltf(filepath=str(target),export_format='GLB',use_selection=True,export_animations=True)
b=target.read_bytes();j=json.loads(b[20:20+struct.unpack_from('<I',b,12)[0]])
r=dict(name=target.stem,source=str(source.relative_to(P)),sourceSHA=hashlib.sha256(source.read_bytes()).hexdigest(),sha256=hashlib.sha256(b).hexdigest(),bytes=len(b),weightsChanged=changed,triangles=sum(j['accessors'][x['indices']]['count']//3 for m in j['meshes'] for x in m['primitives']),singleSided=not any(m.get('doubleSided',False) for m in j['materials']))
target.with_suffix('.json').write_text(json.dumps(r,indent=2));print(r)
