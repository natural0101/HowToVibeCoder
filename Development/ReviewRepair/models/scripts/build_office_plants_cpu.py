import bpy,json,math,sys
from pathlib import Path
from mathutils import Vector
ROOT=Path(r'D:\Codex\2026-11-30\x20\work\review_repair\models\candidates\office_plants_cc0_20261203')
asset=sys.argv[sys.argv.index('--')+1]
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.gltf(filepath=str(ROOT/asset/'source'/f'{asset}_1k.gltf'))
for obj in list(bpy.data.objects):
    keep=(asset=='potted_plant_04' and not obj.name.endswith('_ground')) or (asset!='potted_plant_04' and obj.name.endswith('_b'))
    if not keep:bpy.data.objects.remove(obj,do_unlink=True)
plants=[o for o in bpy.data.objects if o.type=='MESH']
def bounds(objects):
    pts=[o.matrix_world@Vector(c) for o in objects for c in o.bound_box]
    return [min(p[i] for p in pts) for i in range(3)],[max(p[i] for p in pts) for i in range(3)]
bpy.context.view_layer.update();lo,hi=bounds(plants)
original_bounds=[lo,hi]
if asset!='potted_plant_04':
    h,r,color=(.25,.17,(.51,.31,.19,1)) if asset.startswith('calathea') else (.39,.23,(.46,.48,.43,1))
    for obj in plants:obj.location.z+=h*.87-lo[2]
    verts=[];faces=[];n=48
    rings=[(.78*r,0),(r,h),(r-.018,h),(r-.024,h-.038)]
    for rad,z in rings:
        for i in range(n):
            a=2*math.pi*i/n;verts.append((rad*math.cos(a),rad*math.sin(a),z))
    for k in range(len(rings)-1):
        for i in range(n):j=(i+1)%n;faces.append((k*n+i,k*n+j,(k+1)*n+j,(k+1)*n+i))
    faces.append(tuple(reversed(range(n))))
    mesh=bpy.data.meshes.new('PlanterMesh');mesh.from_pydata(verts,[],faces);mesh.update()
    pot=bpy.data.objects.new('CeramicPlanter',mesh);bpy.context.collection.objects.link(pot)
    mat=bpy.data.materials.new('MatteCeramic');mat.diffuse_color=color;mat.use_nodes=True
    mat.node_tree.nodes.get('Principled BSDF').inputs['Base Color'].default_value=color
    mat.node_tree.nodes.get('Principled BSDF').inputs['Roughness'].default_value=.78
    pot.data.materials.append(mat)
    bpy.ops.mesh.primitive_cylinder_add(vertices=48,radius=r-.025,depth=.014,location=(0,0,h*.87))
    soil=bpy.context.object;soil.name='Soil'
    mat=bpy.data.materials.new('DarkSoil');mat.diffuse_color=(.055,.035,.02,1);mat.use_nodes=True
    mat.node_tree.nodes.get('Principled BSDF').inputs['Base Color'].default_value=mat.diffuse_color
    mat.node_tree.nodes.get('Principled BSDF').inputs['Roughness'].default_value=1
    soil.data.materials.append(mat)
else:
    for obj in plants:obj.location.z-=lo[2]
bpy.context.view_layer.update()
objects=[o for o in bpy.data.objects if o.type=='MESH']
report={'asset':asset,'source_bounds':original_bounds,'output_bounds':bounds(objects),'lods':[],'note':'No rendering or GPU used. Root must visually review in scene.'}
dest=ROOT/asset
for level,ratio in [(0,1.0),(1,.65),(2,.4)]:
    for obj in objects:
        for mod in list(obj.modifiers):obj.modifiers.remove(mod)
        if ratio<1 and len(obj.data.polygons)>300:
            mod=obj.modifiers.new('DistanceLOD','DECIMATE');mod.ratio=ratio;mod.use_collapse_triangulate=True
    deps=bpy.context.evaluated_depsgraph_get();tris=0
    for obj in objects:
        ev=obj.evaluated_get(deps);me=ev.to_mesh();me.calc_loop_triangles();tris+=len(me.loop_triangles);ev.to_mesh_clear()
    path=dest/f'{asset}_LOD{level}.glb'
    bpy.ops.export_scene.gltf(filepath=str(path),export_format='GLB',export_apply=True,export_extras=True)
    report['lods'].append({'file':path.name,'triangles':tris,'bytes':path.stat().st_size})
for obj in objects:
    for mod in list(obj.modifiers):obj.modifiers.remove(mod)
bpy.ops.wm.save_as_mainfile(filepath=str(dest/f'{asset}_master.blend'))
(dest/'geometry_report.json').write_text(json.dumps(report,indent=2))
print('PLANT_COMPLETE',json.dumps(report))
