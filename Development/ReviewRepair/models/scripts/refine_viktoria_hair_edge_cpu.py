"""V4 final local contour pass: smooth two cusps, preserve notch width and other modules."""
import bpy,bmesh,json,hashlib,math
import numpy as np
from pathlib import Path
from mathutils import Vector
from mathutils.bvhtree import BVHTree
ROOT=Path(__file__).parents[1];SOURCE=ROOT/'candidates/viktoria_modular_cpu_v3_20261203';OUT=ROOT/'candidates/viktoria_modular_cpu_v4_20261203';OUT.mkdir(exist_ok=True)
bpy.ops.wm.open_mainfile(filepath=str(SOURCE/'portrait_candidate.blend'))
head=next(o for o in bpy.context.scene.objects if o.name.startswith('viktoria_HeadSkin'));hair=next(o for o in bpy.context.scene.objects if o.name.startswith('Viktoria_HairCap'))
def vertex_hash(obj):return hashlib.sha256(np.asarray([v.co[:] for v in obj.data.vertices],dtype=np.float32).tobytes()).hexdigest()
preserved={o.name:vertex_hash(o) for o in bpy.context.scene.objects if o.type=='MESH' and o!=hair}
original=[v.co.copy() for v in hair.data.vertices];cols=128;rows=48;inner_start=6273
head_bvh=BVHTree.FromObject(head,bpy.context.evaluated_depsgraph_get());v3_report=json.loads((SOURCE/'ear_contour_report.json').read_text())
contours={r['side']:np.asarray(r['contour_yz']) for r in v3_report['ear_cuts']};margin=.008
def in_keepout(p):
    poly=contours[1 if p.x>=0 else -1];q=np.asarray((p.y,p.z));segments=np.roll(poly,-1,axis=0)-poly;rel=q-poly
    crosses=segments[:,0]*rel[:,1]-segments[:,1]*rel[:,0]
    if (crosses>=-1e-10).all():return True
    t=np.clip(np.sum(rel*segments,axis=1)/np.sum(segments*segments,axis=1),0,1)
    return bool(np.linalg.norm(rel-segments*t[:,None],axis=1).min()<margin)
def smooth(a,b,x):
    t=max(0,min(1,(x-a)/(b-a)));return t*t*(3-2*t)
def curvature(points):
    p=np.asarray([[v.y,v.z] for v in points]);d=np.diff(p,axis=0);length=np.linalg.norm(d,axis=1)
    units=d/length[:,None];angle=np.degrees(np.arccos(np.clip(np.sum(units[:-1]*units[1:],axis=1),-1,1)))
    return {'max_turn_degrees':float(angle.max()),'rms_turn_degrees':float(np.sqrt(np.mean(angle*angle))),'total_turn_degrees':float(angle.sum()),'y_width':float(p[:,0].max()-p[:,0].min())}

