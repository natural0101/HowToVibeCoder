"""Local module repair only: hair rim, ear clearance, brows and eye placement. No render/bake."""
import bpy,bmesh,json,math,hashlib
import numpy as np
from pathlib import Path
from mathutils import Vector
from mathutils.bvhtree import BVHTree
ROOT=Path(__file__).parents[1];SOURCE=ROOT/'candidates/viktoria_modular_cpu_20261203';OUT=ROOT/'candidates/viktoria_modular_cpu_v2_20261203';OUT.mkdir(exist_ok=True)
bpy.ops.wm.open_mainfile(filepath=str(SOURCE/'portrait_candidate.blend'))
head=next(o for o in bpy.context.scene.objects if o.name.startswith('viktoria_HeadSkin'))
hair=next(o for o in bpy.context.scene.objects if o.name.startswith('Viktoria_HairCap'))
eyes=next(o for o in bpy.context.scene.objects if o.name.startswith('Viktoria_eye'))
old_brows=next(o for o in bpy.context.scene.objects if o.name.startswith('viktoria_Brows'))
def vertex_hash(obj):return hashlib.sha256(np.asarray([v.co[:] for v in obj.data.vertices],dtype=np.float32).tobytes()).hexdigest()
head_before=vertex_hash(head);head_bvh=BVHTree.FromObject(head,bpy.context.evaluated_depsgraph_get());center=Vector((0,-.15,.20))
def smooth(a,b,x):
    t=max(0,min(1,(x-a)/(b-a)));return t*t*(3-2*t)
def skin_hit(point):
    ray=(point-center).normalized();p,n,ix,d=head_bvh.ray_cast(center+ray*1.5,-ray,1.5)
    return p,n

# Retain crown silhouette; shorten only side columns over the pinna and seat the last rows.
cols=128;rows=48;original=[v.co.copy() for v in hair.data.vertices]
old_colors=[d.color[:] for d in hair.data.color_attributes['SourceHairColor'].data]
verts=[p.copy() for p in original];colors=list(old_colors);trimmed=[];edge_normals=[];snapped=0
for c in range(cols):
    edge=original[rows*cols+c]
    ear_weight=smooth(.14,.20,abs(edge.x))*smooth(-.29,-.225,edge.y)*(1-smooth(.03,.085,edge.y))
    target_z=max(edge.z,.185)*ear_weight+edge.z*(1-ear_weight)
    crosses_ear=any(abs(original[r*cols+c].x)>.17 and -.25<original[r*cols+c].y<.06 and original[r*cols+c].z<.18 for r in range(rows+1))
    if crosses_ear:target_z=max(target_z,.19)
    cut=float(rows)
    if target_z>edge.z+.00001:
        for r in range(rows):
            a=original[r*cols+c];b=original[(r+1)*cols+c]
            if a.z>=target_z>b.z:
                cut=r+(a.z-target_z)/(a.z-b.z);trimmed.append(c);break
    for r in range(rows+1):
        sample=cut*r/rows;i=min(rows-1,int(sample));f=sample-i
        p=original[i*cols+c].lerp(original[(i+1)*cols+c],f)
        color=np.asarray(old_colors[i*cols+c])*(1-f)+np.asarray(old_colors[(i+1)*cols+c])*f
        if r>=rows-6:
            hit,n=skin_hit(p)
            if hit is not None:
                weight=smooth(rows-6,rows,r);p=p.lerp(hit+n.normalized()*.0025,weight);snapped+=1
        verts[r*cols+c]=p;colors[r*cols+c]=tuple(color)
    hit,n=skin_hit(verts[rows*cols+c]);edge_normals.append(n.normalized() if n is not None else (verts[rows*cols+c]-center).normalized())
faces=[tuple(p.vertices) for p in hair.data.polygons]
# Close the visible edge with a thin inward return. The inner rim rests beneath skin.
inner_start=len(verts)
for c in range(cols):
    v=verts[rows*cols+c];verts.append(v-edge_normals[c]*.005);colors.append(colors[rows*cols+c])
for c in range(cols):
    nxt=(c+1)%cols;faces.append((rows*cols+c,rows*cols+nxt,inner_start+nxt,inner_start+c))
mesh=bpy.data.meshes.new('Hair_RimSeated_EarClear');mesh.from_pydata(verts,[],faces);mesh.update()
for mat in hair.data.materials:mesh.materials.append(mat)
attr=mesh.color_attributes.new(name='SourceHairColor',type='FLOAT_COLOR',domain='POINT')
for i,col in enumerate(colors):attr.data[i].color=col
hair.data=mesh
for f in mesh.polygons:f.use_smooth=True

# Eye modules: fill the socket corners without editing the clean head topology.
vertex_material={}
for f in eyes.data.polygons:
    for index in f.vertices:vertex_material[index]=f.material_index
eye_report=[];eye_centers=[]
for sign in [-1,1]:
    sphere=[v for v in eyes.data.vertices if vertex_material[v.index]==0 and v.co.x*sign>0]
    pts=np.asarray([v.co[:] for v in sphere]);ctr=Vector((pts.min(axis=0)+pts.max(axis=0))/2);radius=max((v.co-ctr).length for v in sphere)
    new_ctr=ctr+Vector((0,-.0015,0));new_radius=radius*1.045;eye_centers.append(new_ctr)
    iris_z_shift=.0038
    for v in eyes.data.vertices:
        if v.co.x*sign<=0:continue
        mi=vertex_material[v.index]
        if mi==0:v.co=new_ctr+(v.co-ctr)*1.045
        else:
            ratio=.70 if mi==1 else .75
            x=(v.co.x-ctr.x)*ratio;z=(v.co.z-ctr.z)*ratio+iris_z_shift
            y=-math.sqrt(max(1e-10,new_radius*new_radius-x*x-z*z))-.00015*mi
            v.co=new_ctr+Vector((x,y,z))
    eye_report.append({'side':sign,'original_center':list(ctr),'new_center':list(new_ctr),'radius_scale':1.045,'iris_radius_scale':.70,'pupil_radius_scale':.75,'iris_raise':iris_z_shift})
