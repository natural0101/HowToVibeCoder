import bpy,bmesh,json
from pathlib import Path
S=Path(__file__).parent
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.gltf(filepath=r'C:\Users\se-20\.gemini\antigravity\scratch\HowToVibeCoder_Unity\Assets\Models\Hero\Hero90s_Unity.glb')
o=next(o for o in bpy.context.scene.objects if o.type=='MESH')
bm=bmesh.new();bm.from_mesh(o.data);bmesh.ops.remove_doubles(bm,verts=bm.verts,dist=1e-6);bm.verts.ensure_lookup_table()
seen=set();rows=[]
for v in bm.verts:
 if v in seen:continue
 todo=[v];vs=[];seen.add(v)
 while todo:
  w=todo.pop();vs.append(w)
  for e in w.link_edges:
   z=e.other_vert(w)
   if z not in seen:seen.add(z);todo.append(z)
 mats={o.data.materials[f.material_index].name for w in vs for f in w.link_faces}
 weights={}
 if len(vs)>100:
  deform=bm.verts.layers.deform.active
  for w in vs:
   for k,x in w[deform].items():weights[o.vertex_groups[k].name]=weights.get(o.vertex_groups[k].name,0)+x
 rows.append(dict(n=len(vs),bounds=[[min(w.co[k] for w in vs) for k in range(3)],[max(w.co[k] for w in vs) for k in range(3)]],materials=list(mats),weights={k:round(v/len(vs),3) for k,v in weights.items()}))
(S/'hero_components.json').write_text(json.dumps(sorted(rows,key=lambda x:-x['n']),indent=2))
print('COMPONENTS',len(rows))
