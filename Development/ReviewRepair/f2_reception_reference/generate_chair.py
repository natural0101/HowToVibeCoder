"""CPU-only independent Taxelle chair fallback, designed from the approved three-view.
Variable cross-section upholstery lofts. No primitive torus or box seat.
Unity metres: x/right, y/up, +z/front. Does not write into the Unity project.
"""
from pathlib import Path
import bpy,bmesh,numpy as np,math,json,hashlib
from mathutils import Vector
S=Path(__file__).parent;O=S/'chair_cad_candidate';O.mkdir(exist_ok=True)
bpy.ops.wm.read_factory_settings(use_empty=True)
def bp(v):return Vector((-v[0],-v[2],v[1]))
def linear(v):return v/12.92 if v<=.04045 else ((v+.055)/1.055)**2.4
def mat(name,rgb,rough):
 m=bpy.data.materials.new(name);m.use_nodes=True;m.use_backface_culling=True;m.diffuse_color=tuple(linear(v/255) for v in rgb)+(1,);p=m.node_tree.nodes['Principled BSDF'];p.inputs['Base Color'].default_value=m.diffuse_color;p.inputs['Roughness'].default_value=rough;return m
cloth=mat('Taxelle sage boucle wool',(184,191,180),.98);seam=mat('Sage tailored seam yarn',(163,174,157),.98);foot=mat('Hidden graphite glides',(30,31,28),.85)
n=1024;rng=np.random.default_rng(20261204);y,x=np.mgrid[0:n,0:n];cell=32;ix=x//cell;iy=y//cell
cx=rng.uniform(10,22,(32,32))[iy,ix];cy=rng.uniform(10,22,(32,32))[iy,ix];angle=rng.uniform(0,math.tau,(32,32))[iy,ix];px=x%cell-cx;py=y%cell-cy
xx=px*np.cos(angle)+py*np.sin(angle);yy=-px*np.sin(angle)+py*np.cos(angle);radius=np.sqrt((xx/8.4)**2+(yy/6.4)**2)
h=.8*np.exp(-((radius-1)/.20)**2)+rng.normal(0,.10,(n,n));h=(h+np.roll(h,1,0)*.25+np.roll(h,1,1)*.25)/1.5
# Coarser yarn bundles survive room-distance mipmapping; micro-fibres remain in the normal map.
coarse=rng.normal(0,.7,(32,32))[iy,ix]
albedo=np.ones((n,n,4),dtype=np.float32);albedo[:,:,:3]=np.array([184,191,180])/255*(.95+h[:,:,None]*.30+coarse[:,:,None]*.055)
dy,dx=np.gradient(h);norm=np.stack((-dx*2.2,-dy*2.2,np.ones_like(h)),axis=2);norm/=np.linalg.norm(norm,axis=2,keepdims=True);normal=np.ones((n,n,4),dtype=np.float32);normal[:,:,:3]=norm*.5+.5
roughness=np.ones((n,n,4),dtype=np.float32);roughness[:,:,:3]=np.clip(.995-h[:,:,None]*.12,.88,1)
nodes=cloth.node_tree.nodes;links=cloth.node_tree.links;p=nodes['Principled BSDF']
for key,arr in [('albedo',albedo),('normal',normal),('roughness',roughness)]:
 im=bpy.data.images.new('SageBoucle_'+key,n,n,alpha=True);im.colorspace_settings.name='sRGB' if key=='albedo' else 'Non-Color';im.pixels.foreach_set(arr.reshape(-1));im.update();im.filepath_raw=str(O/('sage_boucle_'+key+'.png'));im.file_format='PNG';im.save();node=nodes.new('ShaderNodeTexImage');node.image=im
 if key=='albedo':links.new(node.outputs['Color'],p.inputs['Base Color'])
 elif key=='roughness':links.new(node.outputs['Color'],p.inputs['Roughness'])
 else: nm=nodes.new('ShaderNodeNormalMap');nm.inputs['Strength'].default_value=.9;links.new(node.outputs['Color'],nm.inputs['Color']);links.new(nm.outputs['Normal'],p.inputs['Normal'])
