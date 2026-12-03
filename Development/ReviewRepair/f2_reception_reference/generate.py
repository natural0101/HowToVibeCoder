"""Taxelle reception CAD kit. CPU geometry only; never imports Unity or renders.
All design coordinates are Unity metres (x, height, forward); assets export at 1:1.
"""
from pathlib import Path
import bpy,bmesh,math,json,os,numpy as np
from mathutils import Vector
S=Path(__file__).parent;OUT=S/'assets';OUT.mkdir(exist_ok=True);TEX=S/'textures';TEX.mkdir(exist_ok=True)
def point(v):return Vector((-v[0],-v[2],v[1]))
def linear(c):return c/12.92 if c<=.04045 else ((c+.055)/1.055)**2.4
def material(name,color,rough=.7,metal=0):
 m=bpy.data.materials.new(name);m.use_nodes=True;m.use_backface_culling=True;m.diffuse_color=tuple(linear(v/255) for v in color)+(1,)
 p=m.node_tree.nodes.get('Principled BSDF');p.inputs['Base Color'].default_value=m.diffuse_color;p.inputs['Roughness'].default_value=rough;p.inputs['Metallic'].default_value=metal;return m
def noise_texture(name,color,kind):
 n=512;rng=np.random.default_rng(20261203);y,x=np.mgrid[0:n,0:n]
 if kind=='felt':
  h=rng.normal(0,.35,(n,n));h=(h+np.roll(h,1,0)+np.roll(h,1,1))/3;h+=.06*np.sin(x*.71+y*.37)
 else:h=.22*np.sin(x*.14+.7*np.sin(y*.025))+.08*np.sin(x*.72+.3*np.sin(y*.08))+rng.normal(0,.035,(n,n))
 albedo=np.ones((n,n,4),dtype=np.float32);albedo[:,:,:3]=np.array(color)/255*(1+h[:,:,None]*.16)
 dy,dx=np.gradient(h);normal=np.ones((n,n,4),dtype=np.float32);v=np.stack((-dx*.65,-dy*.65,np.ones_like(h)),axis=2);v/=np.linalg.norm(v,axis=2,keepdims=True);normal[:,:,:3]=v*.5+.5
 result=[]
 for suffix,arr in [('albedo',albedo),('normal',normal)]:
  im=bpy.data.images.new(name+'_'+suffix,n,n,alpha=True);im.colorspace_settings.name='Non-Color' if suffix=='normal' else 'sRGB';im.pixels.foreach_set(arr.reshape(-1));im.update();im.filepath_raw=str(TEX/(name+'_'+suffix+'.png'));im.file_format='PNG';im.save();result.append(im)
 return result
def textured(m,images,normal_detail=True):
 nodes=m.node_tree.nodes;links=m.node_tree.links;p=nodes.get('Principled BSDF')
 a=nodes.new('ShaderNodeTexImage');a.image=images[0];links.new(a.outputs['Color'],p.inputs['Base Color'])
 if not normal_detail:return
 n=nodes.new('ShaderNodeTexImage');n.image=images[1];normal=nodes.new('ShaderNodeNormalMap');normal.inputs['Strength'].default_value=.35;links.new(n.outputs['Color'],normal.inputs['Color']);links.new(normal.outputs['Normal'],p.inputs['Normal'])
def mesh(name,verts,faces,mat,bevel=0,smooth=False):
 me=bpy.data.meshes.new(name);me.from_pydata([point(v) for v in verts],[],faces);me.update();o=bpy.data.objects.new(name,me);bpy.context.collection.objects.link(o);o.data.materials.append(mat)
 bm=bmesh.new();bm.from_mesh(me);bmesh.ops.recalc_face_normals(bm,faces=bm.faces);bm.to_mesh(me);bm.free()
 if bevel:
  mod=o.modifiers.new('Manufactured edge radius','BEVEL');mod.width=bevel;mod.segments=3;bpy.context.view_layer.objects.active=o;bpy.ops.object.modifier_apply(modifier=mod.name)
 for p in o.data.polygons:p.use_smooth=smooth
 return o
def box(name,p,size,mat,r=.005):
 x,y,z=p;a,b,c=[q/2 for q in size];vs=[(x+i*a,y+j*b,z+k*c) for i,j,k in [(-1,-1,-1),(1,-1,-1),(1,1,-1),(-1,1,-1),(-1,-1,1),(1,-1,1),(1,1,1),(-1,1,1)]]
 return mesh(name,vs,[(0,3,2,1),(4,5,6,7),(0,1,5,4),(1,2,6,5),(2,3,7,6),(3,0,4,7)],mat,r)
