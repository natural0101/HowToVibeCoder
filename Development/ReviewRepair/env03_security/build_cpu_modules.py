"""CPU geometry only. Blender -b -t 2 -P this_file; never calls render or touches project."""
from pathlib import Path
import bpy,bmesh,json,hashlib
ROOT=Path(__file__).parent
OUT=ROOT/'Assets/Models';OUT.mkdir(parents=True,exist_ok=True)
REPORT=[]
def mat(name,rgb,metal,rough,alpha=1):
    m=bpy.data.materials.new(name);m.use_nodes=True;m.use_backface_culling=True
    c=tuple(((v/255+.055)/1.055)**2.4 for v in rgb)+(alpha,)
    m.diffuse_color=c;p=m.node_tree.nodes.get('Principled BSDF')
    p.inputs['Base Color'].default_value=c;p.inputs['Metallic'].default_value=metal;p.inputs['Roughness'].default_value=rough
    p.inputs['Alpha'].default_value=alpha
    if alpha<1:m.surface_render_method='DITHERED'
    return m
def box(name,center,size,material,bevel=.004,segments=2):
    bpy.ops.mesh.primitive_cube_add(size=1,location=center);o=bpy.context.object;o.name=name;o.dimensions=size
    bpy.ops.object.transform_apply(location=False,rotation=False,scale=True);o.data.materials.append(material)
    if bevel:
        b=o.modifiers.new('Manufactured edge radius','BEVEL');b.width=bevel;b.segments=segments
        o.modifiers.new('Face weighted normals','WEIGHTED_NORMAL')
    return o
def wall():
    backing=mat('Gunmetal anodized',(22,27,32),.7,.3) # Existing builder override remains compatible.
    panel=mat('Security cassette powdercoat',(178,190,196),.08,.60)
    edge=mat('Security folded edge metal',(91,105,114),.65,.42)
    # Substrate ends inside closure profiles: never overlap visible coplanar end/top faces.
    box('Structural security wall',(0,0,2.3675),(3.964,.16,4.735),backing,.01)
    # 1m-wide replaceable cassettes on BOTH sides: no exposed blank back of corridor partitions.
    # 18mm vertical /20mm horizontal recessed fixing joints. No applied decals or decorative greebles.
    for side in [-1,1]:
        depth=.08 if side<0 else .02;center=-.12 if side<0 else .09
        for col,x in enumerate([-1.485,-.495,.495,1.485]):
            for row,z in enumerate([.7975,1.9225,3.0475,4.1725]):
                box('Security removable cassette %d %d %d'%(side,col,row),(x,center,z),(.972,depth,1.105),panel,.004)
    # Wrapped end profiles make the partition thickness and finished top legible.
    for side in [-1,1]:
        box('Security end closure',(side*1.991,-.04875,2.4),(.018,.2975,4.8),edge,.003)
    # Exact old envelope: X +/-2, Z0..4.8, depth -0.1975..+0.1 in Blender coordinates.
    box('Security front plinth',(0,-.13875,.1075),(3.964,.1175,.215),edge,.004)
    box('Security rear plinth',(0,.09,.1075),(3.964,.02,.215),edge,.004)
    box('Security top closure',(0,-.04875,4.7675),(3.964,.2975,.065),edge,.004)
def glass_frame(floor):
    # Existing top/bottom rails overlap posts with exactly coplanar front/back faces.
    # Butt the rail ends into the inner post faces; preserve outer bounds, glass, all materials.
    if floor==2:
        clear=mat('Architectural glass',(195,222,222),0,.13,.12);metal=mat('Black anodized frame',(31,37,39),.72,.35)
        box('Laminated glass',(0,0,2.2),(3.86,.025,4.24),clear,.006,3)
        for x in [-1.97,1.97]:box('Facade mullion',(x,0,2.2),(.06,.13,4.4),metal,.006,3)
        for z in [.03,4.37]:box('Facade transom',(0,0,z),(3.88,.13,.06),metal,.005,3)
    else:
        clear=mat('Laminated safety glass',(186,217,225),0,.1,.10);metal=mat('Gunmetal anodized',(22,27,32),.7,.3)
        cyan=mat('Cryogenic status',(69,210,212),0,.24);p=cyan.node_tree.nodes.get('Principled BSDF')
        p.inputs['Emission Color'].default_value=p.inputs['Base Color'].default_value;p.inputs['Emission Strength'].default_value=2.1
        box('Armoured glass',(0,0,1.5),(2.87,.025,2.95),clear,.006,3)
        for x in [-1.47,1.47]:box('Cage post',(x,0,1.5),(.06,.13,3),metal,.005,3)
        for z in [.025,2.975]:box('Cage crossbar',(0,0,z),(2.88,.13,.05),metal,.004,3)
        for x in [-1.35,1.35]:box('Server safety marker',(x,-.074,1.45),(.012,.008,.32),cyan,.002,3)
def export(name,folder):
    objects=[o for o in bpy.context.scene.objects if o.type=='MESH']
    for o in objects:
        bpy.ops.object.select_all(action='DESELECT');o.select_set(True);bpy.context.view_layer.objects.active=o
        for modifier in list(o.modifiers):bpy.ops.object.modifier_apply(modifier=modifier.name)
        if not o.data.uv_layers:raise RuntimeError('Primitive lost UV: '+o.name)
    bpy.ops.object.select_all(action='DESELECT')
    for o in objects:o.select_set(True)
    bpy.context.view_layer.objects.active=objects[0];bpy.ops.object.join();o=bpy.context.object;o.name=name
    bpy.ops.object.transform_apply(location=True,rotation=True,scale=True)
    bm=bmesh.new();bm.from_mesh(o.data);bmesh.ops.recalc_face_normals(bm,faces=list(bm.faces))
    bad=sum(not e.is_manifold for e in bm.edges);bm.to_mesh(o.data);bm.free()
    if bad:raise RuntimeError('Nonmanifold '+name)
    o.data.calc_loop_triangles();low=[min(v.co[i]for v in o.data.vertices)for i in range(3)];high=[max(v.co[i]for v in o.data.vertices)for i in range(3)]
    out=OUT/folder;out.mkdir(exist_ok=True);path=out/(name+'.glb')
    bpy.ops.export_scene.gltf(filepath=str(path),export_format='GLB',use_selection=True,export_apply=True)
    REPORT.append(dict(asset=name,path=str(path),bytes=path.stat().st_size,sha256=hashlib.sha256(path.read_bytes()).hexdigest(),
        triangles=len(o.data.loop_triangles),nonManifoldEdges=bad,uvLayers=len(o.data.uv_layers),blenderBoundsMin=low,blenderBoundsMax=high,
        materials=[m.name for m in o.data.materials],backfaceCulling=all(m.use_backface_culling for m in o.data.materials)))
if __name__=='__main__':
    for name,folder,builder in [('f4_wall','Floor4_CAD',wall),('f2_window_bay','Floor2_CAD',lambda:glass_frame(2)),('f3_server_cage','Floor3_CAD',lambda:glass_frame(3))]:
        bpy.ops.wm.read_factory_settings(use_empty=True);builder();export(name,folder)
    (ROOT/'cpu_geometry_receipt.json').write_text(json.dumps(dict(method='BACKGROUND_CPU_GEOMETRY_NO_RENDER',threads=2,assets=REPORT),indent=2),encoding='utf-8')
    print('CPU_GEOMETRY_COMPLETE',json.dumps(REPORT))
