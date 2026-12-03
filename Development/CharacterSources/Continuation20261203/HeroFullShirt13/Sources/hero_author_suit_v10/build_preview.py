"""One editable Suit3 trial. Original hm08 fit, author topology/UV and seams.
No renderer, GLB export or Unity access. Root owns visual acceptance.
"""
from pathlib import Path
import bpy,json,sys,hashlib,struct,math,collections
from mathutils import Vector
from mathutils.bvhtree import BVHTree
O=Path(__file__).parent;sys.path.insert(0,str(O))
from source_mesh import load,SOURCE
raw,uv,faces,face_uv=load();fit=json.loads((O/'native_fit.json').read_text())
islands=json.loads((O/'source_uv_islands.json').read_text())
SRC=O.parents[2]/'HeroAuthorSuit10/Inputs/Hero_Shotgun_Review_v8.blend'
bpy.ops.wm.open_mainfile(filepath=str(SRC));sc=bpy.context.scene;sc.frame_set(1)
rig=bpy.data.objects['Armature'];ref=bpy.data.objects['REF_AnatomicalBody']
PROTECTED=['MODULE_Head','MODULE_Hair','MODULE_Hand_L','MODULE_Hand_R','MODULE_Shoe_L','MODULE_Shoe_R','REF_AnatomicalBody','Shotgun_SawedOff_90s']

def fingerprints():
    result={}
    for name in PROTECTED:
        ob=bpy.data.objects[name];h=hashlib.sha256()
        for v in ob.data.vertices:
            h.update(struct.pack('<3f',*v.co))
            for g in v.groups:h.update(struct.pack('<if',g.group,g.weight))
        for f in ob.data.polygons:h.update(str(tuple(f.vertices)).encode())
        h.update(str([list(r) for r in ob.matrix_world]).encode());result[name]=h.hexdigest()
    result['rig_rest']=hashlib.sha256(str([(b.name,[list(r) for r in b.matrix_local]) for b in rig.data.bones]).encode()).hexdigest()
    result['rig_pose']=hashlib.sha256(str([(b.name,[list(r) for r in b.matrix_basis]) for b in rig.pose.bones]).encode()).hexdigest()
    return result

original=fingerprints();assert len(rig.data.bones)==49
assert len(ref.data.vertices)==len(fit['body'])
body_delta=max((v.co-Vector(p)).length for v,p in zip(ref.data.vertices,fit['body']))
assert body_delta==0,'Native body correspondence changed'
materials={k:bpy.data.materials[n] for k,n in [('coat','Mat_Hero_Blazer'),('lapel','Mat_Hero_Lapel'),('shirt','Mat_Hero_Shirt'),('tie','Mat_Hero_Tie'),('pants','Mat_Hero_Trousers'),('button','Mat_Hero_Gold')]}

# One canonical skin field before subdivision or semantic partition.
ref.data.calc_loop_triangles();tris=[tuple(t.vertices) for t in ref.data.loop_triangles]
coords=[v.co.copy() for v in ref.data.vertices];tree=BVHTree.FromPolygons(coords,tris,all_triangles=True)
refweights=[{ref.vertex_groups[g.group].name:g.weight for g in v.groups if g.weight>1e-8} for v in ref.data.vertices]
def sample_weights(p):
    q,normal,idx,dist=tree.find_nearest(p);ids=tris[idx];a,b,c=[coords[i] for i in ids]
    u=b-a;v=c-a;w=q-a;uu=u.dot(u);uvv=u.dot(v);vv=v.dot(v);wu=w.dot(u);wv=w.dot(v);den=uu*vv-uvv*uvv
    assert abs(den)>1e-18
    b1=(vv*wu-uvv*wv)/den;b2=(uu*wv-uvv*wu)/den;b0=1-b1-b2
    values=collections.defaultdict(float)
    for i,k in zip(ids,[b0,b1,b2]):
        for name,value in refweights[i].items():values[name]+=max(0,k)*value
    # Garment collar is attached to neck/torso; head rotation never drags fabric.
    values['Neck']+=values.pop('Head',0)
    best=sorted([(n,v) for n,v in values.items() if v>1e-7],key=lambda t:-t[1])[:4];total=sum(v for _,v in best)
    assert total>0
    return {n:v/total for n,v in best}