def prism(name,outline,back,front,mat,r=0):
 n=len(outline);vs=[(x,y,z) for z in [back,front] for x,y in outline];fs=[tuple(range(n-1,-1,-1)),tuple(range(n,2*n))]+[(i,(i+1)%n,(i+1)%n+n,i+n) for i in range(n)];return mesh(name,vs,fs,mat,r)
def cylinder(name,a,b,r1,r2,mat,n=48):
 a=Vector(a);b=Vector(b);axis=(b-a).normalized();u=axis.cross(Vector((1,0,0)) if abs(axis.x)<.8 else Vector((0,0,1))).normalized();v=axis.cross(u);verts=[tuple(p+radius*(u*math.cos(t*math.tau/n)+v*math.sin(t*math.tau/n))) for p,radius in [(a,r1),(b,r2)] for t in range(n)]
 return mesh(name,verts,[tuple(range(n-1,-1,-1)),tuple(range(n,2*n))]+[(i,(i+1)%n,(i+1)%n+n,i+n) for i in range(n)],mat,.001,True)
def horizontal_polygon(name,outline,y0,y1,mat,r=0):
 n=len(outline);vs=[(x,y,z) for y in [y0,y1] for x,z in outline];return mesh(name,vs,[tuple(range(n-1,-1,-1)),tuple(range(n,2*n))]+[(i,(i+1)%n,(i+1)%n+n,i+n) for i in range(n)],mat,r)
def ellipse(rx,rz,c=(0,0),n=96):return [(c[0]+rx*math.cos(i*math.tau/n),c[1]+rz*math.sin(i*math.tau/n)) for i in range(n)]
def sweep_wall(name,path,thickness,y0,y1,mat):
 left=[];right=[]
 for i,p in enumerate(path):
  tangent=Vector(path[min(i+1,len(path)-1)])-Vector(path[max(0,i-1)]);tangent.normalize();normal=Vector((-tangent.y,tangent.x));left.append(tuple(Vector(p)+normal*thickness/2));right.append(tuple(Vector(p)-normal*thickness/2))
 return horizontal_polygon(name,left+right[::-1],y0,y1,mat,.006)
def arch():
 # One closed relief surface: no overlapping substrate/rib shells or interior faces.
 r=1.075;spring=2.175;xs={-r,r,0,-.006,.006}
 centers=[-1.05+i*.060 for i in range(36)]
 for c in centers:
  for d in [-.030,-.018,-.012,-.009,-.0075,-.006,-.003,0,.003,.006,.0075,.009,.012,.018,.030]:
   if -r<c+d<r:xs.add(round(c+d,7))
 xs=sorted(xs);vs=[];cols=len(xs);rows=6
 for back in [False,True]:
  for x in xs:
   inner=1.10+math.sqrt(max(0,1.04**2-x*x));top=spring+math.sqrt(max(0,r*r-x*x))
   nearest=min(abs(x-c) for c in centers);groove=.5+.5*math.cos(math.pi*nearest/.009) if nearest<.009 else 0
   for row,h in enumerate([0,inner-.012,inner,inner+.012,top-.003,top]):
    above=[0,0,.5,1,1,1][row];side=max(0,min(1,(x+.006)/.012));zone=(1-side)*above+side*(1-above)
    depth=0 if back else .039-.0016*groove*zone
    vs.append((x,h,depth))
 fs=[];count=cols*rows
 for surface in [0,1]:
  off=surface*count
  for c in range(cols-1):
   for j in range(rows-1):
    a=off+c*rows+j;face=(a,a+rows,a+rows+1,a+1);fs.append(face if not surface else face[::-1])
 boundary=[c*rows for c in range(cols)]+[(cols-1)*rows+j for j in range(1,rows)]+[c*rows+rows-1 for c in range(cols-2,-1,-1)]+[j for j in range(rows-2,0,-1)]
 for i,a in enumerate(boundary):b=boundary[(i+1)%len(boundary)];fs.append((a,b,b+count,a+count))
 mesh('Single continuous milled felt relief',vs,fs,felt)
