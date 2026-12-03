"""CPU-only staging of independent Viktoria modules. Never invokes render or bake."""
import bpy,bmesh,json,math,hashlib,shutil
import numpy as np
from pathlib import Path
from mathutils import Vector
from mathutils.bvhtree import BVHTree
from mathutils.geometry import barycentric_transform

ROOT=Path(__file__).parents[1]
OUT=ROOT/'candidates/viktoria_modular_cpu_20261203'
OUT.mkdir(parents=True,exist_ok=True)
(OUT/'cpu_geometry_report.json').write_text(json.dumps({'status':'PREPARING_NOT_REVIEWABLE','renders_run':0,'gpu_used':False}))
BASE=ROOT/'candidates/viktoria_mpfb'
SOURCE=ROOT.parents[1]/'colab/downloads/review/repair_viktoria_head45.glb'
for path in [BASE/'viktoria_mpfb.glb',BASE/'recipe.json',SOURCE]:
    dst=OUT/'sources'/path.name;dst.parent.mkdir(exist_ok=True)
    if not dst.exists():shutil.copy2(path,dst)
for path in (BASE/'modules').glob('*.glb'):
    dst=OUT/'preserved_modules'/path.name;dst.parent.mkdir(exist_ok=True)
    if not dst.exists():shutil.copy2(path,dst)

bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.gltf(filepath=str(SOURCE))
src=next(o for o in bpy.context.scene.objects if o.type=='MESH')
bpy.context.view_layer.objects.active=src;src.select_set(True);bpy.ops.object.transform_apply(location=True,rotation=True,scale=True)
src.data.calc_loop_triangles()
coords=[v.co.copy() for v in src.data.vertices]
triangles=[tuple(t.vertices) for t in src.data.loop_triangles]
uvs=[[Vector((*src.data.uv_layers.active.data[i].uv,0)) for i in t.loops] for t in src.data.loop_triangles]
bvh=BVHTree.FromPolygons(coords,triangles,all_triangles=True)
bsdf=next(n for n in src.data.materials[0].node_tree.nodes if n.type=='BSDF_PRINCIPLED')
tex=bsdf.inputs['Base Color'].links[0].from_node.image
tw,th=tex.size;pixels=np.empty(tw*th*4,dtype=np.float32);tex.pixels.foreach_get(pixels);pixels=pixels.reshape(th,tw,4)

def sample_color(p,tri_index):
    ids=triangles[tri_index]
    uv=barycentric_transform(p,*(coords[i] for i in ids),*uvs[tri_index])
    return pixels[min(th-1,max(0,int(uv.y*th))),min(tw-1,max(0,int(uv.x*tw))),:3].copy()

def hair_at(p,col):
    r,g,b=col
    spatial=p.z>.24 or (abs(p.x)>.19 and p.z>-.11) or (p.y>.035 and p.z>-.27)
    return bool(spatial and r<.68 and g<.44 and b<.36 and (r-g>.08 or max(col)<.32))

# Keep the untouched generated hair component as a source reference, without any eye geometry.
hair_faces=[]
for poly in src.data.polygons:
    p=poly.center;loops=list(poly.loop_indices);uv=np.mean([src.data.uv_layers.active.data[i].uv[:] for i in loops],axis=0)
    col=pixels[min(th-1,max(0,int(uv[1]*th))),min(tw-1,max(0,int(uv[0]*tw))),:3]
    if hair_at(p,col):hair_faces.append(poly.index)
source_hair=src.copy();source_hair.data=src.data.copy();bpy.context.collection.objects.link(source_hair);source_hair.name='SourceHairOnly_REFERENCE_NOT_APPROVED'
bm=bmesh.new();bm.from_mesh(source_hair.data);bm.faces.ensure_lookup_table();keep=set(hair_faces)
bmesh.ops.delete(bm,geom=[f for f in bm.faces if f.index not in keep],context='FACES')
loose=[v for v in bm.verts if not v.link_faces]
if loose:bmesh.ops.delete(bm,geom=loose,context='VERTS')
bm.to_mesh(source_hair.data);bm.free()
bpy.ops.object.select_all(action='DESELECT');source_hair.select_set(True)
bpy.ops.export_scene.gltf(filepath=str(OUT/'source_hair_reference.glb'),export_format='GLB',use_selection=True,export_animations=False)

