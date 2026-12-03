"""Full authored CC0 shirt under immutable Suit3. CPU geometry only."""
from pathlib import Path
import bpy,json,sys,hashlib,struct,math,collections
from mathutils import Vector
from mathutils.bvhtree import BVHTree
O=Path(__file__).parent;sys.path.insert(0,str(O))
from source_mesh import load,components
raw,uv,faces,face_uv=load();fit=json.loads((O/'native_fit.json').read_text());islands=json.loads((O/'source_uv_islands.json').read_text())
bpy.ops.wm.open_mainfile(filepath=str(O.parent/'hero_author_suit_v10/Hero_Suit3_Preview.blend'));sc=bpy.context.scene;sc.frame_set(1)
rig=bpy.data.objects['Armature'];ref=bpy.data.objects['REF_AnatomicalBody']
replaced={'MODULE_ShirtInsert','MODULE_ShirtCollar','MODULE_ShirtCuff_L','MODULE_ShirtCuff_R'}
def fingerprints():
    result={}
    for ob in bpy.data.objects:
        if ob.type!='MESH' or ob.name in replaced or ob.name.startswith(('SOURCE_','NEW_')):continue
        h=hashlib.sha256()
        for v in ob.data.vertices:
            h.update(struct.pack('<3f',*v.co))
            for g in v.groups:h.update(struct.pack('<if',g.group,g.weight))
        for f in ob.data.polygons:h.update(str(tuple(f.vertices)).encode())
        h.update(str([list(r) for r in ob.matrix_world]).encode());result[ob.name]=h.hexdigest()
    result['rig_rest']=hashlib.sha256(str([(b.name,[list(r) for r in b.matrix_local]) for b in rig.data.bones]).encode()).hexdigest()
    result['rig_pose']=hashlib.sha256(str([(b.name,[list(r) for r in b.matrix_basis]) for b in rig.pose.bones]).encode()).hexdigest()
    return result
original=fingerprints();assert len(rig.data.bones)==49
assert max((v.co-Vector(p)).length for v,p in zip(ref.data.vertices,fit['body']))==0
mat=bpy.data.objects['MODULE_ShirtInsert'].data.materials[0]
shirt_component=max(components(faces,len(raw)),key=len);shirt_ids=set(shirt_component)
fis=[i for i,f in enumerate(faces) if f[0] in shirt_ids];assert len(shirt_component)==1613
ids=sorted(shirt_component);remap={old:new for new,old in enumerate(ids)}
me=bpy.data.meshes.new('FullShirt_CC0_AuthoredCage');me.from_pydata([fit['points'][i] for i in ids],[],[tuple(remap[i] for i in faces[fi]) for fi in fis]);me.update()
source=bpy.data.objects.new('SOURCE_FullShirt_CC0_Cage',me);sc.collection.objects.link(source)
layer=me.uv_layers.new(name='AuthorUV');attr=me.attributes.new('AuthorIsland','INT','FACE');fi_island={fi:r['island'] for r in islands for fi in r['faces']}
for p,fi in zip(me.polygons,fis):
    p.use_smooth=True;attr.data[p.index].value=fi_island[fi]
    for li,ui in zip(p.loop_indices,face_uv[fi]):layer.data[li].uv=uv[ui]
source['source_asset']='male_casualsuit03 shirt component';source['source_license']='CC0';source['source_url']='https://files.makehumancommunity.org/asset_packs/makehuman_system_assets/makehuman_system_assets_cc0.zip'
source.hide_render=True;source.hide_set(True)
whole=source.copy();whole.data=source.data.copy();whole.name='NEW_FullShirt';sc.collection.objects.link(whole);whole.hide_set(False);whole.hide_render=False
bpy.ops.object.select_all(action='DESELECT');whole.select_set(True);bpy.context.view_layer.objects.active=whole
mod=whole.modifiers.new('Whole authored pattern subdivision','SUBSURF');mod.levels=1;bpy.ops.object.modifier_apply(modifier=mod.name)
me=whole.data

def surface(objects):
    vertices=[];triangles=[];weights=[]
    for ob in objects:
        start=len(vertices);vertices.extend(v.co.copy() for v in ob.data.vertices)
        weights.extend({ob.vertex_groups[g.group].name:g.weight for g in v.groups if g.weight>1e-8} for v in ob.data.vertices)
        ob.data.calc_loop_triangles();triangles.extend(tuple(start+i for i in t.vertices) for t in ob.data.loop_triangles)
    return BVHTree.FromPolygons(vertices,triangles,all_triangles=True),vertices,triangles,weights
body=surface([ref]);jacket_objects=[bpy.data.objects[n] for n in ['MODULE_JacketBody','MODULE_JacketSleeve_L','MODULE_JacketSleeve_R']];jacket=surface(jacket_objects)
pants=surface([bpy.data.objects['MODULE_Trousers']])
def weight_at(mesh,p):
    tree,vertices,triangles,weights=mesh;q,normal,index,distance=tree.find_nearest(p);indices=triangles[index];a,b,c=[vertices[i] for i in indices]
    u=b-a;v=c-a;w=q-a;uu=u.dot(u);uvv=u.dot(v);vv=v.dot(v);wu=w.dot(u);wv=w.dot(v);den=uu*vv-uvv*uvv
    b1=(vv*wu-uvv*wv)/den;b2=(uu*wv-uvv*wu)/den;out=collections.defaultdict(float)
    for i,k in zip(indices,[1-b1-b2,b1,b2]):
        for name,value in weights[i].items():out[name]+=max(0,k)*value
    out['Neck']+=out.pop('Head',0)
    best=sorted([(n,v) for n,v in out.items() if v>1e-7],key=lambda t:-t[1])[:4];total=sum(v for _,v in best)
    return {n:v/total for n,v in best}

