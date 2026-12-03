"""Fitted dress-shirt collar and tie. Canonical neck surface defines the fit."""
import bpy,bmesh,math,numpy as np
from mathutils import Vector
from mathutils.bvhtree import BVHTree
def build(R,front,finish,mesh,loft):
 before=set(bpy.data.objects)
 bpy.ops.import_scene.gltf(filepath=str(R/'Hero90s_Unity.glb'))
 imported=set(bpy.data.objects)-before
 ob=max((o for o in imported if o.type=='MESH'),key=lambda o:len(o.data.vertices))
 skin={i for i,m in enumerate(ob.data.materials) if m.name.split('.')[0] in ['Mat_Hero_Skin','Mat_Hero_Skin_Neck']}
 tree=BVHTree.FromPolygons([v.co.copy() for v in ob.data.vertices],[tuple(p.vertices) for p in ob.data.polygons if p.material_index in skin])
 def neck(a,z,clearance=.0028):
  direction=Vector((math.cos(a),math.sin(a),0))
  p=tree.ray_cast(Vector((0,.025,z)),direction)[0]
  assert p is not None,('No neck surface',a,z)
  return p+direction*clearance
 for o in imported:bpy.data.objects.remove(o,do_unlink=True)
 def topz(a):return 1.479+.006*max(0,-math.sin(a))**2
 def bottomz(a):return topz(a)-.028
 # Closed, neck-fitted collar stand: an uninterrupted ring with fabric thickness.
 angles=np.linspace(0,math.tau,96,endpoint=False)
 rows=[]
 for t in [0,.08,.92,1]:
  rows.append([neck(float(a),bottomz(a)*(1-t)+topz(a)*t) for a in angles])
 stand=finish(loft('FittedCollarStand',rows,True),'MODULE_CollarStand','shirt',thick=.0012)
 # Turn-down collar wraps over the top of the stand; front ends taper to points.
 aa=np.linspace(-math.pi/2+.24,3*math.pi/2-.24,96)
 rows=[]
 for t in np.linspace(0,1,7):
  row=[]
  for i,a in enumerate(aa):
   a=float(a);p=neck(a,topz(a),.0032)
   frontness=max(0,-math.sin(a));endness=math.exp(-min(i,len(aa)-1-i)/8)
   q=neck(a,topz(a)-.018,.006)
   q+=Vector((math.cos(a),math.sin(a),0))*(.004+.013*frontness)
   q.z-=.006*frontness+.021*endness
   # Front tips end against the shirt chest instead of dangling as flat plates.
   if frontness>.3:q.y=min(q.y,front(q.x,q.z)-.003)
   v=p.lerp(q,float(t));v+=Vector((math.cos(a),math.sin(a),0))*(.0012*math.sin(math.pi*t))
   row.append(v)
  rows.append(row)
 fold=finish(loft('TurnDownCollar',rows),'MODULE_ShirtCollarFold','shirt',thick=.0012)
 # Shirt bib joins the lower stand along the entire visible front arc.
 aa=np.linspace(-math.pi+.22,-.22,28);tops=[neck(float(a),bottomz(float(a)),.0028) for a in aa]
 rows=[]
 for t in np.linspace(0,1,36):
  row=[];blend=max(0,min(1,(float(t)-.65)/.35));blend=blend*blend*(3-2*blend)
  for i,p in enumerate(tops):
   z=1.10*(1-t)+p.z*t;q=-1+2*i/(len(tops)-1);width=.035+.035*max(0,min(1,(z-1.10)/.30))
   x=q*width*(1-blend)+p.x*blend;y=(front(x,z)+.005)*(1-blend)+p.y*blend
   row.append(Vector((x,y,z)))
  rows.append(row)
 bib=finish(loft('JoinedShirtBib',rows),'MODULE_ShirtFront','shirt',thick=.0012)
 surface=BVHTree.FromPolygons([v.co.copy() for v in bib.data.vertices],[tuple(p.vertices) for p in bib.data.polygons])
 def tie_y(x,z):
  hit=surface.ray_cast(Vector((x,-.5,z)),Vector((0,1,0)))[0]
  if hit is None:
   return neck(-math.pi/2,min(1.485,max(1.451,z))).y-.003
  return hit.y-.0025
 # Silk blade follows the shirt front; its top overlaps the bottom of the knot.
 outline=[(-.010,1.460),(.010,1.460),(.022,1.19),(0,1.17),(-.022,1.19)]
 blade=mesh('FittedTieBlade',[(x,tie_y(x,z),z) for x,z in outline],[tuple(range(len(outline)))])
 bm=bmesh.new();bm.from_mesh(blade.data);bmesh.ops.triangulate(bm,faces=list(bm.faces));bmesh.ops.subdivide_edges(bm,edges=list(bm.edges),cuts=10,use_grid_fill=True)
 for v in bm.verts:v.co.y=tie_y(v.co.x,v.co.z)
 bm.to_mesh(blade.data);bm.free()
 finish(blade,'MODULE_TieBlade','tie',thick=.0015)
 # A tapered closed knot volume, seated against the front of the collar stand.
 ztop=1.483;zbottom=1.453
 ytop=neck(-math.pi/2,ztop).y-.006;ybottom=tie_y(0,zbottom)-.002
 face=[(-.016,ytop,ztop),(.016,ytop,ztop),(.010,ybottom,zbottom),(-.010,ybottom,zbottom)]
 verts=face+[(x,y+.006,z) for x,y,z in face]
 knot=mesh('ClosedTieKnot',verts,[(0,1,2,3),(7,6,5,4),(0,4,5,1),(1,5,6,2),(2,6,7,3),(3,7,4,0)])
 finish(knot,'MODULE_TieKnot','tie')
 return {'stand':stand,'fold':fold,'bib':bib,'frontTopY':neck(-math.pi/2,ztop).y,'frontBottomY':neck(-math.pi/2,bottomz(-math.pi/2)).y}
