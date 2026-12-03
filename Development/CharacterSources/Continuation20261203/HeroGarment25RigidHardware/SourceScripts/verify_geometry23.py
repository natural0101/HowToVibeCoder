"""CPU source structure, sewn seam and neck normal audit; no rendering."""
from pathlib import Path
import bpy,json,collections,math
from mathutils import Vector
O=Path(__file__).parent
bpy.ops.wm.open_mainfile(filepath=str(O/'review_r7/Hero_Garment23_Neutral.blend'))
modules=[o for o in bpy.data.objects if o.type=='MESH' and o.name.startswith('MODULE_')]
rig=bpy.data.objects['Armature'];rows={};seams=collections.defaultdict(list)
for ob in modules:
    me=ob.data;me.calc_loop_triangles()
    tiny=[t.index for t in me.loop_triangles if t.area<1e-12]
    flipped=[]
    old=me.attributes.get('RepairOriginalNormal')
    for face in me.polygons:
        if old:
            oldn=sum((old.data[i].vector for i in face.loop_indices),Vector()).normalized()
            if oldn.length>.5 and face.normal.dot(oldn)<-.1:flipped.append(face.index)
    rows[ob.name]={'vertices':len(me.vertices),'triangles':len(me.loop_triangles),'zeroAreaTriangles':tiny,'facesAgainstOriginalNormal':flipped,
        'invalidUV':sum(not all(math.isfinite(x) for x in uv.uv) for layer in me.uv_layers for uv in layer.data)}
    attr=me.attributes.get('SewnSourceVertex')
    if attr:
        for v in me.vertices:
            weights={ob.vertex_groups[g.group].name:round(g.weight,8) for g in v.groups}
            seams[attr.data[v.index].value].append((ob.name,v.co.copy(),weights))
shared=[items for items in seams.values() if len(set(i[0] for i in items))>1]
max_gap=max(((a[1]-b[1]).length for items in shared for a in items for b in items),default=0)
weight_mismatch=sum(any(a[2]!=items[0][2] for a in items) for items in shared)
head=bpy.data.objects['MODULE_Head'];me=head.data;skin=collections.defaultdict(list)
for face in me.polygons:
    mat=me.materials[face.material_index].name
    if mat.startswith('Mat_Hero_Skin'):
        for li in face.loop_indices:skin[me.loops[li].vertex_index].append((mat,me.corner_normals[li].vector.copy()))
neck_ring=[items for items in skin.values() if len(set(i[0] for i in items))>1]
min_dot=min(a[1].dot(b[1]) for items in neck_ring for a in items for b in items)
neck=[f for f in me.polygons if me.materials[f.material_index].name.startswith('Mat_Hero_Skin_Neck')]
report={'moduleCount':len(modules),'boneCount':len(rig.data.bones),'totalTriangles':sum(r['triangles'] for r in rows.values()),
 'sharedClothSources':len(shared),'maximumSeamGap':max_gap,'seamWeightMismatches':weight_mismatch,
 'neckRingVertices':len(neck_ring),'neckRingMinNormalDot':min_dot,
 'neckFaces':len(neck),'neckSideFacesInward':sum(f.normal.dot(Vector((f.center.x,f.center.y-.025,0)))<0 for f in neck if abs(f.normal.z)<.95),
 'modules':rows}
(O/'v23_geometry_audit.json').write_text(json.dumps(report,indent=2))
print(json.dumps({k:v for k,v in report.items() if k!='modules'}))
print(json.dumps({n:{k:len(v) if isinstance(v,list) else v for k,v in r.items()} for n,r in rows.items() if r['zeroAreaTriangles'] or r['facesAgainstOriginalNormal'] or r['invalidUV']}))
assert len(modules)==33 and len(rig.data.bones)==49
assert max_gap==0 and weight_mismatch==0 and min_dot>.999
assert not any(r['zeroAreaTriangles'] or r['invalidUV'] for r in rows.values())
