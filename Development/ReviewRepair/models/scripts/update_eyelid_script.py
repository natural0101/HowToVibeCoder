from pathlib import Path
p=Path('work/review_repair/models/scripts/rebuild_spherical_eyes.py');s=p.read_text();a=s.index(' verts=[];faces=[];rows=9;n=80');b=s.index(' bpy.ops.mesh.primitive_uv_sphere_add',a);s=s[:a]+s[b:];a=s.index('bm=bmesh.new();bm.from_mesh(body.data);bmesh.ops.remove_doubles');b=s.index("out=root/'candidates/viktoria_spherical_eyes'",a)
s=s[:a]+'''bm=bmesh.new();bm.from_mesh(body.data);bmesh.ops.remove_doubles(bm,verts=list(bm.verts),dist=.000003);rm=[]
for f in bm.faces:
 p=f.calc_center_median()
 if p.y<-.23 and ((abs(p.x)-.101)/.060)**2+((p.z-.092)/.034)**2<1:rm.append(f)
bmesh.ops.delete(bm,geom=rm,context='FACES');cl=bm.loops.layers.float_color.new('LidColor');uv=bm.loops.layers.uv.active
lidmat=material('IntegratedSkinEyelids',(1,1,1),.64);bs=lidmat.node_tree.nodes.get('Principled BSDF');vc=lidmat.node_tree.nodes.new('ShaderNodeVertexColor');vc.layer_name='LidColor';lidmat.node_tree.links.new(vc.outputs['Color'],bs.inputs['Base Color']);body.data.materials.append(lidmat);mi=len(body.data.materials)-1
for sign in [-1,1]:
 cx=sign*.101;skin=sample_skin(cx,.026)
 boundary=[v for v in bm.verts if v.co.y<-.23 and abs(v.co.x-cx)<.08 and .04<v.co.z<.15 and any(e.is_boundary for e in v.link_edges)]
 boundary.sort(key=lambda v:math.atan2((v.co.z-.092)/.034,(v.co.x-cx)/.060));count=len(boundary);colors={};rows=[boundary];print('LID_BOUNDARY',sign,count)
 for v in boundary:
  cs=[]
  for l in v.link_loops:
   u,vv=l[uv].uv;cs.append(pixels[int(vv*th)%th,int(u*tw)%tw,:3])
  colors[v]=(*np.power(np.mean(cs,axis=0),2.2),1)
 for t in [.45,.85,.98,1.0]:
  row=[]
  for ov in boundary:
   p=ov.co;a=math.atan2((p.z-.092)/.034,(p.x-cx)/.060);dx=.043*math.cos(a);dz=.0145*math.sin(a)-.002;inner=Vector((cx+dx,-.245-math.sqrt(max(.00001,.046**2-dx**2-dz**2))-.0015,.092+dz));co=p.lerp(inner,t);co.y-=.001*math.sin(math.pi*t);v=bm.verts.new(co);row.append(v)
   col=np.array(colors[ov][:3])*(1-t)+skin*.94*t
   if t==1.0 and math.sin(a)>0:col=np.array([.055,.028,.019])
   colors[v]=(*col,1)
  rows.append(row)
 for j in range(len(rows)-1):
  for i in range(count):
   k=(i+1)%count;f=bm.faces.new((rows[j][i],rows[j][k],rows[j+1][k],rows[j+1][i]));f.material_index=mi;f.smooth=True
   for l in f.loops:l[cl]=colors[l.vert]
bmesh.ops.recalc_face_normals(bm,faces=list(bm.faces));bm.to_mesh(body.data);bm.free()
''' +s[b:];p.write_text(s)
