"""Physical collar facing and thickness, keeping V12torso and V10visible shape."""
from pathlib import Path
import bpy,json,collections,hashlib,struct,math
from mathutils import Vector
O=Path(__file__).parent
bpy.ops.wm.open_mainfile(filepath=str(O.parent/'hero_fullshirt_v12/Hero_SewnShirt_Preview.blend'));sc=bpy.context.scene;sc.frame_set(1)
src=bpy.data.objects['MODULE_FullShirt_Sewn'];me=src.data;rig=bpy.data.objects['Armature']
def digest(ob):
    h=hashlib.sha256()
    for v in ob.data.vertices:
        h.update(struct.pack('<3f',*v.co))
        for g in v.groups:h.update(struct.pack('<if',g.group,g.weight))
    for p in ob.data.polygons:h.update(str(tuple(p.vertices)).encode())
    return h.hexdigest()
protected={o.name:digest(o) for o in bpy.data.objects if o.type=='MESH' and o!=src}
normals=[x.vector.copy() for x in me.corner_normals]
collar=[p for p in me.polygons if sum(normals[i].dot(p.normal)<-.25 for i in p.loop_indices)>len(p.loop_indices)/2]
assert len(collar)==1304,len(collar)
selected={p.index for p in collar};body=[p for p in me.polygons if p.index not in selected]
material=me.materials[0];assert material.use_backface_culling

def skin(ob,weights):
    for b in rig.data.bones:ob.vertex_groups.new(name=b.name)
    for i,w in enumerate(weights):
        for n,v in w.items():ob.vertex_groups[n].add([i],v,'REPLACE')
    ob.parent=rig;mod=ob.modifiers.new('CommonSkeleton','ARMATURE');mod.object=rig
def weights(vi):return {src.vertex_groups[g.group].name:g.weight for g in me.vertices[vi].groups}
def create(name,vertices,faces,uvs,custom,preserve_custom=False):
    mesh=bpy.data.meshes.new(name);mesh.from_pydata(vertices,[],faces);mesh.update();ob=bpy.data.objects.new(name,mesh);sc.collection.objects.link(ob);mesh.materials.append(material)
    ul=mesh.uv_layers.new(name='SourcePatternUV')
    for p,uv in zip(mesh.polygons,uvs):
        p.use_smooth=True
        for li,val in zip(p.loop_indices,uv):ul.data[li].uv=val
    if preserve_custom:
        mesh.normals_split_custom_set([v for face in custom for v in face]);return ob
    # Collar normals follow the actual physically oriented surface, including deformation.
    # Do not keep antipodal custom normals from the folded thin source sheet.
    edgefaces=collections.defaultdict(list)
    for p in mesh.polygons:
        for key in p.edge_keys:edgefaces[tuple(sorted(key))].append(p)
    for edge in mesh.edges:
        fs=edgefaces[tuple(sorted(edge.vertices))]
        if len(fs)==2 and fs[0].normal.dot(fs[1].normal)<math.cos(math.radians(55)):edge.use_edge_sharp=True
    mesh.update();return ob

# Unchanged torso/placket/sleeves: exact original corners, UV, positions and weights.
bodyids=sorted({i for p in body for i in p.vertices});bm={old:new for new,old in enumerate(bodyids)}
bodyob=create('MODULE_ShirtBody_Sewn',[me.vertices[i].co[:] for i in bodyids],[tuple(bm[i] for i in p.vertices) for p in body],[[me.uv_layers[0].data[i].uv[:] for i in p.loop_indices] for p in body],[[normals[i] for i in p.loop_indices] for p in body],preserve_custom=True);skin(bodyob,[weights(i) for i in bodyids])

# The folded collar's accepted visible facing stays exactly at original positions.
# Its genuine reverse facing is0.8mm inward; bridge every boundary into a closed
# fabric volume. This is separate sewn-on collar construction, not a2-sided shader.
# Split vertex-only contacts between separate collar face fans BEFORE thickness.
# Otherwise two sidewall strips share one four-face vertical edge.
incidents=collections.defaultdict(set);cedges=collections.defaultdict(list)
for p in collar:
    for vi in p.vertices:incidents[vi].add(p.index)
    for edge in p.edge_keys:cedges[tuple(sorted(edge))].append(p.index)