def counter():
 # One continuous U wall with quarter-round corners; no cylinder/box collage.
 path=[(-1.64,-.56),(-1.64,.15)]+[(-1.24+.4*math.cos(a),.15+.4*math.sin(a)) for a in np.linspace(math.pi,math.pi/2,25)[1:]]
 path+=[(1.24,.55)]+[(1.24+.4*math.cos(a),.15+.4*math.sin(a)) for a in np.linspace(math.pi/2,0,25)[1:]]+[(1.64,-.56)]
 sweep_wall('Continuous warm mineral counter shell',path,.115,.065,1.055,mineral)
 sweep_wall('Recessed graphite toe shadow',path,.075,.018,.075,graphite)
 # Deep continuous U-shaped counter supports all retained quest-terminal / desk props at 1.095 m.
 outer=[(-1.72,-.62),(-1.72,.15)]+[(-1.24+.48*math.cos(a),.15+.48*math.sin(a)) for a in np.linspace(math.pi,math.pi/2,25)[1:]]+[(1.24,.63)]+[(1.24+.48*math.cos(a),.15+.48*math.sin(a)) for a in np.linspace(math.pi/2,0,25)[1:]]+[(1.72,-.62)]
 inner=[(1.16,-.62),(1.16,-.09),(-1.16,-.09),(-1.16,-.62)]
 horizontal_polygon('Single rounded solid surface countertop',outer+inner,1.055,1.095,mineral,.012)
 horizontal_polygon('Staff oak worktop',ellipse(1.45,.42,(0,-.17)),.735,.765,oak,.009)
 box('Staff drawer carcass',(1.18,.40,-.12),(.45,.68,.56),mineral,.015)
 for y in [.31,.55]:box('Staff drawer front',(1.18,y,-.412),(.42,.215,.025),oak,.005)
def table():
 horizontal_polygon('Soft oval tabletop',ellipse(.245,.205),.535,.555,mineral,.009)
 cylinder('Satin pedestal',(0,.027,0),(0,.539,0),.014,.014,satin)
 horizontal_polygon('Thin oval weighted foot',ellipse(.17,.135),.005,.025,satin,.008)
def cabinet():
 # Matches existing 1.025 m paperwork plane, with purposeful upper files and a small open shelf.
 box('Cabinet lower carcass',(0,.54,0),(2.20,.94,.52),oak,.012)
 box('Top mineral work ledge',(0,1.0125,0),(2.23,.025,.55),mineral,.008)
 box('Recessed toe kick',(0,.055,-.035),(2.08,.11,.41),graphite,.006)
 for x in [-.825,-.275,.275,.825]:
  box('Oak cabinet front',(x,.528,.269),(.538,.89,.035),oak,.006)
  box('Recessed top finger rail',(x,.975,.273),(.48,.012,.014),graphite,.002)
 # Open wall-mounted shelf has actual thickness and closed book volumes.
 for y in [1.32,1.76,2.18]:box('Upper oak horizontal shelf',(0,y,-.105),(2.18,.025,.33),oak,.004)
 for x in [-1.078,-.36,.36,1.078]:box('Upper shelf end or divider',(x,1.75,-.105),(.025,.88,.33),oak,.004)
 for row,y in enumerate([1.345,1.785]):
  for i in range(13 if row==0 else 8):
   x=-.99+i*.084;h=.31+(i%3)*.008
   box('HR document folder %d %02d'%(row,i),(x,y+h/2,-.085),(.065,h,.26),foldercolors[(i+row)%len(foldercolors)],.003)
   box('Physical paper spine insert',(x,y+h*.68,.049),(.039,.071,.002),paper,.0005)
  for k in range(3):box('Pending document stack',(.70,y+.014+k*.025,-.09),(.38,.022,.25),paper,.002)
 # Match the existing credenza's 2.45 m collision footprint exactly.
 for o in bpy.data.objects:
  if o.type=='MESH':
   for v in o.data.vertices:v.co.x*=2.45/2.23
