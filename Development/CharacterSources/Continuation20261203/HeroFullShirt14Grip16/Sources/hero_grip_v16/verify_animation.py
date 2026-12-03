from pathlib import Path
import bpy,json,hashlib
from mathutils.bvhtree import BVHTree
O=Path(__file__).parent;P=O.parents[1]/'ShotgunPose'
bpy.ops.wm.open_mainfile(filepath=str(O/'Hero_SupportGrip_ContactPreview.blend'));bpy.context.scene.frame_set(1)
rig=bpy.data.objects['Armature'];rw=rig.matrix_world.copy();deltas={b.name:rw@b.matrix@b.bone.matrix_local.inverted()@rw.inverted() for b in rig.pose.bones}
trees={};bounds={};deps=bpy.context.evaluated_depsgraph_get()
for ob in bpy.data.objects:
    if ob.type!='MESH' or not ob.name.startswith('MODULE_'):continue
    ev=ob.evaluated_get(deps);me=ev.to_mesh();trees[ob.name]=BVHTree.FromPolygons([ev.matrix_world@v.co for v in me.vertices],[tuple(p.vertices) for p in me.polygons]);ev.to_mesh_clear();bound=0
    for v in ob.data.vertices:
        co=ob.matrix_world@v.co;ws={ob.vertex_groups[g.group].name:g.weight for g in v.groups};out={n:w for n,w in ws.items() if w>.0001};total=sum(out.values());out={n:w/total for n,w in out.items()}
        bound=max(bound,sum(abs(out.get(n,0)-w)*(deltas[n]@co-co).length for n,w in ws.items()))
    bounds[ob.name]=bound
bpy.ops.wm.read_factory_settings(use_empty=True);bpy.ops.import_scene.gltf(filepath=str(P/'Hero_SupportGrip16_Animated.glb'));bpy.context.scene.frame_set(1);bpy.context.view_layer.update()
rigs=[o for o in bpy.data.objects if o.type=='ARMATURE'];assert len(rigs)==1 and len(rigs[0].data.bones)==49
rig=rigs[0];assert rig.animation_data and rig.animation_data.action
shapes={b.custom_shape for b in rig.pose.bones if b.custom_shape};deps=bpy.context.evaluated_depsgraph_get();rows=[]
for ob in bpy.data.objects:
    if ob.type!='MESH' or ob in shapes:continue
    assert ob.name in trees,ob.name
    ev=ob.evaluated_get(deps);me=ev.to_mesh();err=max(trees[ob.name].find_nearest(ev.matrix_world@v.co)[3] for v in me.vertices);ev.to_mesh_clear()
    assert err<bounds[ob.name]+.000005,(ob.name,err,bounds[ob.name])
    rows.append({'module':ob.name,'maxPosedSurfaceErrorM':err,'exporterPruningBoundM':bounds[ob.name]})
assert len(rows)==len(trees)==33
r={'pass':True,'scope':'GLTFanimationimport/frame1 against frozen candidate surfaces','modules':rows,'moduleCount':33,'bones':49,'activeImportedAction':rig.animation_data.action.name,'maxSurfaceErrorM':max(x['maxPosedSurfaceErrorM'] for x in rows),'GLBSHA256':hashlib.sha256((P/'Hero_SupportGrip16_Animated.glb').read_bytes()).hexdigest()}
(P/'animation_roundtrip.json').write_text(json.dumps(r,indent=2));print(json.dumps({k:v for k,v in r.items() if k!='modules'}))
