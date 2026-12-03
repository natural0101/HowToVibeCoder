"""CPU targeted collar construction/normals diagnosis; no render or source edits."""
from pathlib import Path
import bpy,json,math,bmesh,collections
from mathutils import Vector
from mathutils.bvhtree import BVHTree
S=Path(__file__).parent;BASE=S.parent/'models/candidates';O=BASE/'viktoria_collar_v6_20261203';O.mkdir(exist_ok=True)
reports=[]
for label,path,frame in [('idle49',BASE/'viktoria_idle49_v1_20261203/Viktoria_LOD0_Idle.blend',19),('full_source_v5',BASE/'viktoria_tailored_modular_v5_20261203/Viktoria_Tailored_Modular_v5.blend',1)]:
 bpy.ops.wm.open_mainfile(filepath=str(path));bpy.context.scene.frame_set(frame);dg=bpy.context.evaluated_depsgraph_get();trees={};stats={}
 names=['Jacket_Collar','Jacket_Body','Jacket_Lapel_L','Jacket_Lapel_R','Shirt_Body','Shirt_CollarStand','Shirt_CollarLeaf_L','Shirt_CollarLeaf_R']
 for name in names:
  o=bpy.data.objects[name];ev=o.evaluated_get(dg);me=ev.to_mesh();trees[name]=BVHTree.FromPolygons([ev.matrix_world@v.co for v in me.vertices],[tuple(p.vertices) for p in me.polygons]);ev.to_mesh_clear()
  bm=bmesh.new();bm.from_mesh(o.data);edges=[e for e in bm.edges if e.is_manifold and all(v.co.z>1.46 for v in e.verts)];sharp=[e for e in edges if e.calc_face_angle()>math.radians(65)];stats[name]={'vertices':len(o.data.vertices),'hasCustomNormals':o.data.has_custom_normals,'flatFaces':sum(not p.use_smooth for p in o.data.polygons),'upperSharpEdges':len(sharp),'examples':[{'points':[list(v.co) for v in e.verts],'angleDegrees':math.degrees(e.calc_face_angle())} for e in sharp[:12]]};bm.free()
 cam=Vector((.20,-3,1.61));target=Vector((0,.015,1.57));direction=(target-cam).normalized();rot=direction.to_track_quat('-Z','Y');right=rot@Vector((1,0,0));up=rot@Vector((0,1,0))
 def ray(x,y):
  start=cam+right*((x+.5)/960-.5)*.65+up*(.5-(y+.5)/960)*.65;hits=[]
  for name,tree in trees.items():
   p,n,face,distance=tree.ray_cast(start,direction,5)
   if p is not None:hits.append({'object':name,'distance':distance,'face':face,'point':list(p),'normal':list(n)})
  return sorted(hits,key=lambda h:h['distance'])
 regions=[]
 for label2,box in [('left',[350,405,600,632]),('right',[560,637,600,638])]:
  counts=collections.Counter();upward=collections.Counter();near=0;samples=[]
  for y in range(box[2],box[3]):
   for x in range(box[0],box[1]):
    hits=ray(x,y)
    if not hits:continue
    counts[hits[0]['object']]+=1
    if hits[0]['normal'][2]>.5:upward[hits[0]['object']]+=1
    if len(hits)>1 and hits[1]['distance']-hits[0]['distance']<.001:near+=1
    if x%8==0 and y%4==0:samples.append({'pixel':[x,y],'hits':hits[:2]})
  regions.append({'label':label2,'frontHitCounts':dict(counts),'upwardFaces':dict(upward),'nearCoincidentPixelsUnder1mm':near,'samples':samples})
 reports.append({'label':label,'source':str(path),'frame':frame,'meshes':stats,'regions':regions})
(O/'construction_diagnosis.json').write_text(json.dumps(reports,indent=2));print(json.dumps([{'label':r['label'],'meshes':{n:{k:v for k,v in m.items() if k!='examples'} for n,m in r['meshes'].items()},'regions':[{k:v for k,v in a.items() if k!='samples'} for a in r['regions']]} for r in reports],indent=2))
