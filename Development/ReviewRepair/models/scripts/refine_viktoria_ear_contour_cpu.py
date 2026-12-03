"""V3: restore temple/nape coverage and make only an anatomical pinna notch. No rendering."""
import bpy,bmesh,json,math,hashlib
import numpy as np
from pathlib import Path
from mathutils import Vector
from mathutils.bvhtree import BVHTree
ROOT=Path(__file__).parents[1];V1=ROOT/'candidates/viktoria_modular_cpu_20261203';V2=ROOT/'candidates/viktoria_modular_cpu_v2_20261203';OUT=ROOT/'candidates/viktoria_modular_cpu_v3_20261203';OUT.mkdir(exist_ok=True)
bpy.ops.wm.open_mainfile(filepath=str(V2/'portrait_candidate.blend'))
head=next(o for o in bpy.context.scene.objects if o.name.startswith('viktoria_HeadSkin'))
hair=next(o for o in bpy.context.scene.objects if o.name.startswith('Viktoria_HairCap'))
def vertex_hash(obj):return hashlib.sha256(np.asarray([v.co[:] for v in obj.data.vertices],dtype=np.float32).tobytes()).hexdigest()
preserved={o.name:vertex_hash(o) for o in bpy.context.scene.objects if o.type=='MESH' and o!=hair}
with bpy.data.libraries.load(str(V1/'portrait_candidate.blend'),link=False) as (available,loaded):loaded.objects=[next(n for n in available.objects if n.startswith('Viktoria_HairCap'))]
source=loaded.objects[0];original=[v.co.copy() for v in source.data.vertices];original_colors=[d.color[:] for d in source.data.color_attributes['SourceHairColor'].data]
cols=128;rows=48;margin=.008;center=Vector((0,-.15,.20));head_bvh=BVHTree.FromObject(head,bpy.context.evaluated_depsgraph_get())
def smooth(a,b,x):
    t=max(0,min(1,(x-a)/(b-a)));return t*t*(3-2*t)
def hull(points):
    points=sorted(set(points))
    def cross(a,b,c):return (b[0]-a[0])*(c[1]-a[1])-(b[1]-a[1])*(c[0]-a[0])
    low=[]
    for p in points:
        while len(low)>=2 and cross(low[-2],low[-1],p)<=0:low.pop()
        low.append(p)
    high=[]
    for p in reversed(points):
        while len(high)>=2 and cross(high[-2],high[-1],p)<=0:high.pop()
        high.append(p)
    return low[:-1]+high[:-1]
contours={}
for sign in [-1,1]:
    # x > .210 isolates the pinna beyond the cranial surface; measured against the actual head.
    pts=[(float(v.co.y),float(v.co.z)) for v in head.data.vertices if v.co.x*sign>.210 and -.03<v.co.z<.145]
    poly=np.asarray(hull(pts));nxt=np.roll(poly,-1,axis=0);segments=nxt-poly
    contours[sign]={'points':poly,'segments':segments,'length2':np.sum(segments*segments,axis=1),'min':poly.min(axis=0),'max':poly.max(axis=0)}
def in_keepout(p):
    if abs(p.x)<.17:return False
    contour=contours[1 if p.x>=0 else -1];q=np.asarray((p.y,p.z))
    if (q<contour['min']-margin).any() or (q>contour['max']+margin).any():return False
    rel=q-contour['points'];seg=contour['segments']
    crosses=seg[:,0]*rel[:,1]-seg[:,1]*rel[:,0]
    if (crosses>=-1e-10).all():return True
    t=np.clip(np.sum(rel*seg,axis=1)/contour['length2'],0,1)
    distances=np.linalg.norm(rel-seg*t[:,None],axis=1)
    return bool(distances.min()<margin)
def seat(point):
    ray=(point-center).normalized();p,n,ix,d=head_bvh.ray_cast(center+ray*1.5,-ray,1.5)
    if p is None:return point.copy(),ray
    return p+n.normalized()*.0025,n.normalized()
def point_at(c,sample):
    index=min(rows-1,int(sample));f=sample-index
    return original[index*cols+c].lerp(original[(index+1)*cols+c],f)
def would_cross(c,sample):
    p=point_at(c,sample)
    if in_keepout(p):return True
    if abs(p.x)>.16 and -.20<p.y<-.04 and -.04<p.z<.17:
        fitted,n=seat(p)
        return in_keepout(fitted)
    return False
cuts=[float(rows)]*cols;raw_cut_columns=[]
for c in range(cols):
    previous=0.0
    for sample in np.linspace(.25,rows,192):
        if would_cross(c,float(sample)):
            low=previous;high=float(sample)
            for _ in range(16):
                mid=(low+high)/2
                if would_cross(c,mid):high=mid
                else:low=mid
            cuts[c]=max(0,low-.04);raw_cut_columns.append(c);break
        previous=float(sample)