def obj(name,vs,fs,material,uvs=None,wrap=None):
 me=bpy.data.meshes.new(name);me.from_pydata([bp(v) for v in vs],[],fs);me.update();o=bpy.data.objects.new(name,me);bpy.context.collection.objects.link(o);me.materials.append(material)
 bm=bmesh.new();bm.from_mesh(me);bmesh.ops.recalc_face_normals(bm,faces=bm.faces);bm.to_mesh(me);bm.free()
 for face in me.polygons:face.use_smooth=True
 layer=me.uv_layers.new(name='Physical boucle UV')
 for face in me.polygons:
  face_u=[uvs[me.loops[li].vertex_index][0] for li in face.loop_indices] if uvs is not None else []
  crosses=wrap and max(face_u)-min(face_u)>wrap*.5
  for li in face.loop_indices:
   vi=me.loops[li].vertex_index
   if uvs is not None and len(face.vertices)<=4:
    u,v=uvs[vi];layer.data[li].uv=(u+wrap if crosses and u<wrap*.5 else u,v)
   else:
    c=me.vertices[vi].co;axis=max(range(3),key=lambda i:abs(face.normal[i]));axes=[i for i in range(3) if i!=axis];layer.data[li].uv=(c[axes[0]]/.14,c[axes[1]]/.14)
 return o
def catmull(points,steps=6):
 points=[np.array(p,dtype=float) for p in points];out=[]
 for i in range(len(points)-1):
  a=points[max(0,i-1)];b=points[i];c=points[i+1];d=points[min(len(points)-1,i+2)]
  for t in np.linspace(0,1,steps,endpoint=False):out.append(.5*((2*b)+(-a+c)*t+(2*a-5*b+4*c-d)*t*t+(-a+3*b-3*c+d)*t*t*t))
 out.append(points[-1]);return out
def loft(name,control,material,segments=32):
 # control rows: x,height,depth,soft-section width,front/back depth.
 samples=catmull(control,5);vs=[];uvs=[];length=0
 for j,row in enumerate(samples):
  center=Vector(row[:3]);tangent=Vector(samples[min(j+1,len(samples)-1)][:3])-Vector(samples[max(j-1,0)][:3]);tangent.normalize();side=tangent.cross(Vector((0,0,1))).normalized();depth=side.cross(tangent).normalized()
  if j:length+=(center-Vector(samples[j-1][:3])).length
  for i in range(segments):
   a=i*math.tau/segments;c=math.cos(a);s=math.sin(a)
   # Soft rounded rectangular section, wider than a circular tube; dimensions vary along the member.
   c=math.copysign(abs(c)**.72,c);s=math.copysign(abs(s)**.72,s)
   vs.append(tuple(center+side*c*row[3]+depth*s*row[4]));uvs.append((i/segments*.52/.14,length/.14))
 fs=[tuple(range(segments-1,-1,-1)),tuple(range((len(samples)-1)*segments,len(samples)*segments))]
 for j in range(len(samples)-1):
  for i in range(segments):fs.append((j*segments+i,j*segments+(i+1)%segments,(j+1)*segments+(i+1)%segments,(j+1)*segments+i))
 return obj(name,vs,fs,material,uvs,.52/.14)
def ellipse_loft(name,rings,material,center_z=.025):
 vs=[];uv=[];count=96;distance=0;previous=None
 for y,rx,rz in rings:
  if previous:distance+=math.sqrt((y-previous[0])**2+(((rx-previous[1])+(rz-previous[2]))*.5)**2)
  previous=(y,rx,rz)
  for i in range(count):
   a=i*math.tau/count;vs.append((rx*math.cos(a),y,center_z+rz*math.sin(a)));uv.append((i/count*1.8/.14,distance/.14))
 fs=[tuple(range(count-1,-1,-1)),tuple(range((len(rings)-1)*count,len(rings)*count))]
 for j in range(len(rings)-1):
  for i in range(count):fs.append((j*count+i,j*count+(i+1)%count,(j+1)*count+(i+1)%count,(j+1)*count+i))
 return obj(name,vs,fs,material,uv,1.8/.14)
