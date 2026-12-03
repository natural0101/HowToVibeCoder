"""Refit two diagnosed inner-shirt regions beneath the immutable jacket."""
from pathlib import Path
import bpy,json,hashlib,struct,collections
from mathutils import Vector
from mathutils.bvhtree import BVHTree
O=Path(__file__).parent
bpy.ops.wm.open_mainfile(filepath=str(O.parents[2]/'HeroFullShirt13/Sources/hero_fullshirt_v13/Hero_PhysicalCollar_Preview.blend'))
sc=bpy.context.scene;sc.frame_set(1)
shirt=bpy.data.objects['MODULE_ShirtBody_Sewn'];outer=bpy.data.objects['MODULE_JacketBody']
def digest(ob):
    h=hashlib.sha256()
    for row in ob.matrix_world:h.update(struct.pack('<4f',*row))
    for v in ob.data.vertices:
        h.update(struct.pack('<3f',*v.co))
        for g in v.groups:h.update(struct.pack('<if',g.group,g.weight))
    for p in ob.data.polygons:h.update(str(tuple(p.vertices)).encode())
    for n in ob.data.corner_normals:h.update(struct.pack('<3f',*n.vector))
    return h.hexdigest()
protected={o.name:digest(o) for o in bpy.data.objects if o.type=='MESH' and o!=shirt}
pose={b.name:[list(r) for r in b.matrix_basis] for b in bpy.data.objects['Armature'].pose.bones}
tris=[];vs=[];skin=[]
for surface in [outer,bpy.data.objects['MODULE_JacketSleeve_R']]:
    surface.data.calc_loop_triangles();offset=len(vs)
    tris.extend(tuple(offset+i for i in t.vertices) for t in surface.data.loop_triangles)
    vs.extend(v.co.copy() for v in surface.data.vertices)
    skin.extend({surface.vertex_groups[g.group].name:g.weight for g in v.groups} for v in surface.data.vertices)
tree=BVHTree.FromPolygons(vs,tris,all_triangles=True)
bodyTree=BVHTree.FromPolygons(vs,tris[:len(outer.data.loop_triangles)],all_triangles=True)
def weights(q,fi):
    ids=tris[fi];a,b,c=[vs[i] for i in ids];u=b-a;v=c-a;w=q-a;uu=u.dot(u);uv=u.dot(v);vv=v.dot(v);den=uu*vv-uv*uv
    b1=(vv*w.dot(u)-uv*w.dot(v))/den;b2=(uu*w.dot(v)-uv*w.dot(u))/den;out=collections.defaultdict(float)
    for i,k in zip(ids,[1-b1-b2,b1,b2]):
        for name,val in skin[i].items():out[name]+=max(0,k)*val
    best=sorted(out.items(),key=lambda x:-x[1])[:4];total=sum(x[1] for x in best)
    return {n:w/total for n,w in best if w>1e-8}
collar=bpy.data.objects['MODULE_ShirtCollar_Fabric'];attachment={tuple(v.co) for v in collar.data.vertices};changed=[];skipped=[]
for v in shirt.data.vertices:
    p=v.co.copy()
    shoulder=(-.15<p.x<-.055 and .025<p.y<.125 and 1.415<p.z<1.475)
    underarm=(-.215<p.x<-.125 and -.045<p.y<.075 and 1.235<p.z<1.325)
    if not (shoulder or underarm):continue
    if tuple(p) in attachment:skipped.append(v.index);continue
    # At the concave armhole, nearest sleeve is the wrong enclosing layer.
    # The upper torso continuation belongs beneath the jacket body sidewall.
    collision=bodyTree if shoulder or (underarm and p.z>1.26 and p.x>-.19) else tree
    q,n,fi,d=collision.find_nearest(p)
    signed=(p-q).dot(n)
    if signed>=-.004:
        dest=q-n*.004
        if (dest-p).length>.04:raise RuntimeError(('Unexpected projection distance',v.index,list(p),list(q),list(n),signed))
        old={shirt.vertex_groups[g.group].name:g.weight for g in v.groups}
        new=weights(q,fi)
        for g in list(v.groups):shirt.vertex_groups[g.group].remove([v.index])
        for name,val in new.items():shirt.vertex_groups[name].add([v.index],val,'REPLACE')
        v.co=dest
        changed.append({'vertex':v.index,'region':'shoulder' if shoulder else 'underarm','before':list(p),'after':list(dest),'distance':(p-dest).length,'previousSignedClearance':signed,'weightsBefore':old,'weightsAfter':new})
shirt.data.update();bpy.context.view_layer.update()
assert all(digest(bpy.data.objects[n])==h for n,h in protected.items())
assert pose=={b.name:[list(r) for r in b.matrix_basis] for b in bpy.data.objects['Armature'].pose.bones}
assert changed
bpy.ops.wm.save_as_mainfile(filepath=str(O/'Hero_LayerClearance_Preview.blend'))
report={'status':'CPU_CANDIDATE_ROOT_BOTH_VIEWS_REQUIRED','changedVertices':len(changed),'regionCounts':dict(collections.Counter(r['region'] for r in changed)),'maxDisplacement':max(r['distance'] for r in changed),'protectedHashes':protected,'unchangedObjectsVerified':len(protected),'rigPoseUnchanged':True,'collarAttachmentSkipped':skipped,'collarUnchanged':True,'outerJacketUnchanged':True,'anatomyUnchanged':True,'weaponUnchanged':True,'materialsUnchanged':True,'changes':changed}
(O/'build_receipt.json').write_text(json.dumps(report,indent=2))
print(json.dumps({k:v for k,v in report.items() if k not in ['protectedHashes','changes']}))