arcs=[list(range(120,128))+list(range(0,7)),list(range(58,73))];changed=set();reports=[]
for arc in arcs:
    old=[original[rows*cols+c] for c in arc];z=np.asarray([p.z for p in old]);n=len(z)
    second=np.zeros((n-2,n))
    for i in range(n-2):second[i,i:i+3]=[1,-2,1]
    # Penalized curvature fit, with fixed endpoints: no extension of the ear cut.
    matrix=np.eye(n)+4.0*(second.T@second);rhs=z.copy()
    for endpoint in [0,n-1]:matrix[endpoint,:]=0;matrix[endpoint,endpoint]=1;rhs[endpoint]=z[endpoint]
    fitted=np.linalg.solve(matrix,rhs)
    for i,c in enumerate(arc):
        if i in [0,n-1]:continue
        edge=old[i].copy();edge.z=float(fitted[i]);sign=1 if edge.x>0 else -1
        if in_keepout(edge):
            low=edge.z;high=max(edge.z,.20)
            for _ in range(24):
                mid=(low+high)/2;probe=edge.copy();probe.z=mid
                if in_keepout(probe):low=mid
                else:high=mid
            edge.z=high+.0002
        # Side ray preserves Y and Z exactly, avoiding another angular/radial boundary kink.
        p,norm,index,distance=head_bvh.ray_cast(Vector((sign*.8,edge.y,edge.z)),Vector((-sign,0,0)),1.6)
        assert p is not None,'Missing skin underneath local edge'
        edge.x=p.x+sign*.0008
        delta=edge-old[i]
        for r in range(rows-6,rows+1):
            index=r*cols+c;hair.data.vertices[index].co=original[index]+delta*smooth(rows-6,rows,r);changed.add(index)
        inside=edge.copy();inside.x=p.x-sign*.004;hair.data.vertices[inner_start+c].co=inside;changed.add(inner_start+c)
    new=[hair.data.vertices[rows*cols+c].co.copy() for c in arc]
    reports.append({'columns':arc,'before':curvature(old),'after':curvature(new),'y_coordinates_unchanged':all(abs(a.y-b.y)<1e-8 for a,b in zip(old,new)),'z_delta_max':max(abs(a.z-b.z) for a,b in zip(old,new))})

hair.data.update()
unchanged_outside=all((v.co-original[v.index]).length<1e-8 for v in hair.data.vertices if v.index not in changed)
assert unchanged_outside,'Nonlocal hair silhouette changed'
after={o.name:vertex_hash(o) for o in bpy.context.scene.objects if o.type=='MESH' and o!=hair};assert after==preserved
assert all(r['after']['max_turn_degrees']<r['before']['max_turn_degrees'] for r in reports),'Curvature did not improve'
edge_conflicts=[c for arc in arcs for c in arc[1:-1] if in_keepout(hair.data.vertices[rows*cols+c].co)]
assert not edge_conflicts,'Ear clearance was reduced below the established margin'
bm=bmesh.new();bm.from_mesh(hair.data);topology={'vertices':len(bm.verts),'faces':len(bm.faces),'loose_vertices':sum(not v.link_faces for v in bm.verts),'zero_area_faces':sum(f.calc_area()<1e-12 for f in bm.faces),'internal_nonmanifold_edges':sum(not e.is_manifold and not e.is_boundary for e in bm.edges),'boundary_edges':sum(e.is_boundary for e in bm.edges)};bm.free()
bpy.ops.object.select_all(action='DESELECT');hair.select_set(True);bpy.ops.export_scene.gltf(filepath=str(OUT/'hair_cap.glb'),export_format='GLB',use_selection=True,export_animations=False)
bpy.ops.object.select_all(action='SELECT');bpy.ops.wm.save_as_mainfile(filepath=str(OUT/'portrait_candidate.blend'));bpy.ops.export_scene.gltf(filepath=str(OUT/'portrait_candidate.glb'),export_format='GLB',use_selection=True,export_animations=False)
report={'status':'UNREVIEWED_CPU_ONLY','changed_only':'local_hair_edge_last_six_rows','source_glb_sha256':hashlib.sha256((SOURCE/'portrait_candidate.glb').read_bytes()).hexdigest(),'ear_cut_width_unchanged':all(r['y_coordinates_unchanged'] for r in reports),'edge_curvature':reports,'skin_offset_outer':.0008,'skin_offset_inner':-.004,'changed_vertex_count':len(changed),'outside_patch_vertices_unchanged':unchanged_outside,'non_hair_modules_unchanged':True,'preserved_module_hashes':preserved,'ear_clearance_conflicts':edge_conflicts,'topology':topology,'renders':0,'bakes':0,'threads':2}
(OUT/'edge_curvature_report.json').write_text(json.dumps(report,indent=2));print('V4_CPU_COMPLETE',json.dumps({k:v for k,v in report.items() if k!='preserved_module_hashes'}))
