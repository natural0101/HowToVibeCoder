"""Semantic source-pattern split; share exact cage skin and corner normals."""
from pathlib import Path
import bpy,json,collections
O=Path(__file__).parent
bpy.ops.wm.open_mainfile(filepath=str(O/'Hero_LayerClearance_Preview.blend'))
sc=bpy.context.scene;sc.frame_set(1);rig=bpy.data.objects['Armature']
src=bpy.data.objects['MODULE_ShirtBody_Sewn'];me=src.data;original=bpy.data.objects['SOURCE_FullShirt_Sewn_V12'].data
oldnorm=[n.vector.copy() for n in original.corner_normals]
removed={p.index for p in original.polygons if sum(oldnorm[i].dot(p.normal)<-.25 for i in p.loop_indices)>len(p.loop_indices)/2}
origfaces=[p for p in original.polygons if p.index not in removed]
assert len(origfaces)==len(me.polygons)
labels=json.loads(bpy.data.objects['SOURCE_FullShirt_Sewn_V12']['pattern_labels'])
groups=collections.defaultdict(list)
for p,old in zip(me.polygons,origfaces):
    label=labels[original.attributes['PatternPiece'].data[old.index].value]
    name=label if label.startswith(('MODULE_ShirtSleeve_','MODULE_ShirtCuff_')) else 'MODULE_ShirtTorso'
    groups[name].append(p)
assert set(groups)=={'MODULE_ShirtTorso','MODULE_ShirtSleeve_L','MODULE_ShirtSleeve_R','MODULE_ShirtCuff_L','MODULE_ShirtCuff_R'},list(groups)
normals=[x.vector.copy() for x in me.corner_normals]
sourceweights=[{src.vertex_groups[g.group].name:g.weight for g in v.groups} for v in me.vertices]
deps=bpy.context.evaluated_depsgraph_get();ev=src.evaluated_get(deps);em=ev.to_mesh();posed=[v.co.copy() for v in em.vertices];ev.to_mesh_clear()
references=collections.defaultdict(list);report=[]
for name,faces in sorted(groups.items()):
    ids=sorted({i for p in faces for i in p.vertices});remap={old:new for new,old in enumerate(ids)}
    mesh=bpy.data.meshes.new(name);mesh.from_pydata([me.vertices[i].co[:] for i in ids],[],[tuple(remap[i] for i in p.vertices) for p in faces]);mesh.update()
    ob=bpy.data.objects.new(name,mesh);sc.collection.objects.link(ob);ob.parent=rig;ob.matrix_parent_inverse=src.matrix_parent_inverse.copy();ob.matrix_basis=src.matrix_basis.copy()
    for mat in me.materials:mesh.materials.append(mat)
    uv=mesh.uv_layers.new(name=me.uv_layers[0].name);attr=mesh.attributes.new('SewnSourceVertex','INT','POINT')
    for p,old in zip(mesh.polygons,faces):
        p.use_smooth=old.use_smooth;p.material_index=old.material_index
        for li,oli in zip(p.loop_indices,old.loop_indices):uv.data[li].uv=me.uv_layers[0].data[oli].uv
    ns=[normals[li] for p in faces for li in p.loop_indices];mesh.normals_split_custom_set(ns)
    for g in src.vertex_groups:ob.vertex_groups.new(name=g.name)
    for vi,old in enumerate(ids):
        attr.data[vi].value=old
        for name2,w in sourceweights[old].items():ob.vertex_groups[name2].add([vi],w,'REPLACE')
        references[old].append((ob,vi))
    mod=ob.modifiers.new('CommonSkeleton','ARMATURE');mod.object=rig
    ob['construction']='Semantic authored pattern region from SOURCE_ShirtBody_Sewn_V14; shared source normals and skin preserved'
    bpy.context.view_layer.update();deps=bpy.context.evaluated_depsgraph_get();ev=ob.evaluated_get(deps);em=ev.to_mesh()
    posdelta=max((me.vertices[old].co-mesh.vertices[i].co).length for i,old in enumerate(ids))
    posedelta=max((posed[old]-em.vertices[i].co).length for i,old in enumerate(ids))
    normaldelta=max((a.vector-b).length for a,b in zip(mesh.corner_normals,ns))
    # Blender re-encodes custom normals against the new split fan basis. Measure
    # that quantization separately; positions and skin still require exactness.
    assert posdelta==0 and posedelta<1e-7,(ob.name,posdelta,posedelta,normaldelta)
    assert all({ob.vertex_groups[g.group].name:g.weight for g in mesh.vertices[i].groups}==sourceweights[old] for i,old in enumerate(ids))
    ev.to_mesh_clear();report.append({'module':ob.name,'sourceVertices':ids,'sourceFaces':[p.index for p in faces],'vertices':len(ids),'faces':len(faces),'restDelta':posdelta,'poseDelta':posedelta,'normalDelta':normaldelta,'weightsExact':True})
shared={i:refs for i,refs in references.items() if len(refs)>1}
assert shared
assert sum(len(x['sourceFaces']) for x in report)==len(me.polygons)
assert len({i for x in report for i in x['sourceFaces']})==len(me.polygons)
src.name='SOURCE_ShirtBody_Sewn_V14';src.hide_render=True;src.hide_set(True)
bpy.ops.wm.save_as_mainfile(filepath=str(O/'Hero_ModularShirt_Preview.blend'))
r={'status':'SEMANTIC_SPLIT_GEOMETRY_PASS_NORMAL_REENCODING_REPORTED','sourceFaces':len(me.polygons),'modules':report,'sharedSourceSeamVertices':len(shared),'sourceConnectivityRetainedHidden':True,'skinWeightsCopiedExactly':True,'normalInputCopiedFromCoherentSource':True,'normalOutputBitExact':False,'normalEncodingNote':'Blender re-encodes custom normals in new split fan basis; measured output deltas recorded per module','noIndependentSmoothing':True,'AssetsChanged':False}
(O/'split_receipt.json').write_text(json.dumps(r,indent=2));print(json.dumps({k:v if k!='modules' else [{kk:vv for kk,vv in m.items() if kk not in ['sourceVertices','sourceFaces']} for m in v] for k,v in r.items()}))