eyes.data.update()

# Replace flat-ended ribbons with a genuinely tapering curved volume on the skin.
brow_verts=[];brow_faces=[];brow_uv=[];samples=40;sides=12;ends=[]
for ctr in eye_centers:
    sign=1 if ctr.x>0 else -1;path=[];normals=[]
    for i in range(samples+1):
        t=i/samples;x=sign*(.034+.132*t);z=ctr.z+.033+.007*math.sin(math.pi*t)-.002*t
        p,n,ix,d=head_bvh.ray_cast(Vector((x,-.75,z)),Vector((0,1,0)),1.0)
        assert p is not None,'Brow ray failed'
        path.append(p+n.normalized()*.0015);normals.append(n.normalized())
    start=len(brow_verts)
    for i,p in enumerate(path):
        t=i/samples;tangent=(path[min(samples,i+1)]-path[max(0,i-1)]).normalized();normal=normals[i];vertical=tangent.cross(normal).normalized()
        envelope=math.sin(math.pi*t)**.65
        height=.00028+.0044*envelope*(1-.45*t);depth=.00020+.0016*envelope
        for j in range(sides):
            angle=2*math.pi*j/sides;brow_verts.append(tuple(p+vertical*(math.sin(angle)*height)+normal*(math.cos(angle)*depth)));brow_uv.append((j/sides,t))
    for i in range(samples):
        for j in range(sides):
            a=start+i*sides+j;b=start+i*sides+(j+1)%sides;brow_faces.append((a,b,b+sides,a+sides))
    for i,reverse in [(0,True),(samples,False)]:
        tip=len(brow_verts);brow_verts.append(tuple(path[i]));brow_uv.append((.5,i/samples))
        for j in range(sides):
            a=start+i*sides+j;b=start+i*sides+(j+1)%sides;brow_faces.append((tip,b,a) if reverse else (tip,a,b))
    ends.append({'side':sign,'inner_half_height':.00028,'outer_half_height':.00028,'max_half_height':.00468,'samples':samples})
brow_mesh=bpy.data.meshes.new('Tapered_Volume_Brows');brow_mesh.from_pydata(brow_verts,[],brow_faces);brow_mesh.update();uv=brow_mesh.uv_layers.new(name='UVMap')
for f in brow_mesh.polygons:
    for loop in f.loop_indices:uv.data[loop].uv=brow_uv[brow_mesh.loops[loop].vertex_index]
mat=old_brows.data.materials[0].copy();mat.name='Tapered_BrowFibres';brow_mesh.materials.append(mat)
bm=bmesh.new();bm.from_mesh(brow_mesh);bmesh.ops.recalc_face_normals(bm,faces=list(bm.faces));bm.to_mesh(brow_mesh);bm.free()
for f in brow_mesh.polygons:f.use_smooth=True
brows=bpy.data.objects.new('Viktoria_TaperedBrows_CANDIDATE',brow_mesh);bpy.context.collection.objects.link(brows);bpy.data.objects.remove(old_brows,do_unlink=True)
assert head_before==vertex_hash(head),'Clean head geometry changed'

def topology(obj):
    bm=bmesh.new();bm.from_mesh(obj.data);out={'vertices':len(bm.verts),'faces':len(bm.faces),'loose_vertices':sum(not v.link_faces for v in bm.verts),'zero_area_faces':sum(f.calc_area()<1e-12 for f in bm.faces),'internal_nonmanifold_edges':sum(not e.is_manifold and not e.is_boundary for e in bm.edges),'boundary_edges':sum(e.is_boundary for e in bm.edges)};bm.free();return out
def export(obj,name):
    bpy.ops.object.select_all(action='DESELECT');obj.select_set(True);bpy.ops.export_scene.gltf(filepath=str(OUT/(name+'.glb')),export_format='GLB',use_selection=True,export_animations=False)
for obj,name in [(hair,'hair_cap'),(eyes,'eyes'),(brows,'brows')]:export(obj,name)
bpy.ops.object.select_all(action='SELECT');bpy.ops.wm.save_as_mainfile(filepath=str(OUT/'portrait_candidate.blend'));bpy.ops.export_scene.gltf(filepath=str(OUT/'portrait_candidate.glb'),export_format='GLB',use_selection=True,export_animations=False)
ear_conflicts=sum(abs(v.co.x)>.18 and -.225<v.co.y<.03 and v.co.z<.145 for v in hair.data.vertices)
report={'status':'UNREVIEWED_CPU_ONLY','source_portrait_sha256':hashlib.sha256((SOURCE/'portrait_candidate.glb').read_bytes()).hexdigest(),'head_geometry_sha256_before':head_before,'head_geometry_sha256_after':vertex_hash(head),'head_topology_unchanged':True,'hair_columns_trimmed':len(trimmed),'hairline_vertices_seated':snapped,'ear_region_vertex_conflicts':ear_conflicts,'hair':topology(hair),'brows':topology(brows),'brow_taper':ends,'eyes':eye_report,'renders':0,'bakes':0,'threads':2,'visual_review_required':['Left temple gap and seated rim','Ear clearance from both sides','Brow taper and volume','Eye corners and lower iris clearance']}
(OUT/'repair_report.json').write_text(json.dumps(report,indent=2));print('CPU_LOCAL_REPAIR_COMPLETE',json.dumps(report))