me=bpy.data.meshes.new('Suit3_AuthoredQuadTopology');me.from_pydata(fit['points'],[],faces);me.update()
whole=bpy.data.objects.new('SOURCE_Suit3_AuthoredCage',me);sc.collection.objects.link(whole)
layer=me.uv_layers.new(name='AuthorUV')
for p,indices in zip(me.polygons,face_uv):
    p.use_smooth=True
    for li,ui in zip(p.loop_indices,indices):layer.data[li].uv=uv[ui]
attr=me.attributes.new('AuthorIsland','INT','FACE')
for r in islands:
    for fi in r['faces']:attr.data[fi].value=r['island']
vid=me.attributes.new('AuthorVertex','INT','POINT')
for i,d in enumerate(vid.data):d.value=i
for bone in rig.data.bones:whole.vertex_groups.new(name=bone.name)
for v in me.vertices:
    for name,w in sample_weights(v.co).items():whole.vertex_groups[name].add([v.index],w,'REPLACE')
whole['source_url']='https://files.makehumancommunity.org/asset_packs/suits01/suits01_cc0.zip'
whole['source_author']='Margaret Toigo / MRT';whole['source_license']='CC0';whole['source_asset']='toigo_male_suit_3'

# Keep author control cage editable. Subdivide the welded garment BEFORE splitting,
# ensuring identical positions, weights and smooth normals across module boundaries.
derived=whole.copy();derived.data=whole.data.copy();derived.name='DERIVED_Suit3';sc.collection.objects.link(derived)
bpy.ops.object.select_all(action='DESELECT');derived.select_set(True);bpy.context.view_layer.objects.active=derived
sub=derived.modifiers.new('Whole garment Catmull-Clark','SUBSURF');sub.levels=1;sub.render_levels=1
bpy.ops.object.modifier_apply(modifier=sub.name)
me=derived.data;assert len(me.polygons)==4*len(faces)
for v in me.vertices:
    vals=sorted([(g.group,g.weight) for g in v.groups if g.weight>1e-7],key=lambda t:-t[1])[:4];total=sum(w for _,w in vals)
    for g in list(v.groups):derived.vertex_groups[g.group].remove([v.index])
    for idx,w in vals:derived.vertex_groups[idx].add([v.index],w/total,'REPLACE')
normals=[x.vector.copy() for x in me.corner_normals]

names={0:('JacketBody','coat'),1:('JacketBody','coat'),2:('JacketBody','coat'),3:('JacketBody','coat'),
4:('JacketSleeve_R','coat'),7:('JacketSleeve_L','coat'),16:('Lapel_L','lapel'),17:('Lapel_R','lapel'),
19:('JacketCollar','coat'),20:('JacketCollar','coat'),
5:('Trousers','pants'),6:('Trousers','pants'),11:('Trousers','pants'),12:('Trousers','pants'),14:('Trousers','pants'),15:('Trousers','pants'),
8:('ShirtInsert','shirt'),10:('ShirtCollar','shirt'),9:('TieBlade','tie'),13:('TieKnot','tie'),
21:('ShirtCuff_L','shirt'),22:('ShirtCuff_R','shirt'),18:('BreastPocket','coat'),34:('BreastPocket','coat'),32:('Pocket_L','coat'),33:('Pocket_R','coat'),35:('JacketBody','coat'),36:('Lapel_L','lapel')}
for i in range(23,32):names[i]=('Button_'+str(i-22),'button')
partition=collections.defaultdict(list);matkeys={}
for p,d in zip(me.polygons,me.attributes['AuthorIsland'].data):
    name,key=names[d.value];partition[name].append(p);matkeys[name]=key
assert sum(len(x) for x in partition.values())==len(me.polygons)

for ob in list(bpy.data.objects):
    if ob.name.startswith('MODULE_') and ob.name not in PROTECTED:bpy.data.objects.remove(ob,do_unlink=True)