def lamp():
 horizontal_polygon('Oval lamp foot',ellipse(.14,.11),.004,.022,satin,.007)
 cylinder('Slim floor lamp stem',(0,.02,0),(0,1.51,0),.009,.009,satin,32)
 # Dish built from lathed profile, oriented toward the waiting pair.
 axis=Vector((.12,.78,.62)).normalized();center=Vector((0,1.57,.015));u=axis.cross(Vector((1,0,0))).normalized();v=axis.cross(u)
 profile=[(0,-.025),(.045,-.024),(.09,-.014),(.12,.008),(.124,.016),(.119,.021),(.105,.008),(.068,-.006),(0,-.010)];verts=[]
 for radius,depth in profile:
  for i in range(64):verts.append(tuple(center+axis*depth+radius*(u*math.cos(i*math.tau/64)+v*math.sin(i*math.tau/64))))
 faces=[(j*64+i,j*64+(i+1)%64,(j+1)*64+(i+1)%64,(j+1)*64+i) for j in range(len(profile)-1) for i in range(64)]
 o=mesh('Spun aluminium shallow lamp bowl',verts,faces,satin,0,True)
 # Weld pole rings; the shell has a single closed manifold surface.
 bm=bmesh.new();bm.from_mesh(o.data);bmesh.ops.remove_doubles(bm,verts=bm.verts,dist=.000001);bmesh.ops.recalc_face_normals(bm,faces=bm.faces);bm.to_mesh(o.data);bm.free()
 cylinder('Warm opal lens',tuple(center+axis*-.009),tuple(center+axis*-.006),.068,.068,opal)
def uv(o):
 layer=o.data.uv_layers.new(name='Physical UV');scale=.24 if 'felt' in o.data.materials[0].name.lower() else .65
 for poly in o.data.polygons:
  normal=poly.normal;axis=max(range(3),key=lambda i:abs(normal[i]));axes=[i for i in range(3) if i!=axis]
  for li in poly.loop_indices:
   c=o.data.vertices[o.data.loops[li].vertex_index].co;layer.data[li].uv=(c[axes[0]]/scale,c[axes[1]]/scale)
report=json.loads((S/'asset_audit.json').read_text()) if (S/'asset_audit.json').exists() else {}
for name,builder in [('f2_taxelle_felt_arch',arch),('f2_taxelle_reception_counter',counter),('f2_taxelle_side_table',table),('f2_taxelle_document_cabinet',cabinet),('f2_taxelle_floor_lamp',lamp)]:
 if os.environ.get('TAXELLE_ASSET',name)!=name:continue
 bpy.ops.wm.read_factory_settings(use_empty=True)
 felt=material('Taxelle raspberry acoustic felt',(163,14,66),.97);textured(felt,noise_texture('raspberry_felt',(163,14,66),'felt'),normal_detail=False)
 mineral=material('Warm matte mineral solid surface',(230,224,214),.63);oak=material('Pale ash oak joinery',(200,185,157),.58);textured(oak,noise_texture('pale_ash_oak',(200,185,157),'oak'))
 graphite=material('Recess shadow graphite',(36,40,40),.78);satin=material('Champagne satin aluminium',(222,214,196),.4,.65);paper=material('Warm uncoated paper',(226,224,212),.88);opal=material('Warm opal diffuser',(251,242,217),.6);opal.node_tree.nodes['Principled BSDF'].inputs['Emission Color'].default_value=(1,.81,.55,1);opal.node_tree.nodes['Principled BSDF'].inputs['Emission Strength'].default_value=.6
 foldercolors=[material('HR folder sage',(135,149,130),.85),material('HR folder oat',(191,181,160),.85),material('HR folder stone',(171,175,169),.85)]
 builder();objects=[o for o in bpy.data.objects if o.type=='MESH'];non=0;tri=0;verts=[]
 for o in objects:
  uv(o);bm=bmesh.new();bm.from_mesh(o.data);non+=sum(not e.is_manifold for e in bm.edges);bm.free();o.data.calc_loop_triangles();tri+=len(o.data.loop_triangles);verts.extend(o.matrix_world@v.co for v in o.data.vertices)
 assert non==0,(name,'non-manifold edges',non)
 bpy.ops.wm.save_as_mainfile(filepath=str(OUT/(name+'.blend')))
 # One renderer per atomic asset, with authored material submeshes.
 bpy.ops.object.select_all(action='SELECT');bpy.context.view_layer.objects.active=objects[0];bpy.ops.object.join();bpy.context.object.name=name
 bpy.ops.export_scene.gltf(filepath=str(OUT/(name+'.glb')),export_format='GLB',use_selection=True,export_yup=True,export_animations=False)
 report[name]={'objects':len(objects),'triangles':tri,'nonManifoldEdges':non,'blenderBounds':[[min(v[i] for v in verts) for i in range(3)],[max(v[i] for v in verts) for i in range(3)]]}
(S/'asset_audit.json').write_text(json.dumps(report,indent=2));print('CAD_ASSETS',json.dumps(report))
