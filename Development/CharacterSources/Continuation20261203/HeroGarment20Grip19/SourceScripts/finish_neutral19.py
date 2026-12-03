"""Fix sewn-face orientation and continue the head's color onto its neck UVs."""
from pathlib import Path
import bpy,bmesh,json,collections,math
from mathutils import Vector
O=Path(__file__).parent
bpy.ops.wm.open_mainfile(filepath=str(O/'Hero_Garment18_Neutral.blend'))
names=['MODULE_ShirtTorso','MODULE_ShirtSleeve_L','MODULE_ShirtSleeve_R','MODULE_ShirtCuff_L','MODULE_ShirtCuff_R']
edges=collections.defaultdict(list);faces={}
for name in names:
    me=bpy.data.objects[name].data;ids=me.attributes['SewnSourceVertex'].data
    for face in me.polygons:
        key=(name,face.index);faces[key]=face
        for i in range(len(face.vertices)):
            a,b=[ids[j].value for j in [face.vertices[i],face.vertices[(i+1)%len(face.vertices)]]]
            edges[tuple(sorted((a,b)))].append((key,a,b))
neighbors=collections.defaultdict(list)
for refs in edges.values():
    assert len(refs)<=2
    if len(refs)==2:
        (a,ia,ja),(b,ib,jb)=refs;same=(ia,ja)==(ib,jb);neighbors[a].append((b,same));neighbors[b].append((a,same))
orientation={}
while len(orientation)<len(faces):
    anchor=next(k for k in faces if k not in orientation)
    orientation[anchor]=False;queue=[anchor]
    while queue:
        key=queue.pop()
        for nxt,same in neighbors[key]:
            wanted=orientation[key]^same
            if nxt in orientation:assert orientation[nxt]==wanted
            else:orientation[nxt]=wanted;queue.append(nxt)
flips={}
for name in names:
    me=bpy.data.objects[name].data;changed=[index for (part,index),flip in orientation.items() if part==name and flip]
    if changed:
        bm=bmesh.new();bm.from_mesh(me);bm.faces.ensure_lookup_table()
        bmesh.ops.reverse_faces(bm,faces=[bm.faces[i] for i in changed]);bm.to_mesh(me);bm.free();me.update()
    flips[name]=len(changed)
canonical={}
for name in names:
    me=bpy.data.objects[name].data;ids=me.attributes['SewnSourceVertex'].data
    for vertex in me.vertices:
        key=ids[vertex.index].value
        if key not in canonical:canonical[key]=vertex.co.copy()
        else:vertex.co=canonical[key]
    me.update()
smooth=collections.defaultdict(lambda:Vector())
for name in names:
    me=bpy.data.objects[name].data;ids=me.attributes['SewnSourceVertex'].data
    for face in me.polygons:
        for vi in face.vertices:smooth[ids[vi].value]+=face.normal*face.area
for name in names:
    me=bpy.data.objects[name].data;ids=me.attributes['SewnSourceVertex'].data
    me.normals_split_custom_set([smooth[ids[loop.vertex_index].value].normalized() for loop in me.loops])
head=bpy.data.objects['MODULE_Head'];me=head.data
neck_index=next(i for i,m in enumerate(me.materials) if m.name.startswith('Mat_Hero_Skin_Neck'))
skin_index=next(i for i,m in enumerate(me.materials) if m.name.startswith('Mat_Hero_Skin.') and not m.name.startswith('Mat_Hero_Skin_Neck'))
neck_vertices={i for f in me.polygons if f.material_index==neck_index for i in f.vertices}
skin_uv={}
for face in me.polygons:
    if face.material_index==skin_index:
        for li in face.loop_indices:
            i=me.loops[li].vertex_index
            if i in neck_vertices:skin_uv.setdefault(i,me.uv_layers.active.data[li].uv.copy())
assert len(skin_uv)==220
ring=list(skin_uv);center=sum((me.vertices[i].co for i in ring),Vector())/len(ring)
def radial(p):return Vector((p.x-center.x,p.y-center.y,0)).normalized()
radials={i:radial(me.vertices[i].co) for i in ring}
neck_material=me.materials[skin_index].copy();neck_material.name='Mat_Hero_Skin_Neck_Continuous'
bsdf=next(n for n in neck_material.node_tree.nodes if n.type=='BSDF_PRINCIPLED')
for link in list(bsdf.inputs['Normal'].links):neck_material.node_tree.links.remove(link)
me.materials[neck_index]=neck_material
for face in me.polygons:
    if face.material_index!=neck_index:continue
    for li in face.loop_indices:
        vi=me.loops[li].vertex_index
        source=vi if vi in skin_uv else max(ring,key=lambda i:radials[i].dot(radial(me.vertices[vi].co)))
        me.uv_layers.active.data[li].uv=skin_uv[source]
# Tailoring cloth follows the forearm, while wrist rotation belongs to the hand.
# The old outer jacket hem had up to ~50% hand influence, twisting across the
# shirt cuff. Preserve its geometry and move only that influence to forearm.
jacket_reweighted={}
for side,prefix in [('L','Left'),('R','Right')]:
    ob=bpy.data.objects['MODULE_JacketSleeve_'+side];changed=0
    for vertex in ob.data.vertices:
        w={ob.vertex_groups[g.group].name:g.weight for g in vertex.groups}
        hand=w.pop(prefix+'Hand',0)
        if hand:
            w[prefix+'LowerArm']=w.get(prefix+'LowerArm',0)+hand
            for group in list(vertex.groups):ob.vertex_groups[group.group].remove([vertex.index])
            for name,value in w.items():ob.vertex_groups[name].add([vertex.index],value,'REPLACE')
            changed+=1
    jacket_reweighted[side]=changed
bpy.ops.wm.save_as_mainfile(filepath=str(O/'Hero_Garment19_Neutral.blend'))
report={'sewnFacesReoriented':flips,'neckSharedColorBoundaryVertices':len(skin_uv),'neckUsesHeadDiffuseGraph':True,'headGeometryAndSkinUVPreserved':True,'neckNormalMapDisabledOnUVContinuation':True,'jacketWristWeightsTransferredToForearm':jacket_reweighted,'jacketGeometryPreserved':True,'rootFreshVisualRequired':True}
(O/'neutral19_finish_receipt.json').write_text(json.dumps(report,indent=2));print(json.dumps(report))