fanmap={};original_ids=[];fanfaces=[]
for vi,incident in incidents.items():
    neighbors=collections.defaultdict(set)
    for edge,fs in cedges.items():
        if vi in edge and len(fs)==2:neighbors[fs[0]].add(fs[1]);neighbors[fs[1]].add(fs[0])
    todo=set(incident)
    while todo:
        stack=[next(iter(todo))];fan=[]
        while stack:
            fi=stack.pop()
            if fi not in todo:continue
            todo.remove(fi);fan.append(fi);stack.extend(neighbors[fi])
        idx=len(original_ids);original_ids.append(vi);fanfaces.append(fan)
        for fi in fan:fanmap[vi,fi]=idx
count=len(original_ids);thickness=.0008
directions=[-sum((me.polygons[fi].normal for fi in fan),Vector()).normalized() for fan in fanfaces]
vertices=[me.vertices[i].co.copy() for i in original_ids]+[me.vertices[i].co-d*thickness for i,d in zip(original_ids,directions)]
faces=[];uvs=[];custom=[];edge_faces=collections.defaultdict(list)
for p in collar:
    f=list(p.vertices);uv=[me.uv_layers[0].data[i].uv[:] for i in p.loop_indices];n=[normals[i] for i in p.loop_indices]
    ff=[fanmap[i,p.index] for i in f]
    faces.append(tuple(reversed(ff)));uvs.append(list(reversed(uv)));custom.append(list(reversed(n)))
    faces.append(tuple(count+i for i in ff));uvs.append(uv);custom.append([-v for v in n])
    for j,a in enumerate(ff):edge_faces[tuple(sorted((a,ff[(j+1)%len(ff)])))].append((a,ff[(j+1)%len(ff)]))
boundary=[]
for e,refs in edge_faces.items():
    assert len(refs)<=2
    if len(refs)==1:
        a,b=refs[0];boundary.append((a,b));length=(vertices[a]-vertices[b]).length;faces.append((a,b,count+b,count+a));uvs.append([(0,0),(length,0),(length,thickness),(0,thickness)]);custom.append(None)
collarob=create('MODULE_ShirtCollar_Fabric',vertices,faces,uvs,custom);skin(collarob,[weights(i) for i in original_ids]*2)
collarob['construction']='Real0.8mmclosedfabricvolume; original visible facing retained';collarob['source_license']='CC0';collarob['outerFaceCount']=len(collar)
shared=sorted(set(original_ids)&set(bodyids));assert shared
assert all((bodyob.data.vertices[bm[i]].co-collarob.data.vertices[original_ids.index(i)].co).length==0 for i in shared)
src.name='SOURCE_FullShirt_Sewn_V12';src.hide_render=True;src.hide_set(True)
for name,h in protected.items():assert digest(bpy.data.objects[name])==h,name
assert all((collarob.data.vertices[j].co-me.vertices[i].co).length==0 for j,i in enumerate(original_ids))
assert all((bodyob.data.vertices[bm[i]].co-me.vertices[i].co).length==0 for i in bodyids)
bpy.ops.wm.save_as_mainfile(filepath=str(O/'Hero_PhysicalCollar_Preview.blend'))
r={'status':'COLLAR_MATERIAL_AND_NORMAL_CAUSE_FIXED_CPU_VISUAL_PENDING','collarOriginalFaces':len(collar),'collarOuterFaces':len(collar),'collarInnerFaces':len(collar),'closedEdgeQuads':len(boundary),'fabricThicknessM':thickness,'collarOuterPositionDelta':0,'bodyPositionDelta':0,'bodyShadingNormalsPreserved':True,'sharedAttachmentVertices':len(shared),'materialUnchanged':True,'backfaceCulling':material.use_backface_culling,'normalMap':False,'normals':'Collar only: automatic geometric split normals,55degree sharp folds. V12body custom normals retained exactly; this task does not accept its general deformation.','vertexFansSplit':len(original_ids)-len(set(original_ids)),'protectedHashes':protected,'bodySourceFaces':len(body),'oneSharedRig':rig.name,'noAnatomyDeletion':True,'AssetsChanged':False,'GLBExported':False}
(O/'build_receipt.json').write_text(json.dumps(r,indent=2));print(json.dumps({k:v for k,v in r.items() if k!='protectedHashes'}))
