"""CPU-only source repair: coherent inner-cloth fit and reversed neck winding."""
from pathlib import Path
import bpy,bmesh,json,collections,hashlib,struct,math
from mathutils import Vector,Matrix
from mathutils.bvhtree import BVHTree
O=Path(__file__).parent
bpy.ops.wm.open_mainfile(filepath=str(O.parent/'hero_fullshirt_v14/package/Hero_FullShirt14.blend'))
rig=bpy.data.objects['Armature'];rig.animation_data_clear()
for b in rig.pose.bones:b.matrix_basis=Matrix.Identity(4)
bpy.context.view_layer.update()
def signature(ob):
    h=hashlib.sha256()
    for v in ob.data.vertices:
        h.update(struct.pack('<3f',*v.co))
        for g in v.groups:h.update(struct.pack('<if',g.group,g.weight))
    for p in ob.data.polygons:h.update(str(tuple(p.vertices)).encode())
    for n in ob.data.corner_normals:h.update(struct.pack('<3f',*n.vector))
    return h.hexdigest()
names=['MODULE_ShirtTorso','MODULE_ShirtSleeve_L','MODULE_ShirtSleeve_R','MODULE_ShirtCuff_L','MODULE_ShirtCuff_R']
protected={o.name:signature(o) for o in bpy.data.objects if o.type=='MESH' and o.name not in names+['MODULE_Head']}
subdivisions={}
def armhole(p):return .10<abs(p.x)<.34 and 1.04<p.z<1.425 and -.13<p.y<.16
for name in names:
    ob=bpy.data.objects[name];me=ob.data
    attr=me.attributes.new('RepairOriginalNormal','FLOAT_VECTOR','CORNER')
    for row,normal in zip(attr.data,me.corner_normals):row.vector=normal.vector
    old_count=len(me.vertices);bm=bmesh.new();bm.from_mesh(me)
    edges=[e for e in bm.edges if armhole(e.verts[0].co) and armhole(e.verts[1].co)]
    if edges:bmesh.ops.subdivide_edges(bm,edges=edges,cuts=2,use_grid_fill=True,smooth=0)
    bm.to_mesh(me);bm.free();me.update()
    subdivisions[name]={'oldVertices':old_count,'newVertices':len(me.vertices),'selectedEdges':len(edges)}
# Re-key the subdivided sewn pattern globally, including both sides of every
# semantic boundary. Each matched coordinate is fitted once and copied exactly.
source_keys={}
for name in names:
    me=bpy.data.objects[name].data
    legacy=me.attributes.get('SewnSourceVertex')
    if legacy:legacy.name='V14SewnSourceVertex'
    attr=me.attributes.new('SewnSourceVertex','INT','POINT')
    for v in me.vertices:
        key=tuple(round(x,6) for x in v.co)
        if key not in source_keys:source_keys[key]=len(source_keys)
        attr.data[v.index].value=source_keys[key]
surfaces={}
for name in ['MODULE_JacketBody','MODULE_JacketSleeve_L','MODULE_JacketSleeve_R']:
    ob=bpy.data.objects[name];ob.data.calc_loop_triangles();tris=[tuple(t.vertices) for t in ob.data.loop_triangles]
    coords=[v.co.copy() for v in ob.data.vertices]
    weights=[{ob.vertex_groups[g.group].name:g.weight for g in v.groups} for v in ob.data.vertices]
    surfaces[name]=(BVHTree.FromPolygons(coords,tris,all_triangles=True),coords,tris,weights)