# A single neighboring column softens each transition. This can only increase clearance.
raw_cuts=list(cuts)
cuts=[min(raw_cuts[c],(raw_cuts[(c-1)%cols]+2*raw_cuts[c]+raw_cuts[(c+1)%cols])/4) for c in range(cols)]
verts=[p.copy() for p in original];colors=list(original_colors);edge_normals=[];boundaries=[]
for c in range(cols):
    for r in range(rows+1):
        sample=cuts[c]*r/rows;i=min(rows-1,int(sample));f=sample-i;p=point_at(c,sample)
        color=np.asarray(original_colors[i*cols+c])*(1-f)+np.asarray(original_colors[(i+1)*cols+c])*f
        if r>=rows-6:
            fitted,n=seat(p);p=p.lerp(fitted,smooth(rows-6,rows,r))
        verts[r*cols+c]=p;colors[r*cols+c]=tuple(color)
    fitted,n=seat(verts[rows*cols+c]);edge_normals.append(n)
    boundaries.append({'column':c,'original_edge':list(original[rows*cols+c]),'new_edge':list(verts[rows*cols+c]),'cut_row':cuts[c]})
faces=[tuple(p.vertices) for p in source.data.polygons];inner_start=len(verts)
for c in range(cols):verts.append(verts[rows*cols+c]-edge_normals[c]*.005);colors.append(colors[rows*cols+c])
for c in range(cols):
    nxt=(c+1)%cols;faces.append((rows*cols+c,rows*cols+nxt,inner_start+nxt,inner_start+c))
mesh=bpy.data.meshes.new('Hair_AnatomicalPinnaContour_V3');mesh.from_pydata(verts,[],faces);mesh.update()
for mat in hair.data.materials:mesh.materials.append(mat)
attribute=mesh.color_attributes.new(name='SourceHairColor',type='FLOAT_COLOR',domain='POINT')
for i,col in enumerate(colors):attribute.data[i].color=col
hair.data=mesh
for f in mesh.polygons:f.use_smooth=True
bpy.data.objects.remove(source,do_unlink=True)
after={o.name:vertex_hash(o) for o in bpy.context.scene.objects if o.type=='MESH' and o!=hair}
assert after==preserved,'A non-hair module changed'
outer_conflicts=[v.index for v in mesh.vertices[:inner_start] if in_keepout(v.co)]
edge_conflicts=[c for c in range(cols) if in_keepout(mesh.vertices[rows*cols+c].co)]
bm=bmesh.new();bm.from_mesh(mesh);topology={'vertices':len(bm.verts),'faces':len(bm.faces),'boundary_edges':sum(e.is_boundary for e in bm.edges),'loose_vertices':sum(not v.link_faces for v in bm.verts),'zero_area_faces':sum(f.calc_area()<1e-12 for f in bm.faces),'internal_nonmanifold_edges':sum(not e.is_manifold and not e.is_boundary for e in bm.edges)};bm.free()
ear_report=[]
for sign,contour in contours.items():
    changed=[row for row in boundaries if row['cut_row']<rows-.001 and row['new_edge'][0]*sign>0]
    y=[row['new_edge'][1] for row in changed];z=[row['new_edge'][2] for row in changed]
    ear_report.append({'side':sign,'pinna_y_bounds':contour['min'].tolist()[:1]+contour['max'].tolist()[:1],'pinna_width_y':float(contour['max'][0]-contour['min'][0]),'safety_margin':margin,'target_cut_width_y':float(contour['max'][0]-contour['min'][0]+2*margin),'changed_columns':len(changed),'actual_changed_edge_y_width':max(y)-min(y) if y else 0,'changed_edge_z_range':[min(z),max(z)] if z else [],'contour_yz':contour['points'].tolist()})
bpy.ops.object.select_all(action='DESELECT');hair.select_set(True);bpy.ops.export_scene.gltf(filepath=str(OUT/'hair_cap.glb'),export_format='GLB',use_selection=True,export_animations=False)
bpy.ops.object.select_all(action='SELECT');bpy.ops.wm.save_as_mainfile(filepath=str(OUT/'portrait_candidate.blend'));bpy.ops.export_scene.gltf(filepath=str(OUT/'portrait_candidate.glb'),export_format='GLB',use_selection=True,export_animations=False)
report={'status':'UNREVIEWED_CPU_ONLY','changed_only':'hair_cap','source_v1_hair':str(V1/'portrait_candidate.blend'),'source_v2_portrait':str(V2/'portrait_candidate.blend'),'preserved_module_hashes':preserved,'non_hair_modules_unchanged':True,'raw_cut_columns':raw_cut_columns,'ear_cuts':ear_report,'outer_keepout_vertex_conflicts':len(outer_conflicts),'edge_keepout_conflicts':edge_conflicts,'topology':topology,'renders':0,'bakes':0,'threads':2,'boundary_rows':boundaries}
(OUT/'ear_contour_report.json').write_text(json.dumps(report,indent=2));print('V3_CPU_COMPLETE',json.dumps({k:v for k,v in report.items() if k not in ['boundary_rows','preserved_module_hashes','ear_cuts']}));print('EAR_CUT_WIDTHS',json.dumps([{k:v for k,v in row.items() if k!='contour_yz'} for row in ear_report]))