def ray_origin(p):
    # Collision projection follows existing body/arm bones, never generates topology.
    if abs(p.x)>.16:
        side='Left' if p.x>0 else 'Right';options=[]
        for suffix in ['UpperArm','LowerArm']:
            b=rig.data.bones[side+suffix];a=b.head_local;v=b.tail_local-a;t=max(0,min(1,(p-a).dot(v)/v.length_squared));q=a+v*t;options.append(((p-q).length,q))
        return min(options,key=lambda x:x[0])[1]
    return Vector((0,.047,p.z))

changed=[];weight_sources=[]
for b in rig.data.bones:whole.vertex_groups.new(name=b.name)
for v in me.vertices:
    p=v.co.copy();origin=ray_origin(p);dr=p-origin
    field=body
    if dr.length>1e-5 and p.z<1.445:
        direction=dr.normalized();mesh=jacket if p.z>.98 or abs(p.x)>.20 else pants
        hit,normal,index,dist=mesh[0].ray_cast(origin,direction,.45)
        # A shirt stays under an existing jacket surface. The exposed front opening
        # receives no artificial plane and is left in authored native fit.
        if hit is not None and .008<(hit-origin).length<.45:
            limit=(hit-origin).length-.0025
            if dr.length>limit and (p-hit).length<.07:
                p=origin+direction*max(.001,limit);v.co=p;changed.append(v.index)
            # Share the outer shell's skin field on covered fabric to keep layers
            # together under arm posing, especially the rejected left cuff zone.
            if (p-hit).length<.028:field=mesh
    weight_sources.append('body' if field is body else 'jacket' if field is jacket else 'pants')
    for name,w in weight_at(field,p).items():whole.vertex_groups[name].add([v.index],w,'REPLACE')

# Actual cuffs follow the terminal rows of the source sleeve, not floating rings.
partition=collections.defaultdict(list)
for p,d in zip(me.polygons,me.attributes['AuthorIsland'].data):
    if d.value in {9,10}:name='ShirtCollar'
    elif d.value in {2,5,3,6}:
        side='L' if d.value in {2,5} else 'R';bone=rig.data.bones[('Left' if side=='L' else 'Right')+'LowerArm'];axis=(bone.tail_local-bone.head_local).normalized()
        name=('ShirtCuff_' if (p.center-bone.tail_local).dot(axis)>-.030 else 'ShirtSleeve_')+side
    else:name='ShirtBody'
    partition[name].append(p)
normals=[x.vector.copy() for x in me.corner_normals];seams=collections.defaultdict(list);report=[]
for name in replaced:bpy.data.objects.remove(bpy.data.objects[name],do_unlink=True)
for short,polys in partition.items():
    ids=sorted({i for p in polys for i in p.vertices});remap={old:new for new,old in enumerate(ids)};mesh=bpy.data.meshes.new('MODULE_'+short)
    mesh.from_pydata([me.vertices[i].co[:] for i in ids],[],[tuple(remap[i] for i in p.vertices) for p in polys]);mesh.update();ob=bpy.data.objects.new('NEW_'+short,mesh);sc.collection.objects.link(ob);ob.parent=rig;mesh.materials.append(mat)
    ul=mesh.uv_layers.new(name='AuthorUV');attr=mesh.attributes.new('ShirtWeldedSourceVertex','INT','POINT')
    for p,q in zip(mesh.polygons,polys):
        p.use_smooth=True
        for i,j in zip(p.loop_indices,q.loop_indices):ul.data[i].uv=me.uv_layers[0].data[j].uv
    mesh.normals_split_custom_set([normals[i] for p in polys for i in p.loop_indices])
    for g in whole.vertex_groups:ob.vertex_groups.new(name=g.name)
    for old,new in remap.items():
        attr.data[new].value=old
        for g in me.vertices[old].groups:ob.vertex_groups[g.group].add([new],g.weight,'REPLACE')
        seams[old].append(mesh.vertices[new].co.copy())
    mod=ob.modifiers.new('CommonSkeleton','ARMATURE');mod.object=rig;ob['source_asset']='male_casualsuit03';ob['source_license']='CC0'
    report.append({'module':'MODULE_'+short,'vertices':len(ids),'quads':len(polys)})
assert fingerprints()==original,'Preserved jacket, anatomy, hands, weapon or rig changed'
bpy.data.objects.remove(whole,do_unlink=True)
for o in bpy.data.objects:
    if o.name.startswith('NEW_'):o.name='MODULE_'+o.name[4:]
assert all((p-pp[0]).length==0 for pp in seams.values() for p in pp)
bpy.ops.wm.save_as_mainfile(filepath=str(O/'Hero_FullShirt_Preview.blend'))
(O/'build_receipt.json').write_text(json.dumps({'status':'FULL_SHIRT_SOURCE_TRIAL_ROOT_VISUAL_REQUIRED','source':'MakeHuman system male_casualsuit03','license':'CC0 explicit September2020','sourceShirtVertices':1613,'sourceShirtQuads':len(fis),'nativeBodyDeltaMax':0,'globalSubdivision':1,'modules':report,'shirtProjectionVertices':len(changed),'weightFields':dict(collections.Counter(weight_sources)),'outerJacketAndIdentityUnchanged':True,'preservedHashes':original,'anatomyDeleted':False,'GLBExported':False,'AssetsChanged':False},indent=2))
print('FULL_SHIRT_PREVIEW',json.dumps({'modules':report,'projectionVertices':len(changed),'outerPreserved':True}))
