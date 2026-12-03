from pathlib import Path
import bpy,json,struct,math,collections,hashlib
from mathutils import Vector,Matrix
from mathutils.bvhtree import BVHTree
from mathutils.kdtree import KDTree
O=Path(__file__).parent;P=O/'package_review_r9';raw=(P/'Hero90s_Unity.glb').read_bytes();length=struct.unpack_from('<I',raw,12)[0];doc=json.loads(raw[20:20+length])
assert raw[:4]==b'glTF';assert not doc.get('animations');assert doc.get('skins') and all(len(s['joints'])==49 for s in doc['skins'])
assert all('JOINTS_0' in p['attributes'] and 'WEIGHTS_0' in p['attributes'] for m in doc['meshes'] for p in m['primitives'])

# Capture exact source posed surfaces and world-space skin deltas for a real
# articulation roundtrip, independent of imported bone display-axis heuristics.
bpy.ops.wm.open_mainfile(filepath=str(O/'review_r9/Hero_Garment25_Neutral.blend'));bpy.context.scene.frame_set(1);rig=bpy.data.objects['Armature'];pose_basis=json.loads((O/'review_r9/bone_basis.json').read_text());
for bone in rig.pose.bones:bone.matrix_basis=Matrix(pose_basis[bone.name])
bpy.context.view_layer.update();rw=rig.matrix_world.copy();deltas={b.name:rw@b.matrix@b.bone.matrix_local.inverted()@rw.inverted() for b in rig.pose.bones};order=[b.name for b in rig.pose.bones]
posed_trees={};deps=bpy.context.evaluated_depsgraph_get()
for ob in bpy.data.objects:
    if ob.type=='MESH' and ob.name.startswith('MODULE_'):
        ev=ob.evaluated_get(deps);me=ev.to_mesh();posed_trees[ob.name]=BVHTree.FromPolygons([ev.matrix_world@v.co for v in me.vertices],[tuple(p.vertices) for p in me.polygons]);ev.to_mesh_clear()

bpy.ops.wm.open_mainfile(filepath=str(O/'review_r9/Hero_Garment25_Neutral.blend'));rig=bpy.data.objects['Armature'];assert all(max(abs(b.matrix_basis[i][j]-(1 if i==j else 0)) for i in range(4) for j in range(4))<1e-7 for b in rig.pose.bones)
source={};groups=collections.defaultdict(list)
def key(co,w):return (tuple(round(v,6) for v in co),tuple(sorted((n,round(v,6)) for n,v in w.items() if v>1e-7)))
def exported_weights(w):
    out={n:v for n,v in w.items() if v>.0001};total=sum(out.values());assert total>0;return {n:v/total for n,v in out.items()}
for ob in bpy.data.objects:
    if ob.type!='MESH' or not ob.name.startswith('MODULE_'):continue
    coords=[ob.matrix_world@v.co for v in ob.data.vertices];weights=[{ob.vertex_groups[g.group].name:g.weight for g in v.groups if g.weight>1e-7} for v in ob.data.vertices];kd=KDTree(len(coords))
    for i,co in enumerate(coords):kd.insert(co,i);groups[key(co,weights[i])].append((ob.name,i))
    kd.balance();source[ob.name]=(coords,weights,kd)
