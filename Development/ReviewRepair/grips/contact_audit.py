import bpy,json,math,sys
from pathlib import Path
from mathutils import Vector as V,Matrix
from mathutils.bvhtree import BVHTree
S=Path(__file__).parent
P=Path(r'C:/Users/se-20/.gemini/antigravity/scratch/HowToVibeCoder_Unity')
R=Matrix.Rotation(math.radians(166),3,'Y');pos=V((.188,-.161,.609))-R@V((0,-.068,.061));A=Matrix.Rotation(math.radians(-166),3,'Y');T=V((-pos.x,pos.y,pos.z))
def b2g(p):return V((p.x,p.z,-p.y))
reports={}
for tag,src in [('before',P/'Assets/Models/Weapons/fps_hands_shotgun.glb'),('candidate',S/'models/fps_hands_shotgun.glb')]:
 bpy.ops.wm.read_factory_settings(use_empty=True)
 bpy.ops.import_scene.gltf(filepath=str(P/'Assets/Models/Weapons/weapon_shotgun_90s.glb'))
 vs=[];fs=[]
 for o in bpy.context.scene.objects:
  if o.type!='MESH':continue
  off=len(vs);vs.extend(b2g(o.matrix_world@v.co) for v in o.data.vertices)
  fs.extend(tuple(off+i for i in f.vertices) for f in o.data.polygons)
 tree=BVHTree.FromPolygons(vs,fs)
 bpy.ops.import_scene.gltf(filepath=str(src))
 rows=[]
 for o in bpy.context.selected_objects:
  if o.type!='MESH':continue
  ids=set()
  for f in o.data.polygons:
   name=o.data.materials[f.material_index].name.lower()
   if 'skin' in name or name.startswith('nail'):ids.update(f.vertices)
  bad=[];near=[]
  for i in ids:
   point=A.inverted()@(b2g(o.matrix_world@o.data.vertices[i].co)-T)
   q,n,face,dist=tree.find_nearest(point)
   if dist<.003:near.append(float(dist))
   if dist<.02 and (point-q).dot(n)<-.0004:
    bad.append((float(dist),list(point)))
  bad.sort(reverse=True)
  rows.append({'mesh':o.name,'skinVertices':len(ids),'within3mm':len(near),'inside4tenthsTo20mm':len(bad),'worst':bad[:12]})
 reports[tag]=rows
(S/'contact-audit.json').write_text(json.dumps(reports,indent=2));print(json.dumps(reports,indent=2))
