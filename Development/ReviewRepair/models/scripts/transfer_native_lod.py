import bpy,sys,json
from pathlib import Path
from mathutils import Vector
raw,master,outpath=sys.argv[sys.argv.index('--')+1:];out=Path(outpath).resolve();out.parent.mkdir(parents=True,exist_ok=True)
bpy.ops.wm.read_factory_settings(use_empty=True);bpy.ops.import_scene.gltf(filepath=str(Path(master).resolve()))
rig=next(o for o in bpy.context.scene.objects if o.type=='ARMATURE');highs=[o for o in bpy.context.scene.objects if o.type=='MESH' and o.visible_get()];action=rig.animation_data.action if rig.animation_data else None
if rig.animation_data:rig.animation_data.action=None
for pb in rig.pose.bones:pb.matrix_basis.identity()
rig.data.pose_position='REST';bpy.context.view_layer.update()
def bounds(obs):
 c=[o.matrix_world@v.co for o in obs for v in o.data.vertices];return Vector([min(p[i] for p in c) for i in range(3)]),Vector([max(p[i] for p in c) for i in range(3)])
mn,mx=bounds(highs);before=set(bpy.context.scene.objects);bpy.ops.import_scene.gltf(filepath=str(Path(raw).resolve()));lows=[o for o in bpy.context.scene.objects if o not in before and o.type=='MESH'];bpy.ops.object.select_all(action='DESELECT')
for ob in lows:ob.select_set(True)
bpy.context.view_layer.objects.active=lows[0];bpy.ops.object.join();low=bpy.context.object;low.name=out.stem+'_Body';bpy.ops.object.transform_apply(location=False,rotation=True,scale=True)
a,b=bounds([low]);s=(mx.z-mn.z)/(b.z-a.z);low.scale*=s;bpy.ops.object.transform_apply(location=False,rotation=True,scale=True);a,b=bounds([low]);low.location+=Vector(((mn.x+mx.x-a.x-b.x)/2,(mn.y+mx.y-a.y-b.y)/2,mn.z-a.z));bpy.ops.object.transform_apply(location=True,rotation=False,scale=False)
# Join multiple master parts so nearest-surface interpolation uses every garment.
bpy.ops.object.select_all(action='DESELECT')
for ob in highs:ob.select_set(True)
bpy.context.view_layer.objects.active=highs[0];bpy.ops.object.join();high=bpy.context.object
for group in high.vertex_groups:low.vertex_groups.new(name=group.name)
bpy.ops.object.select_all(action='DESELECT');low.select_set(True);bpy.context.view_layer.objects.active=low
transfer=low.modifiers.new('MasterSkinWeights','DATA_TRANSFER');transfer.object=high;transfer.use_vert_data=True;transfer.data_types_verts={'VGROUP_WEIGHTS'};transfer.vert_mapping='POLYINTERP_NEAREST';bpy.ops.object.modifier_apply(modifier=transfer.name)
bpy.ops.object.vertex_group_limit_total(limit=4);bpy.ops.object.vertex_group_normalize_all(lock_active=False)
mod=low.modifiers.new('Armature','ARMATURE');mod.object=rig
for f in low.data.polygons:f.use_smooth=True
for mat in low.data.materials:mat.use_backface_culling=True
for im in bpy.data.images:
 if im.name not in {'Render Result','Viewer Node'} and max(im.size)>1024:im.scale(1024,1024);im.pack()
bpy.data.objects.remove(high,do_unlink=True);rig.data.pose_position='POSE'
if action:rig.animation_data.action=action
bpy.ops.object.select_all(action='DESELECT');low.select_set(True);rig.select_set(True)
bpy.ops.wm.save_as_mainfile(filepath=str(out.with_suffix('.blend')));bpy.ops.export_scene.gltf(filepath=str(out),export_format='GLB',use_selection=True,export_animations=True,export_force_sampling=True)
print('NATIVE_LOD_TRANSFER',json.dumps({'triangles':sum(len(f.vertices)-2 for f in low.data.polygons),'unweighted':sum(sum(g.weight for g in v.groups)<1e-5 for v in low.data.vertices),'source':raw,'master':master}))
