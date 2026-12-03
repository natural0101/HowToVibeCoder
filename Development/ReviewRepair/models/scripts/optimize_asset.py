import bpy,bmesh,sys,json,math
from pathlib import Path
src,out_path,size,target=sys.argv[sys.argv.index('--')+1:]
size=int(size);target=int(target);out=Path(out_path);out.parent.mkdir(parents=True,exist_ok=True)
bpy.ops.wm.read_factory_settings(use_empty=True);bpy.ops.import_scene.gltf(filepath=src)
meshes=[o for o in bpy.context.scene.objects if o.type=='MESH' and o.visible_get()]
rigs=[o for o in bpy.context.scene.objects if o.type=='ARMATURE']
before=sum(sum(len(p.vertices)-2 for p in o.data.polygons) for o in meshes)
images=set()
for o in meshes:
    for m in o.data.materials:
        if not m:continue
        m.use_backface_culling=True
        if m.use_nodes:
            for n in m.node_tree.nodes:
                if n.type=='TEX_IMAGE' and n.image:images.add(n.image)
for img in images:
    if max(img.size)>size:img.scale(size,size);img.pack()
if target and before>target:
    for o in meshes:
        bpy.context.view_layer.objects.active=o
        bm=bmesh.new();bm.from_mesh(o.data)
        bmesh.ops.remove_doubles(bm,verts=list(bm.verts),dist=0.000005)
        bm.to_mesh(o.data);bm.free()
        mod=o.modifiers.new('DistanceLOD','DECIMATE');mod.ratio=(target-500)/before;mod.use_collapse_triangulate=True
        bpy.ops.object.modifier_apply(modifier=mod.name)
        bpy.ops.object.select_all(action='DESELECT');o.select_set(True)
        if len(o.vertex_groups):
            bpy.ops.object.vertex_group_limit_total(limit=4);bpy.ops.object.vertex_group_normalize_all(lock_active=False)
bpy.ops.object.select_all(action='DESELECT')
for o in meshes+rigs:o.select_set(True)
bpy.ops.export_scene.gltf(filepath=str(out),export_format='GLB',use_selection=True,export_animations=True,export_force_sampling=True)
report={'source':src,'output':str(out),'before_triangles':before,'after_triangles':sum(sum(len(p.vertices)-2 for p in o.data.polygons) for o in meshes),'images':[{'name':i.name,'size':list(i.size)} for i in images],'unweighted':sum(sum(sum(g.weight for g in v.groups)<1e-6 for v in o.data.vertices) for o in meshes if len(o.vertex_groups))}
out.with_suffix('.optimization.json').write_text(json.dumps(report,indent=2));print(json.dumps(report))
