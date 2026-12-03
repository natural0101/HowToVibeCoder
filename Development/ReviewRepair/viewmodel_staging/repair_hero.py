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
# Cut topology below chest so hands/forearms are disconnected from pelvis/legs.
# Merge coincident UV-seam positions for traversal only; never merge actual meshes.
keys={};vi={};members={}
for v in o.data.vertices:
 if v.co.z>=1.025:continue
 key=tuple(round(c,6) for c in v.co);ki=keys.setdefault(key,len(keys));vi[v.index]=ki;members.setdefault(ki,[]).append(v.index)
adjcut=[set() for _ in keys]
for e in o.data.edges:
 a,b=e.vertices
 if a in vi and b in vi:adjcut[vi[a]].add(vi[b]);adjcut[vi[b]].add(vi[a])
seen=set();handverts=set()
for key in members:
 if key in seen:continue
 todo=[key];seen.add(key);component=[]
 while todo:
  k=todo.pop();component+=members[k]
  for n in adjcut[k]:
   if n not in seen:seen.add(n);todo.append(n)
 seeds=sum(any('Hand' in o.vertex_groups[g.group].name and g.weight>.5 for g in o.data.vertices[i].groups) for i in component)
 if seeds>0:handverts.update(component)
print('TOPOLOGICAL_HAND_VERTS',len(handverts))
changed=0
for v in o.data.vertices:
 mats=vm.get(v.index,set());x,y,z=v.co
 old={o.vertex_groups[g.group].name:g.weight for g in v.groups};weights=old.copy()
 if v.index in handverts and z<.925:
  side='Left' if x>0 else 'Right';hand=1-smooth(.875,.925,z)
  weights={side+'Hand':hand,side+'LowerArm':1-hand}
 if v.index not in handverts and mats.intersection({'Mat_Hero_Blazer','Mat_Hero_Lapel'}) and z<.99:
  for side in ['Left','Right']:
   k=side+'UpperLeg'
   if k in weights:weights['Hips']=weights.get('Hips',0)+weights.pop(k)
 if weights==old:continue
 weights={k:w for k,w in weights.items() if w>.0001};total=sum(weights.values())
 for g in list(v.groups):o.vertex_groups[g.group].remove([v.index])
 for k,w in weights.items():o.vertex_groups[k].add([v.index],w/total,'REPLACE')
 changed+=1
skinindex=next(i for i,m in enumerate(o.data.materials) if m.name=='Mat_Hero_Skin')
for poly in o.data.polygons:
 if all(i in handverts for i in poly.vertices) and o.data.materials[poly.material_index].name=='Mat_Hero_Trousers':poly.material_index=skinindex
# Smooth only the shoulder transition over geometric adjacency, including UV seams.
import bmesh
# Preserve original mesh; adjacency smoothing is limited to shoulders.
adj=[set() for v in o.data.vertices]
for e in o.data.edges:
 a,b=e.vertices;adj[a].add(b);adj[b].add(a)
seams={}
for v in o.data.vertices:seams.setdefault(tuple(round(c,6) for c in v.co),[]).append(v.index)
for ids in seams.values():
 if len(ids)>1:
  near=set(ids)
  for i in ids:near.update(adj[i])
  for i in ids:adj[i].update(near-{i})
ww=[{g.group:g.weight for g in v.groups} for v in o.data.vertices]
for repeat in range(24):
 nextw=[w.copy() for w in ww]
 for v in o.data.vertices:
  x,y,z=v.co
  if not (1.015<z<1.46 and abs(x)>.12) or not adj[v.index]:continue
  near=adj[v.index];average={}
  for i in near:
   for k,w in ww[i].items():average[k]=average.get(k,0)+w/len(near)
  nextw[v.index]={k:ww[v.index].get(k,0)*.35+average.get(k,0)*.65 for k in set(ww[v.index])|set(average)}
 ww=nextw
for v in o.data.vertices:
 x,y,z=v.co
 if not (1.015<z<1.46 and abs(x)>.12):continue
 ws=sorted(ww[v.index].items(),key=lambda kv:-kv[1])[:4];total=sum(w for k,w in ws)
 for g in list(v.groups):o.vertex_groups[g.group].remove([v.index])
 for k,w in ws:o.vertex_groups[k].add([v.index],w/total,'REPLACE')
for m in bpy.data.materials:m.use_backface_culling=True
for im in bpy.data.images:
 if im.size[0]>1024 or im.size[1]>1024:
  scale=min(1024/im.size[0],1024/im.size[1]);im.scale(round(im.size[0]*scale),round(im.size[1]*scale));im.pack()
bpy.ops.object.select_all(action='SELECT');target=S/'models/Hero90s_Unity.glb';bpy.ops.export_scene.gltf(filepath=str(target),export_format='GLB',use_selection=True,export_animations=True)
b=target.read_bytes();j=json.loads(b[20:20+struct.unpack_from('<I',b,12)[0]])
r=dict(name=target.stem,source=str(source.relative_to(P)),sourceSHA=hashlib.sha256(source.read_bytes()).hexdigest(),sha256=hashlib.sha256(b).hexdigest(),bytes=len(b),weightsChanged=changed,triangles=sum(j['accessors'][x['indices']]['count']//3 for m in j['meshes'] for x in m['primitives']),singleSided=not any(m.get('doubleSided',False) for m in j['materials']))
target.with_suffix('.json').write_text(json.dumps(r,indent=2));print(r)