rows=[];seam_positions=collections.defaultdict(list);seam_weights=collections.defaultdict(list)
for short,polys in partition.items():
    name='MODULE_'+short;ids=sorted({i for p in polys for i in p.vertices});remap={old:new for new,old in enumerate(ids)}
    mesh=bpy.data.meshes.new(name+'_AuthoredTopology');mesh.from_pydata([me.vertices[i].co[:] for i in ids],[],[tuple(remap[i] for i in p.vertices) for p in polys]);mesh.update()
    ob=bpy.data.objects.new(name,mesh);sc.collection.objects.link(ob);ob.parent=rig;mesh.materials.append(materials[matkeys[short]])
    ul=mesh.uv_layers.new(name='AuthorUV')
    for p,q in zip(mesh.polygons,polys):
        p.use_smooth=True
        for i,j in zip(p.loop_indices,q.loop_indices):ul.data[i].uv=me.uv_layers[0].data[j].uv
    mesh.normals_split_custom_set([normals[i] for p in polys for i in p.loop_indices])
    for g in derived.vertex_groups:ob.vertex_groups.new(name=g.name)
    attr=mesh.attributes.new('WeldedSourceVertex','INT','POINT')
    for old,new in remap.items():
        attr.data[new].value=old
        vals={derived.vertex_groups[g.group].name:g.weight for g in me.vertices[old].groups}
        for group,w in vals.items():ob.vertex_groups[group].add([new],w,'REPLACE')
        seam_positions[old].append(mesh.vertices[new].co.copy());seam_weights[old].append(vals)
    mod=ob.modifiers.new('CommonSkeleton','ARMATURE');mod.object=rig
    ob['source_license']='CC0';ob['source_author']='Margaret Toigo / MRT';ob['source_islands']=','.join(str(i) for i,(n,_) in names.items() if n==short)
    rows.append({'module':name,'vertices':len(ids),'quads':len(polys),'sourceIslands':ob['source_islands'],'allQuad':all(len(p.vertices)==4 for p in mesh.polygons)})

shared=[i for i,v in seam_positions.items() if len(v)>1]
assert all(all((p-pp[0]).length==0 for p in pp) for pp in seam_positions.values())
assert all(all(w==ww[0] for w in ww) for ww in seam_weights.values())
bpy.data.objects.remove(derived,do_unlink=True)
whole.hide_render=True;whole.hide_set(True);whole['purpose']='Editable original 8527 vertex / 8125 quad CC0 cage; preview modules derived with one globally welded subdivision.'
assert fingerprints()==original,'Protected anatomy/grip/rig modified'
for o in bpy.data.objects:
    if o.type=='MESH' and o.name.startswith('MODULE_') and o.name not in PROTECTED:
        assert all(abs(sum(g.weight for g in v.groups)-1)<1e-5 for v in o.data.vertices)
        assert all(math.isfinite(c) for v in o.data.vertices for c in v.co)
sc.render.threads_mode='FIXED';sc.render.threads=2;sc.cycles.device='CPU'
bpy.ops.wm.save_as_mainfile(filepath=str(O/'Hero_Suit3_Preview.blend'))
report={'status':'ONE_PREVIEW_AWAITING_ROOT_VISUAL_GATE','protectedUnchanged':True,'protectedHashes':original,'nativeBodyCorrespondenceMaxDelta':body_delta,'authorCageVertices':8527,'authorCageQuads':8125,'derivedQuads':32500,'rigBones':49,'sharedSeamVertices':len(shared),'seamPositionDelta':0,'seamWeightDelta':0,'subdivisionBeforePartition':1,'modules':rows,'fullShirtBlocker':'Source has shirt insert and collar, not full torso/sleeves. No CC-BY source used. Anatomy retained unchanged.','sourceURL':whole['source_url'],'license':'CC0','author':'Margaret Toigo / MRT','sourceAsset':'toigo_male_suit_3','assetsChanged':False,'GLBExported':False}
(O/'preview_receipt.json').write_text(json.dumps(report,indent=2));print('AUTHOR_SUIT_PREVIEW',json.dumps({k:v for k,v in report.items() if k not in ['modules','protectedHashes']}))