# Reconstruct one continuous scalp shell from the source silhouette, with regular quad rows.
center=Vector((0,.015,.19));columns=128;rows=48
def direction(phi,theta):return Vector((math.sin(theta)*math.cos(phi),math.sin(theta)*math.sin(phi),math.cos(theta)))
def cast(phi,theta):
    ray=direction(phi,theta);return bvh.ray_cast(center+ray*1.2,-ray,1.2)
edges=[];misses=0
for c in range(columns):
    phi=2*math.pi*c/columns;last=.1;bad=0
    for theta in np.linspace(.10,2.50,80):
        p,n,idx,d=cast(phi,float(theta))
        good=p is not None and hair_at(p,sample_color(p,idx))
        if good:last=float(theta);bad=0
        else:bad+=1
        if bad>=3 and theta>.45:break
    edges.append(max(.45,last-.018))
original_edges=list(edges)
for _ in range(2):edges=[min(original_edges[c],(edges[(c-1)%columns]+2*edges[c]+edges[(c+1)%columns])/4) for c in range(columns)]
diagnostic={'image':tex.name,'source_bounds':[[min(p[k] for p in coords),max(p[k] for p in coords)] for k in range(3)],'boundary_angles_minmax':[min(edges),max(edges)],'samples':[]}
for theta in [.1,.4,.8,1.2,1.6]:
    p,n,idx,d=cast(-math.pi/2,theta)
    diagnostic['samples'].append({'theta':theta,'p':list(p) if p else None,'color':sample_color(p,idx).tolist() if p else None})
(OUT/'ray_diagnostic.json').write_text(json.dumps(diagnostic,indent=2))
if max(edges)<.6:raise RuntimeError('Hair boundary sampling is degenerate; inspect ray_diagnostic.json before rendering')

verts=[];colors=[];faces=[]
for r in range(rows+1):
    t=max(.002,r/rows)
    for c in range(columns):
        phi=2*math.pi*c/columns;p,n,idx,d=cast(phi,t*edges[c])
        if p is None:
            misses+=1;p=center+direction(phi,t*edges[c])*.28;col=np.array((.12,.075,.055))
        else:col=sample_color(p,idx)
        # Limit the upper duplicated source bun; a single low bun is its own module.
        if p.y>.245 and p.z>.04:p.y=.245
        verts.append((p.x*.83,p.y*.85-.15,p.z*.86+.02));colors.append(col)
for r in range(rows):
    for c in range(columns):
        a=r*columns+c;b=r*columns+(c+1)%columns;faces.append((a,a+columns,b+columns,b))
top_index=len(verts);verts.append(tuple(np.mean(verts[:columns],axis=0)));colors.append(np.mean(colors[:columns],axis=0))
for c in range(columns):faces.append((top_index,c,(c+1)%columns))
mesh=bpy.data.meshes.new('Hair_Retopology_QuadGrid');mesh.from_pydata(verts,[],faces);mesh.update()
hair=bpy.data.objects.new('Viktoria_HairCap_Retopology_CANDIDATE',mesh);bpy.context.collection.objects.link(hair)
attr=mesh.color_attributes.new(name='SourceHairColor',type='FLOAT_COLOR',domain='POINT')
for i,col in enumerate(colors):
    linear=np.where(col<=.04045,col/12.92,((col+.055)/1.055)**2.4);attr.data[i].color=(*linear,1)
mat=bpy.data.materials.new('Hair_SourceColor_Matte');mat.use_nodes=True
mat.use_backface_culling=True
bs=mat.node_tree.nodes.get('Principled BSDF');bs.inputs['Roughness'].default_value=.63;bs.inputs['Specular IOR Level'].default_value=.20
node=mat.node_tree.nodes.new('ShaderNodeVertexColor');node.layer_name='SourceHairColor';mat.node_tree.links.new(node.outputs['Color'],bs.inputs['Base Color']);mesh.materials.append(mat)
for f in mesh.polygons:f.use_smooth=True