# Continuous rounded pouf body, with a visibly separate gently crowned cushion.
ellipse_loft('Upholstered_Pouf_Base',[(.025,.245,.253),(.037,.266,.275),(.065,.280,.289),(.12,.286,.296),(.30,.286,.296),(.385,.283,.293),(.423,.272,.282)],cloth)
ellipse_loft('Seat_Cushion',[(.416,.269,.280),(.428,.282,.290),(.448,.285,.293),(.467,.275,.284),(.485,.245,.250),(.496,.185,.189),(.501,.09,.092),(.502,.005,.005)],cloth)
ellipse_loft('Recessed_Base_and_Glides',[(0,.215,.223),(.009,.239,.246),(.024,.247,.254),(.030,.246,.253)],foot)
# The side supports flow up from the base and sweep rearward, not torus arms.
for sign,label in [(-1,'Left'),(1,'Right')]:
 controls=[(sign*.275,.055,-.065,.038,.057),(sign*.285,.075,-.075,.054,.072),(sign*.291,.17,-.105,.056,.080),(sign*.294,.37,-.150,.057,.086),(sign*.285,.56,-.210,.060,.090),(sign*.265,.685,-.257,.063,.094),(sign*.247,.72,-.272,.054,.086)]
 loft(label+'_Continuous_Side_Support',controls,cloth)
# Flattened padded back arch with a real negative-space gap above the seat.
loft('Rounded_Upper_Backrest',[(-.267,.666,-.254,.055,.086),(-.248,.719,-.276,.065,.094),(-.185,.765,-.294,.078,.099),(0,.790,-.305,.084,.103),(.185,.765,-.294,.078,.099),(.248,.719,-.276,.065,.094),(.267,.666,-.254,.055,.086)],cloth,40)
# Fine upholstery seam around the cushion, sewn flush into the cloth (0.65 mm radius).
vs=[];fs=[];count=128;cross=6
for i in range(count):
 a=i*math.tau/count;center=Vector((.284*math.cos(a),.447,.025+.292*math.sin(a)));radial=Vector((math.cos(a),0,math.sin(a)))
 for j in range(cross):b=j*math.tau/cross;vs.append(tuple(center+radial*.00065*math.cos(b)+Vector((0,.00065*math.sin(b),0))))
for i in range(count):
 for j in range(cross):fs.append((i*cross+j,i*cross+(j+1)%cross,((i+1)%count)*cross+(j+1)%cross,((i+1)%count)*cross+j))
obj('Seat_Tailored_Seam',vs,fs,seam)
parts=[o for o in bpy.data.objects if o.type=='MESH'];audit=[];allpoints=[]
for o in parts:
 bm=bmesh.new();bm.from_mesh(o.data);non=sum(not e.is_manifold for e in bm.edges);bm.free();assert non==0,(o.name,non);o.data.calc_loop_triangles();audit.append({'part':o.name,'vertices':len(o.data.vertices),'triangles':len(o.data.loop_triangles),'nonManifold':non});allpoints.extend(v.co for v in o.data.vertices)
bounds=[[min(v[i] for v in allpoints) for i in range(3)],[max(v[i] for v in allpoints) for i in range(3)]]
# Source remains logically separated; delivery GLB is one efficient mesh with material submeshes.
bpy.ops.wm.save_as_mainfile(filepath=str(O/'f2_taxelle_boucle_chair_CAD.blend'));bpy.ops.object.select_all(action='SELECT');bpy.context.view_layer.objects.active=parts[0];bpy.ops.object.join();bpy.context.object.name='f2_taxelle_boucle_chair_CAD';bpy.ops.export_scene.gltf(filepath=str(O/'f2_taxelle_boucle_chair_CAD.glb'),export_format='GLB',use_selection=True,export_yup=True,export_animations=False)
report={'status':'CAD_FALLBACK_CANDIDATE_ROOT_VISUAL_COMPARISON_REQUIRED','coordinateSystem':'Unity metres, +Z forward','parts':audit,'triangles':sum(v['triangles'] for v in audit),'boundsBlender':bounds,'dimensionsUnity':[bounds[1][0]-bounds[0][0],bounds[1][2]-bounds[0][2],bounds[1][1]-bounds[0][1]],'seatHeight':.502,'reference':'exec-05d58aea-f550-4c6b-85ef-1b911f28f765.png','sha256':hashlib.sha256((O/'f2_taxelle_boucle_chair_CAD.glb').read_bytes()).hexdigest()}
(O/'chair_measurements.json').write_text(json.dumps(report,indent=2));print('CHAIR_CANDIDATE',json.dumps(report))
