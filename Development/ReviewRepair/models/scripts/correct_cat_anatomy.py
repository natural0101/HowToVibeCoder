import bpy,json
from pathlib import Path
from mathutils import Vector
root=Path(__file__).parents[1];name='f2_employee_cat_teamlead'
bpy.ops.wm.read_factory_settings(use_empty=True);bpy.ops.import_scene.gltf(filepath=str(root/'backups'/(name+'.glb')));rig=next(o for o in bpy.context.scene.objects if o.type=='ARMATURE');body=next(o for o in bpy.context.scene.objects if o.type=='MESH' and o.visible_get());action=rig.animation_data.action;rig.animation_data.action=None
for pb in rig.pose.bones:pb.matrix_basis.identity()
bpy.context.view_layer.objects.active=rig;rig.select_set(True);bpy.ops.object.mode_set(mode='EDIT')
for b in rig.data.edit_bones:b.use_connect=False
changes={}
def setbone(n,head,tail):
 b=rig.data.edit_bones[n];changes[n]={'before':[list(b.head),list(b.tail)],'after':[head,tail]};b.head=head;b.tail=tail
setbone('Root',(0,0,0),(0,-.07,.374));setbone('Hips',(0,-.07,.374),(0,-.08,.44));setbone('Spine',(0,-.08,.44),(0,-.08,.528));setbone('Chest',(0,-.08,.528),(0,-.10,.682));setbone('Neck',(0,-.10,.682),(0,-.12,.825));setbone('Head',(0,-.12,.825),(0,-.12,.968))
for side,sign in [('Left',1),('Right',-1)]:
 a=(sign*.235,-.095,.72);e=(sign*.315,-.135,.595);w=(sign*.37,-.24,.515);tip=(sign*.43,-.29,.445)
 setbone(side+'Shoulder',(sign*.0275,-.10,.682),a);setbone(side+'UpperArm',a,e);setbone(side+'LowerArm',e,w);setbone(side+'Hand',w,tip)
bpy.ops.object.mode_set(mode='OBJECT');rig.animation_data.action=action;out=root/'candidates/cat_anatomy';out.mkdir(exist_ok=True)
bpy.ops.object.select_all(action='DESELECT');body.select_set(True);rig.select_set(True);bpy.ops.export_scene.gltf(filepath=str(out/(name+'.glb')),export_format='GLB',use_selection=True,export_animations=True,export_force_sampling=True);(out/'anatomy_correction.json').write_text(json.dumps(changes,indent=2));print('CAT_ANATOMY_CORRECTED')