# Fit only the scalp, leaving the existing clean face modules untouched.
before=set(bpy.context.scene.objects);bpy.ops.import_scene.gltf(filepath=str(BASE/'modules/head_skin.glb'))
head=next(o for o in bpy.context.scene.objects if o not in before and o.type=='MESH')
head_bvh=BVHTree.FromObject(head,bpy.context.evaluated_depsgraph_get());target_center=Vector((0,-.15,.20));pushed=0
for v in mesh.vertices:
    ray=v.co-target_center;p,n,idx,d=head_bvh.ray_cast(target_center,ray.normalized(),1.5)
    if p is not None and ray.length<d+.007:v.co=p+n.normalized()*.007;pushed+=1
# One low bun, separate mesh and common coordinate system for future replacement.
bpy.ops.mesh.primitive_uv_sphere_add(segments=48,ring_count=24,location=(0,.145,-.035))
bun=bpy.context.object;bun.name='Viktoria_LowBun_CANDIDATE';bun.scale=(.112,.067,.088)
bpy.ops.object.transform_apply(location=False,rotation=False,scale=True)
bun_mat=bpy.data.materials.new('LowBun_Chestnut');bun_mat.use_nodes=True;bun_bs=bun_mat.node_tree.nodes.get('Principled BSDF');bun_bs.inputs['Base Color'].default_value=(.028,.012,.008,1);bun_bs.inputs['Roughness'].default_value=.63;bun.data.materials.append(bun_mat)
for v in bun.data.vertices:
    phi=math.atan2(v.co.z,v.co.x);amp=1+.025*math.cos(phi*11+v.co.y*18);v.co.x*=amp;v.co.z*=amp
for f in bun.data.polygons:f.use_smooth=True

def export_part(obj,path):
    bpy.ops.object.select_all(action='DESELECT');obj.select_set(True);bpy.ops.export_scene.gltf(filepath=str(path),export_format='GLB',use_selection=True,export_animations=False)
export_part(hair,OUT/'hair_cap_retopology_candidate.glb');export_part(bun,OUT/'hair_low_bun_candidate.glb')
bpy.ops.object.select_all(action='DESELECT');hair.select_set(True);bun.select_set(True)
bpy.ops.export_scene.gltf(filepath=str(OUT/'hair_assembled_candidate.glb'),export_format='GLB',use_selection=True,export_animations=False)
# Preview assembly is geometry-only. The root agent must render and visually judge it.
for o in (src,source_hair):bpy.data.objects.remove(o,do_unlink=True)
for name in ['mouth_inner','eyes','brows']:bpy.ops.import_scene.gltf(filepath=str(BASE/'modules'/(name+'.glb')))
bpy.ops.object.select_all(action='SELECT');bpy.ops.wm.save_as_mainfile(filepath=str(OUT/'portrait_candidate.blend'))
bpy.ops.export_scene.gltf(filepath=str(OUT/'portrait_candidate.glb'),export_format='GLB',use_selection=True,export_animations=False)
bm=bmesh.new();bm.from_mesh(mesh)
topology={'vertices':len(bm.verts),'quads':sum(len(f.verts)==4 for f in bm.faces),'triangles':sum(len(f.verts)==3 for f in bm.faces),'boundary_edges':sum(e.is_boundary for e in bm.edges),'loose_vertices':sum(not v.link_faces for v in bm.verts),'nonmanifold_internal_edges':sum(not e.is_manifold and not e.is_boundary for e in bm.edges),'zero_area_faces':sum(f.calc_area()<1e-12 for f in bm.faces)};bm.free()
report={'status':'UNREVIEWED_CPU_GEOMETRY_ONLY','renders_run':0,'gpu_used':False,'threads':2,'source':str(SOURCE),'source_sha256':hashlib.sha256(SOURCE.read_bytes()).hexdigest(),'head_source_sha256':hashlib.sha256((BASE/'modules/head_skin.glb').read_bytes()).hexdigest(),'hair_source_faces':len(hair_faces),'retopo_topology':topology,'ray_misses':misses,'scalp_vertices_pushed_out':pushed,'boundary_angles_minmax':[min(edges),max(edges)],'limitations':['Needs visual portrait/profile review','Fine source hair texture reduced to vertex color','Retopology upper-bun clamp needs visual silhouette review','Bun is separate replacement candidate','No costume, rig or Unity changes','Third-party Hair01 excluded because embedded license conflicts with catalog']}
(OUT/'cpu_geometry_report.json').write_text(json.dumps(report,indent=2),encoding='utf-8')
print('CPU_GEOMETRY_COMPLETE',json.dumps(report))
