from pathlib import Path
import bpy,bmesh,json,struct
S=Path(__file__).parent
bpy.ops.wm.open_mainfile(filepath=str(S/'backup_20261203/Hero90s_Tailored.blend'))
hero=bpy.data.objects['Hero90s_Mesh'];rig=hero.parent
shell={v for p in hero.data.polygons if hero.data.materials[p.material_index].name=='Mat_Hero_Blazer' for v in p.vertices}
adj={i:set() for i in shell}
for e in hero.data.edges:
 a,b=e.vertices
 if a in adj and b in adj:adj[a].add(b);adj[b].add(a)
remaining=set(shell);components=[]
while remaining:
 first=remaining.pop();component={first};stack=[first]
 while stack:
  for j in adj[stack.pop()]:
   if j in remaining:remaining.remove(j);component.add(j);stack.append(j)
 components.append(component)
ids=max(components,key=len)
clone=bpy.data.objects.new('HeatBindingCoat',hero.data.copy());bpy.context.collection.objects.link(clone)
bm=bmesh.new();bm.from_mesh(clone.data);layer=bm.verts.layers.int.new('original_vertex');bm.verts.ensure_lookup_table()
for v in bm.verts:v[layer]=v.index
bmesh.ops.delete(bm,geom=[v for v in bm.verts if v.index not in ids],context='VERTS');bm.to_mesh(clone.data);bm.free()
bpy.ops.object.select_all(action='DESELECT');clone.select_set(True);rig.select_set(True);bpy.context.view_layer.objects.active=rig
bpy.ops.object.parent_set(type='ARMATURE_AUTO')
assert len(clone.vertex_groups)>5
original=clone.data.attributes['original_vertex'];groups={g.index:g.name for g in clone.vertex_groups};updated=0
for v in clone.data.vertices:
 i=original.data[v.index].value;p=hero.data.vertices[i].co
 if p.z<1.17:continue
 t=min(1,max(0,(p.z-1.17)/.10));t=t*t*(3-2*t)
 before={hero.vertex_groups[g.group].name:g.weight for g in hero.data.vertices[i].groups}
 after={groups[g.group]:g.weight for g in v.groups if g.weight>.00001}
 assert sum(after.values())>.5,(i,'heat failed')
 combined={k:before.get(k,0)*(1-t)+after.get(k,0)*t for k in set(before)|set(after)}
 vals=sorted(combined.items(),key=lambda x:-x[1])[:4];total=sum(w for _,w in vals)
 for vg in hero.vertex_groups:vg.remove([i])
 for name,w in vals:
  if w>1e-5:hero.vertex_groups[name].add([i],w/total,'REPLACE')
 updated+=1
bpy.data.objects.remove(clone,do_unlink=True)
print('HEAT_UPDATED',updated)
bpy.ops.wm.save_as_mainfile(filepath=str(S/'Hero90s_Heat.blend'))
bpy.ops.object.select_all(action='DESELECT');hero.select_set(True);rig.select_set(True)
for n in ['Socket_Eyewear','Socket_Hat','Socket_Weapon_R']:bpy.data.objects[n].select_set(True)
bpy.context.view_layer.objects.active=rig
dest=S/'Hero90s_Heat.glb';bpy.ops.export_scene.gltf(filepath=str(dest),export_format='GLB',use_selection=True,export_yup=True,export_skins=True,export_all_influences=False)
def read(p):
 b=p.read_bytes();ln=struct.unpack_from('<I',b,12)[0];return json.loads(b[20:20+ln]),b[20+ln:]
old,_=read(S/'backup_20261203/Hero90s_Unity.glb');d,tail=read(dest);factors={m['name']:m['pbrMetallicRoughness'].get('baseColorFactor',[1,1,1,1]) for m in old['materials']}
for m in d['materials']:m['pbrMetallicRoughness']['baseColorFactor']=factors[m['name']]
j=json.dumps(d,separators=(',',':')).encode();j+=b' '*((-len(j))%4);dest.write_bytes(struct.pack('<III',0x46546c67,2,20+len(j)+len(tail))+struct.pack('<II',len(j),0x4e4f534a)+j+tail)