pattern=json.loads((O/'pattern_seams.json').read_text())
seams={}
for side in ['L','R']:
    sleeve=bpy.data.objects['MODULE_JacketSleeve_'+side]
    counts=collections.Counter(tuple(sorted((p.vertices[i],p.vertices[(i+1)%len(p.vertices)]))) for p in sleeve.data.polygons for i in range(len(p.vertices)))
    edges=[e for e,num in counts.items() if num==1 and all(sleeve.data.vertices[i].co.z>1.20 for i in e)]
    outer=[sleeve.data.vertices[i].co.copy() for i in sorted({i for edge in edges for i in edge})]
    weight_lookup={tuple(v.co):{sleeve.vertex_groups[g.group].name:g.weight for g in v.groups} for v in sleeve.data.vertices}
    inner=[Vector(p) for p in pattern[side]['points'].values()]
    oc=sum(outer,Vector())/len(outer);ic=sum(inner,Vector())/len(inner)
    angle=lambda p,c:math.atan2(p.z-c.z,p.y-c.y)
    outer=sorted(outer,key=lambda p:angle(p,oc));angles=[angle(p,oc) for p in outer]
    mapped=[]
    for p in sorted(inner,key=lambda p:angle(p,ic)):
        value=angle(p,ic)
        for i in range(len(outer)):
            low=angles[i];high=angles[(i+1)%len(outer)]+(math.tau if i==len(outer)-1 else 0)
            v=value+(math.tau if value<angles[0] else 0)
            if low<=v<=high:
                t=(v-low)/(high-low);q=outer[i].lerp(outer[(i+1)%len(outer)],t)
                radial=Vector((0,q.y-oc.y,q.z-oc.z)).normalized()
                q-=radial*(.009+.014*max(0,-radial.z)**2);q.x+=-.004 if side=='L' else .004
                wa=weight_lookup[tuple(outer[i])];wb=weight_lookup[tuple(outer[(i+1)%len(outer)])]
                weights={bone:wa.get(bone,0)*(1-t)+wb.get(bone,0)*t for bone in set(wa)|set(wb)}
                mapped.append((p,q,weights));break
    assert len(mapped)==40
    seams[side]=[(mapped[i][0],mapped[(i+1)%40][0],mapped[i][1],mapped[(i+1)%40][1],mapped[i][2],mapped[(i+1)%40][2]) for i in range(40)]
def sample_weights(surface,point,fi):
    tree,vs,tris,skin=surface;ids=tris[fi];a,b,c=[vs[i] for i in ids];u=b-a;v=c-a;w=point-a
    uu=u.dot(u);uv=u.dot(v);vv=v.dot(v);den=uu*vv-uv*uv
    b1=(vv*w.dot(u)-uv*w.dot(v))/den;b2=(uu*w.dot(v)-uv*w.dot(u))/den;result=collections.defaultdict(float)
    for i,k in zip(ids,[1-b1-b2,b1,b2]):
        for name,value in skin[i].items():result[name]+=max(0,k)*value
    selected=sorted(result.items(),key=lambda x:-x[1])[:4];total=sum(x[1] for x in selected)
    return {n:w/total for n,w in selected if w>1e-8}
refs=collections.defaultdict(list)
for name in names:
    ob=bpy.data.objects[name];attribute=ob.data.attributes['SewnSourceVertex']
    for v in ob.data.vertices:refs[attribute.data[v.index].value].append((ob,v))