shared={k:v for k,v in groups.items() if len({n for n,i in v})>1}
bpy.ops.wm.read_factory_settings(use_empty=True);bpy.ops.import_scene.gltf(filepath=str(P/'Hero90s_Unity.glb'));bpy.context.view_layer.update()
rigs=[o for o in bpy.data.objects if o.type=='ARMATURE'];assert len(rigs)==1;rig=rigs[0];assert set(rig.data.bones.keys())==set(deltas)
bone_display_shapes={b.custom_shape for b in rig.pose.bones if b.custom_shape}
rows=[];matches={};imports={};imported_groups=collections.defaultdict(list)
for ob in bpy.data.objects:
    if ob.type!='MESH':continue
    if ob in bone_display_shapes:continue
    assert ob.name in source,ob.name;imports[ob.name]=ob;coords,weights,kd=source[ob.name];distmax=0;we=0;rawwe=0;pruning_bound=0;unweighted=0;mm=[]
    for v in ob.data.vertices:
        co=ob.matrix_world@v.co;ws={ob.vertex_groups[g.group].name:g.weight for g in v.groups if g.weight>1e-7};candidates=kd.find_range(co,.00002);assert candidates,(ob.name,v.index,'No source coordinate')
        errors=[(max(abs(ws.get(n,0)-exported_weights(weights[i]).get(n,0)) for n in set(ws)|set(weights[i])),distance,i) for point,i,distance in candidates];err,distance,i=min(errors);we=max(we,err);distmax=max(distmax,distance);unweighted+=not bool(ws);mm.append(i)
        rawwe=max(rawwe,max(abs(ws.get(n,0)-weights[i].get(n,0)) for n in set(ws)|set(weights[i])))
        pruning_bound=max(pruning_bound,sum(abs(ws.get(n,0)-weights[i].get(n,0))*(deltas[n]@coords[i]-coords[i]).length for n in set(ws)|set(weights[i])))
        k=key(coords[i],weights[i])
        if k in shared:imported_groups[k].append((ob.name,v.index,co.copy()))
    assert we<1e-5 and unweighted==0 and distmax<.00002,(ob.name,'weightError',we,'unweighted',unweighted,'positionError',distmax)
    rows.append({'module':ob.name,'importedVertices':len(ob.data.vertices),'maxRestPositionErrorM':distmax,'maxBoneWeightErrorAfterDocumentedExporterNormalization':we,'maxRawBoneWeightChange':rawwe,'exporterPruningDisplacementBoundM':pruning_bound,'unweighted':unweighted});matches[ob.name]=mm
assert set(imports)==set(source)
rest_seam=max([(p-vals[0][2]).length for vals in imported_groups.values() for _,_,p in vals]+[0])
# Reapply physical world deltas, preserving each importer's own rest basis.
rw=rig.matrix_world.copy()
for name in order:
    rig.pose.bones[name].matrix=rw.inverted()@deltas[name]@rw@rig.data.bones[name].matrix_local
    bpy.context.view_layer.update()
deps=bpy.context.evaluated_depsgraph_get();posed_positions={}
for row in rows:
    ob=imports[row['module']];ev=ob.evaluated_get(deps);me=ev.to_mesh();points=[ev.matrix_world@v.co for v in me.vertices];posed_positions[ob.name]=points
    row['maxPosedSurfaceErrorM']=max(posed_trees[ob.name].find_nearest(p)[3] for p in points);ev.to_mesh_clear();assert row['maxPosedSurfaceErrorM']<=row['exporterPruningDisplacementBoundM']+.000005,(ob.name,row['maxPosedSurfaceErrorM'],row['exporterPruningDisplacementBoundM'])
posed_seam=max([(posed_positions[n][i]-posed_positions[vals[0][0]][vals[0][1]]).length for vals in imported_groups.values() for n,i,_ in vals]+[0])
assert rest_seam<.000005 and posed_seam<.000005
r={'pass':True,'scope':'GLTFneutral/skin/weights/49bones/articulation/seam roundtrip only; not visual or runtime acceptance','weightPolicy':'Installed Blender5.1 glTF primitive_extract.py __get_bone_data drops weights<=0.0001 then normalizes. Verified expected filtered weights; raw change and mathematical pose displacement bound separately recorded. No source weights or installed exporter modified.','boneCount':49,'skinCount':len(doc['skins']),'moduleCount':len(rows),'noPosedOnlyBake':True,'neutralPoseVerified':True,'animationsExported':False,'sharedWeightedSourcePositions':len(shared),'verifiedImportedSeamGroups':len(imported_groups),'maxRestSeamGapM':rest_seam,'maxPosedSeamGapM':posed_seam,'modules':rows,'GLBSHA256':hashlib.sha256(raw).hexdigest()}
(P/'export_roundtrip.json').write_text(json.dumps(r,indent=2));print(json.dumps({k:v for k,v in r.items() if k!='modules'}))
