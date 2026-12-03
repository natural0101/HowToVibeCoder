"""CPU-only source repair: coherent inner-cloth fit and reversed neck winding."""
from pathlib import Path
import bpy,bmesh,json,collections,hashlib,struct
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
def armhole(p):return .10<abs(p.x)<.255 and 1.20<p.z<1.425 and -.13<p.y<.16
for name in names:
    ob=bpy.data.objects[name];me=ob.data
    attr=me.attributes.new('RepairOriginalNormal','FLOAT_VECTOR','CORNER')
    for row,normal in zip(attr.data,me.corner_normals):row.vector=normal.vector
    old_count=len(me.vertices);bm=bmesh.new();bm.from_mesh(me)
    edges=[e for e in bm.edges if armhole(e.verts[0].co) and armhole(e.verts[1].co)]
    if edges:bmesh.ops.subdivide_edges(bm,edges=edges,cuts=3,use_grid_fill=True,smooth=0)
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
seams={}
for side in ['L','R']:
    sleeve=bpy.data.objects['MODULE_JacketSleeve_'+side];body=bpy.data.objects['MODULE_JacketBody']
    counts=collections.Counter(tuple(sorted((p.vertices[i],p.vertices[(i+1)%len(p.vertices)]))) for p in sleeve.data.polygons for i in range(len(p.vertices)))
    edges=[e for e,num in counts.items() if num==1 and all(1.20<sleeve.data.vertices[i].co.z<1.335 for i in e)]
    normal_field=collections.defaultdict(lambda:Vector((0,0,0)))
    for shell in [body,sleeve]:
        for face in shell.data.polygons:
            for vi in face.vertices:
                key=tuple(round(x,6) for x in shell.data.vertices[vi].co)
                normal_field[key]+=face.normal*face.area
    rows=[]
    for i,j in edges:
        a=sleeve.data.vertices[i].co.copy();b=sleeve.data.vertices[j].co.copy()
        na=normal_field[tuple(round(x,6) for x in a)].normalized();nb=normal_field[tuple(round(x,6) for x in b)].normalized()
        wa={sleeve.vertex_groups[g.group].name:g.weight for g in sleeve.data.vertices[i].groups}
        wb={sleeve.vertex_groups[g.group].name:g.weight for g in sleeve.data.vertices[j].groups}
        rows.append((a,b,na,nb,wa,wb))
    seams[side]=rows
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
    candidates=[]
    for name in ['MODULE_JacketBody','MODULE_JacketSleeve_'+('L' if p.x>0 else 'R')]:
        tree,vs,tris,skin=surfaces[name];q,n,fi,d=tree.find_nearest(p)
        if q is not None:candidates.append((d,name,q,n,fi))
    d,name,q,n,fi=min(candidates,key=lambda x:x[0])
    if d>.045:continue
    signed=(p-q).dot(n)
    target=p.copy() if signed<-.006 else q-n*.006
    # Fit the undersleeve to the continuous common armhole seam. Projection to
    # either separate wall jumps across the medial axis of the concave joint.
    seam_weights=None
    if .125<abs(p.x)<.235 and 1.20<p.z<1.35:
        options=[]
        for a,b,na,nb,wa,wb in seams['L' if p.x>0 else 'R']:
            t=max(0,min(1,(p-a).dot(b-a)/(b-a).length_squared));joint=a.lerp(b,t);normal=na.lerp(nb,t).normalized()
            options.append(((joint-p).length,joint,normal,wa,wb,t))
        distance,joint,normal,wa,wb,t=min(options,key=lambda row:row[0])
        penetration=(p-joint).dot(normal)+.012
        if distance<.055 and penetration>0 and penetration<.05:
            target=p-normal*penetration
            blended={bone:wa.get(bone,0)*(1-t)+wb.get(bone,0)*t for bone in set(wa)|set(wb)}
            best=sorted(blended.items(),key=lambda x:-x[1])[:4];total=sum(w for _,w in best)
            seam_weights={bone:w/total for bone,w in best if w>1e-8}
    if (target-p).length>.05:raise RuntimeError(('Excessive cloth correction',ob.name,source_id,(target-p).length))
    new_weights=seam_weights or sample_weights(surfaces[name],q,fi)
    old_weights={ob.vertex_groups[g.group].name:g.weight for g in vertex.groups}
    for part,v in linked:
        v.co=target
        for g in list(v.groups):part.vertex_groups[g.group].remove([v.index])
        for bone,weight in new_weights.items():part.vertex_groups[bone].add([v.index],weight,'REPLACE')
    changes.append({'source':source_id,'before':list(p),'after':list(target),'shell':name,'signedBefore':signed,
        'distance':(target-p).length,'weightsBefore':old_weights,'weightsAfter':new_weights,'copies':len(linked)})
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