attachment={tuple(round(x,6) for x in v.co) for v in bpy.data.objects['MODULE_ShirtCollar_Fabric'].data.vertices}
changes=[]
for source_id,linked in refs.items():
    ob,vertex=linked[0];p=vertex.co.copy()
    if 'Cuff' in ob.name or (abs(p.x)<.085 and p.y<.015) or tuple(round(x,6) for x in p) in attachment:continue
    # Map the actual sewn shirt armhole to the same jacket pattern boundary,
    # then smoothly transport neighboring cloth. No medial-axis snapping.
    options=[]
    for a,b,ta,tb,wa,wb in seams['L' if p.x>0 else 'R']:
        t=max(0,min(1,(p-a).dot(b-a)/(b-a).length_squared));joint=a.lerp(b,t)
        weights={bone:wa.get(bone,0)*(1-t)+wb.get(bone,0)*t for bone in set(wa)|set(wb)}
        options.append(((joint-p).length,joint,ta.lerp(tb,t),weights))
    distance,joint,mapped,seam_weights=min(options,key=lambda row:row[0])
    falloff=max(0,min(1,1-distance/.12));falloff=falloff*falloff*(3-2*falloff)
    target=p+(mapped-joint)*falloff
    part_names={part.name for part,_ in linked}
    shared_armhole='MODULE_ShirtTorso' in part_names and any('ShirtSleeve' in n for n in part_names)
    shell_name='MODULE_JacketBody' if 'MODULE_ShirtTorso' in part_names else 'MODULE_JacketSleeve_'+('L' if p.x>0 else 'R')
    candidates=[]
    for name in [shell_name]:
        tree,vs,tris,skin=surfaces[name];q,n,fi,d=tree.find_nearest(target)
        if q is not None:candidates.append((d,name,q,n,fi))
    d,name,q,n,fi=min(candidates,key=lambda x:x[0])
    if d>.065:continue
    signed=(target-q).dot(n)
    # Pose audit isolates two small clearance losses. Reserve smooth inner
    # cloth allowance around those fitted bind-space locations, never moving
    # the outer jacket or breaking the shared sewn boundary.
    allowance=.007
    patches=[('MODULE_ShirtSleeve_R',Vector((-.287,.014,1.162)),.045,.007)]
    for piece,center,radius,depth in patches:
        if piece not in part_names:continue
        strength=max(0,1-(target-center).length/radius)
        allowance+=depth*strength*strength*(3-2*strength)
    if not shared_armhole and signed>=-allowance:target=q-n*allowance
    # Concave lower armhole has two opposing nearby faces. A single nearest
    # normal points through the other wall. Seat this small patch bodyward
    # instead, including globally shared seam copies, with smooth falloff.
    if 'MODULE_ShirtTorso' in part_names:
        strength=max(0,1-(target-Vector((-.158,.065,1.265))).length/.065)
        target.x+=.018*strength*strength*(3-2*strength)
        strength=max(0,1-(target-Vector((.160,.043,1.273))).length/.070)
        target.x-=.012*strength*strength*(3-2*strength)
    if (target-p).length>.08:raise RuntimeError(('Pattern displacement',ob.name,source_id,(target-p).length))
    new_weights=sample_weights(surfaces[name],q,fi)
    strength=max(0,1-distance/.045);strength=strength*strength*(3-2*strength)
    if strength>0:
        mixed={bone:new_weights.get(bone,0)*(1-strength)+seam_weights.get(bone,0)*strength for bone in set(new_weights)|set(seam_weights)}
        best=sorted(mixed.items(),key=lambda x:-x[1])[:4];total=sum(w for _,w in best)
        new_weights={bone:w/total for bone,w in best if w>1e-8}
    old_weights={ob.vertex_groups[g.group].name:g.weight for g in vertex.groups}
    for part,v in linked:
        v.co=target
        for g in list(v.groups):part.vertex_groups[g.group].remove([v.index])
        for bone,weight in new_weights.items():part.vertex_groups[bone].add([v.index],weight,'REPLACE')
    changes.append({'source':source_id,'before':list(p),'after':list(target),'shell':name,'signedBefore':signed,
        'distance':(target-p).length,'weightsBefore':old_weights,'weightsAfter':new_weights,'copies':len(linked)})
# Fair the fitted sewn pattern as one continuous cloth graph. Nearest-surface
# fitting can collapse adjacent samples onto the same shell point; graph
# relaxation restores a nondegenerate local parameterization without deleting
# any faces. Cuffs, collar attachment and untouched front cloth stay fixed.
import numpy as np
points=np.array([list(refs[i][0][1].co) for i in range(len(refs))],dtype=np.float64)
edges=set()
for cloth_name in names:
    mesh=bpy.data.objects[cloth_name].data;ids=mesh.attributes['SewnSourceVertex'].data
    for edge in mesh.edges:
        ia,ib=[ids[v].value for v in edge.vertices]
        edges.add((ia,ib));edges.add((ib,ia))
edges=np.array(sorted(edges),dtype=np.int32);degree=np.bincount(edges[:,0],minlength=len(points))
mobile=np.zeros(len(points),dtype=bool)
for change in changes:mobile[change['source']]=True
for i,linked in refs.items():
    if any('Cuff' in ob.name for ob,v in linked):mobile[i]=False
for iteration in range(60):
    summed=np.zeros_like(points);np.add.at(summed,edges[:,0],points[edges[:,1]])
    average=summed/np.maximum(1,degree[:,None])
    points[mobile]+=.30*(average[mobile]-points[mobile])
for i,linked in refs.items():
    for ob,v in linked:v.co=points[i]
for change in changes:
    change['after']=points[change['source']].tolist()
    change['distance']=(Vector(change['before'])-Vector(change['after'])).length
