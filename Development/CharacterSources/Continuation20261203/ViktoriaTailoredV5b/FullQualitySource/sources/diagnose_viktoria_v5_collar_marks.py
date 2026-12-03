"""Ray attribution of visible marks in root's v5 modular_deform, no edits."""
from pathlib import Path
import bpy,json,math
from mathutils import Vector,Quaternion
from mathutils.bvhtree import BVHTree
O=Path(__file__).parent.parent/'models/candidates/viktoria_tailored_modular_v5_20261203';bpy.ops.wm.open_mainfile(filepath=str(O/'Viktoria_Tailored_Modular_v5.blend'));rig=bpy.data.objects['Armature'];rig.animation_data.action=None
for b in rig.pose.bones:b.matrix_basis.identity()
for name,angle,world in [('Head',35,(0,0,1)),('LeftUpperArm',-45,(1,0,0)),('LeftLowerArm',-30,(1,0,0)),('RightUpperArm',-20,(1,0,0))]:
 b=rig.pose.bones[name];axis=b.matrix.to_3x3().inverted()@Vector(world);b.rotation_mode='QUATERNION';b.rotation_quaternion=Quaternion(axis,math.radians(angle));bpy.context.view_layer.update()
dg=bpy.context.evaluated_depsgraph_get();trees={};mats={}
names=['Jacket_Collar','Jacket_Body','Jacket_Lapel_L','Jacket_Lapel_R','Shirt_Body','Shirt_CollarStand','Shirt_CollarLeaf_L','Shirt_CollarLeaf_R']
for name in names:
 o=bpy.data.objects[name];ev=o.evaluated_get(dg);me=ev.to_mesh();trees[name]=BVHTree.FromPolygons([ev.matrix_world@v.co for v in me.vertices],[tuple(p.vertices) for p in me.polygons]);mats[name]=[m.name for m in o.data.materials];ev.to_mesh_clear()
cam=Vector((.20,-3,1.61));target=Vector((0,.015,1.57));direction=(target-cam).normalized();rot=direction.to_track_quat('-Z','Y');right=rot@Vector((1,0,0));up=rot@Vector((0,1,0))
def ray(x,y):
 start=cam+right*((x+.5)/960-.5)*.65+up*(.5-(y+.5)/960)*.65;hits=[]
 for name,tree in trees.items():
  p,n,face,distance=tree.ray_cast(start,direction,5)
  if p is not None:hits.append({'object':name,'distance':distance,'face':face,'point':list(p),'normal':list(n),'material':mats[name]})
 return sorted(hits,key=lambda h:h['distance'])
points=[(361,614),(362,615),(363,616),(364,618),(597,615),(598,617),(599,619),(600,620),(582,605),(392,603)]
samples=[{'pixel':[x,y],'hits':ray(x,y)[:3]} for x,y in points]
regions=[]
for label,box in [('left',[354,374,602,628]),('right',[588,608,602,630])]:
 counts={};shirt=[]
 for y in range(box[2],box[3]):
  for x in range(box[0],box[1]):
   hits=ray(x,y)
   if hits:
    n=hits[0]['object'];counts[n]=counts.get(n,0)+1
    if n.startswith('Shirt'):shirt.append({'pixel':[x,y],'hit':hits[0]})
 regions.append({'label':label,'box':box,'frontHitCounts':counts,'shirtPixels':shirt})
report={'status':'DIAGNOSIS_ONLY_NO_SOURCE_CHANGE','camera':'exact root modular_deform orthographic camera','samples':samples,'regions':regions}
(O/'collar_mark_diagnosis.json').write_text(json.dumps(report,indent=2));print(json.dumps({'samples':[{**s,'hits':[{'object':h['object'],'face':h['face'],'material':h['material']} for h in s['hits']]} for s in samples],'regions':[{k:v for k,v in r.items() if k!='shirtPixels'} for r in regions]}))
