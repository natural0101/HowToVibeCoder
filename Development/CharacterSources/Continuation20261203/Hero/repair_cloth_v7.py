"""V7 repair source: continuous shirt underlap and anatomical lapel attachment."""
from pathlib import Path
import bpy,json,math,hashlib
from mathutils import Vector
from mathutils.bvhtree import BVHTree
S=Path(__file__).parent;G=S/'grip_candidate';O=G/'review_shotgun_v7';O.mkdir(exist_ok=True)
def smooth(a,b,x):
 t=max(0,min(1,(x-a)/(b-a)));return t*t*(3-2*t)
def components(o):
 adj=[[] for v in o.data.vertices]
 for e in o.data.edges:a,b=e.vertices;adj[a].append(b);adj[b].append(a)
 seen=set();parts=[]
 for i in range(len(adj)):
  if i in seen:continue
  todo=[i];seen.add(i);ids=[]
  while todo:
   v=todo.pop();ids.append(v)
   for n in adj[v]:
    if n not in seen:seen.add(n);todo.append(n)
  parts.append(ids)
 return parts
profile=[(.895,.183,.124),(.94,.180,.126),(1.04,.158,.116),(1.14,.167,.122),(1.24,.185,.134),(1.31,.185,.124),(1.39,.163,.090),(1.43,.110,.075),(1.46,.065,.060),(1.485,.058,.055)]
def interp(z,k):
 for a,b in zip(profile,profile[1:]):
  if a[0]<=z<=b[0]:return a[k]+(b[k]-a[k])*(z-a[0])/(b[0]-a[0])
 return profile[0 if z<profile[0][0] else -1][k]
def front(x,z):return .047-interp(z,2)*math.sqrt(max(.08,1-(x/interp(z,1))**2))
def repair():
 shirt=bpy.data.objects['MODULE_Shirt'];jacket=bpy.data.objects['MODULE_Jacket'];comps=components(shirt)
 bib=next(ids for ids in comps if len(ids)==2016 and min(shirt.data.vertices[i].co.z for i in ids)<1.11)
 changed=0;maxdelta=0
 for i in bib:
  v=shirt.data.vertices[i];x,y,z=v.co;factor=smooth(1.18,1.36,z)*(1-smooth(1.43,1.457,z));dx=.048*factor*min(1,abs(x)/.062)**1.4
  nx=x+math.copysign(dx,x);ny=y+front(nx,z)-front(x,z)
  delta=Vector((nx-x,ny-y,0));v.co+=delta
  if delta.length>1e-8:changed+=1;maxdelta=max(maxdelta,delta.length)
 # Jacket shell has anatomical weights; separate lapels/collar previously had torso-only weights.
 comps=components(jacket);shell=set(max(comps,key=len));jacket.data.calc_loop_triangles()
 faces=[tuple(t.vertices) for t in jacket.data.loop_triangles if all(i in shell for i in t.vertices)]
 pts=[v.co.copy() for v in jacket.data.vertices];tree=BVHTree.FromPolygons(pts,faces,all_triangles=True)
 panels=[ids for ids in comps if len(ids)==896 or (len(ids)==266 and min(jacket.data.vertices[i].co.z for i in ids)>1.13 and max(jacket.data.vertices[i].co.z for i in ids)>1.46)]
 def bary(p,a,b,c):
  u=b-a;v=c-a;w=p-a;den=u.dot(u)*v.dot(v)-u.dot(v)**2
  if abs(den)<1e-16:return [1,0,0]
  bb=(v.dot(v)*w.dot(u)-u.dot(v)*w.dot(v))/den;cc=(u.dot(u)*w.dot(v)-u.dot(v)*w.dot(u))/den;vs=[max(0,1-bb-cc),max(0,bb),max(0,cc)];return [q/sum(vs) for q in vs]
 changedWeights=0;maxdist=0
 for ids in panels:
  for i in ids:
   p,n,face,dist=tree.find_nearest(pts[i]);maxdist=max(maxdist,dist);weights={};tri=faces[face]
   for vi,factor in zip(tri,bary(p,*[pts[j] for j in tri])):
    for g in jacket.data.vertices[vi].groups:weights[g.group]=weights.get(g.group,0)+g.weight*factor
   vals=sorted([(j,w) for j,w in weights.items() if w>1e-6],key=lambda t:-t[1])[:4];total=sum(w for j,w in vals);assert total>0
   for g in list(jacket.data.vertices[i].groups):jacket.vertex_groups[g.group].remove([i])
   for j,w in vals:jacket.vertex_groups[j].add([i],w/total,'REPLACE')
   changedWeights+=1
 shirt.data.update();jacket.data.update()
 return {'shirtUnderlapVertices':changed,'maxShirtVertexDisplacement':maxdelta,'panelSkinVertices':changedWeights,'maxPanelToShellDistance':maxdist,'panelComponents':list(map(len,panels))}
reports=[]
for src,out in [(G/'rig_rest_v6/Hero_Fingers.blend',O/'Hero_Fingers_Cloth_v7.blend'),(G/'review_shotgun_v6/Hero_Shotgun_Review.blend',O/'Hero_Shotgun_ClothPose.blend')]:
 bpy.ops.wm.open_mainfile(filepath=str(src));reports.append(repair());bpy.ops.wm.save_as_mainfile(filepath=str(out))
 if 'Fingers' in out.name:
  bpy.ops.object.select_all(action='DESELECT');rig=bpy.data.objects['Armature']
  for o in bpy.data.objects:
   if o.name.startswith('MODULE_') or o==rig or o.name.startswith('Socket_'):o.select_set(True)
  bpy.context.view_layer.objects.active=rig;bpy.ops.export_scene.gltf(filepath=str(O/'Hero_Fingers_Cloth_v7.glb'),export_format='GLB',use_selection=True,export_skins=True,export_animations=False)
(O/'cloth_repair.json').write_text(json.dumps({'cause':['Shirt bib too narrow to cover real jacket front opening','Separate lapels/collar weighted rigid torso despite anatomical moving jacket shell'],'repairs':reports,'restAndPoseSameSourceFix':reports[0]==reports[1],'status':'ROOT_VISUAL_REVIEW_REQUIRED','removedFaces':0,'doubleSidedMaterialsAdded':0},indent=2));print('V7_CLOTH',json.dumps(reports))
code=(S/'package_shotgun_v6.py').read_text().replace("review_shotgun_v6","review_shotgun_v7").replace("Hero_Shotgun_ReweightedPose.blend","Hero_Shotgun_ClothPose.blend").replace("G/'rig_rest_v6/Hero_Fingers.glb'","O/'Hero_Fingers_Cloth_v7.glb'")
(S/'package_shotgun_v7.py').write_text(code)