for name in names:bpy.data.objects[name].data.update()
changed_ids={c['source'] for c in changes if c['distance']>1e-7}
smooth_cloth=collections.defaultdict(lambda:Vector((0,0,0)))
for name in names:
    me=bpy.data.objects[name].data;ids=me.attributes['SewnSourceVertex'].data
    for face in me.polygons:
        for vi in face.vertices:smooth_cloth[ids[vi].value]+=face.normal*face.area
for name in names:
    me=bpy.data.objects[name].data;ids=me.attributes['SewnSourceVertex'].data;old=me.attributes['RepairOriginalNormal'].data
    normals=[]
    for loop in me.loops:
        key=ids[loop.vertex_index].value
        normals.append(smooth_cloth[key].normalized() if key in changed_ids or armhole(me.vertices[loop.vertex_index].co) else old[loop.index].vector.normalized())
    me.normals_split_custom_set(normals)

# The old neck extension was wound inward. Reverse only its faces, preserving
# vertex coordinates, UVs and weights, then join its shading to the shared ring.
head=bpy.data.objects['MODULE_Head'];me=head.data
old_positions=[v.co.copy() for v in me.vertices]
old_weights=[[(g.group,g.weight) for g in v.groups] for v in me.vertices]
old_faces=[tuple(p.vertices) for p in me.polygons]
old_uv=[{me.loops[li].vertex_index:me.uv_layers.active.data[li].uv.copy() for li in p.loop_indices} for p in me.polygons]
old_normals=[{me.loops[li].vertex_index:me.corner_normals[li].vector.copy() for li in p.loop_indices} for p in me.polygons]
neck_index=next(i for i,m in enumerate(me.materials) if m.name.startswith('Mat_Hero_Skin_Neck'))
skin_indices={i for i,m in enumerate(me.materials) if m.name.startswith('Mat_Hero_Skin')}
neck_faces={p.index for p in me.polygons if p.material_index==neck_index}
bm=bmesh.new();bm.from_mesh(me);bm.faces.ensure_lookup_table()
bmesh.ops.reverse_faces(bm,faces=[bm.faces[i] for i in neck_faces]);bm.to_mesh(me);bm.free();me.update()
vertex_mats=collections.defaultdict(set);smooth=collections.defaultdict(lambda:Vector((0,0,0)))
for face in me.polygons:
    if face.material_index not in skin_indices:continue
    for vi in face.vertices:
        vertex_mats[vi].add(face.material_index);smooth[vi]+=face.normal*face.area
seam={vi for vi,mats in vertex_mats.items() if neck_index in mats and len(mats)>1}
normals=[]
for face in me.polygons:
    assert set(face.vertices)==set(old_faces[face.index])
    for li in face.loop_indices:
        vi=me.loops[li].vertex_index
        assert (me.uv_layers.active.data[li].uv-old_uv[face.index][vi]).length<1e-7
        if face.material_index==neck_index or (vi in seam and face.material_index in skin_indices):n=smooth[vi].normalized()
        else:n=old_normals[face.index][vi]
        normals.append(n)
me.normals_split_custom_set(normals)
assert all((v.co-p).length==0 for v,p in zip(me.vertices,old_positions))
assert old_weights==[[(g.group,g.weight) for g in v.groups] for v in me.vertices]
assert all(signature(bpy.data.objects[name])==s for name,s in protected.items())
assert len([o for o in bpy.data.objects if o.type=='MESH' and o.name.startswith('MODULE_')])==33
for source_id,linked in refs.items():
    assert all((v.co-linked[0][1].co).length==0 for ob,v in linked)
bpy.context.view_layer.update()
bpy.ops.wm.save_as_mainfile(filepath=str(O/'Hero_Garment17_Neutral.blend'))
report={'status':'CPU_FIT_CANDIDATE_SWEEP_AND_ROOT_VISUAL_PENDING','changedShirtSourceVertices':len(changes),
    'movedVertices':sum(c['distance']>1e-7 for c in changes),'maxMove':max(c['distance'] for c in changes),
    'neckFacesReversed':len(neck_faces),'neckSeamVertices':len(seam),'headCoordinatesWeightsUVUnchanged':True,
    'protectedMeshes':protected,'subdivisions':subdivisions,'changes':changes,'moduleCount':33,'bones':49}
(O/'fit_receipt.json').write_text(json.dumps(report,indent=2))
print(json.dumps({k:v for k,v in report.items() if k not in ['protectedMeshes','changes']}))
