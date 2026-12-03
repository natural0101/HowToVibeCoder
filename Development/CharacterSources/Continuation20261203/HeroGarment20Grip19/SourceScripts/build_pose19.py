"""Translate the weapon and both grip frames; solve the two anatomical arm chains."""
from pathlib import Path
import bpy,json,math
from mathutils import Vector,Matrix
O=Path(__file__).parent
bpy.ops.wm.open_mainfile(filepath=str(O/'Hero_Garment18_Neutral.blend'))
rig=bpy.data.objects['Armature'];rig.animation_data_clear()
basis=json.loads((O.parent/'hero_grip_v16/contact_receipt.json').read_text())['boneBasis']
for bone in rig.pose.bones:bone.matrix_basis=Matrix(basis[bone.name])
bpy.context.view_layer.update()
delta=Vector((0,-.14,0));gun=bpy.data.objects['Shotgun_SawedOff_90s'];gun_old=gun.matrix_world.copy()
old={b.name:b.matrix.copy() for b in rig.pose.bones};report={}
for prefix in ['Left','Right']:
    upper=rig.pose.bones[prefix+'UpperArm'];lower=rig.pose.bones[prefix+'LowerArm'];hand=rig.pose.bones[prefix+'Hand']
    s=old[upper.name].translation;e=old[lower.name].translation;w=old[hand.name].translation;target=w+delta
    a=(e-s).length;b=(w-e).length;distance=(target-s).length
    assert abs(a-b)+.002<distance<a+b-.002,(prefix,distance,a,b)
    axis=(target-s).normalized();outward=Vector((1 if prefix=='Left' else -1,0,-.8));pole=outward-axis*outward.dot(axis)
    if pole.length<1e-5:pole=Vector((1 if prefix=='Left' else -1,0,-1))-axis*axis.dot(Vector((1 if prefix=='Left' else -1,0,-1)))
    pole.normalize();along=(a*a-b*b+distance*distance)/(2*distance);height=math.sqrt(max(0,a*a-along*along))
    elbow=s+axis*along+pole*height
    um=(e-s).rotation_difference(elbow-s).to_matrix().to_4x4()@old[upper.name];um.translation=s
    upper.matrix=um;bpy.context.view_layer.update()
    lm=(w-e).rotation_difference(target-elbow).to_matrix().to_4x4()@old[lower.name];lm.translation=elbow
    lower.matrix=lm;bpy.context.view_layer.update()
    hm=old[hand.name].copy();hm.translation=target;hand.matrix=hm;bpy.context.view_layer.update()
    assert (hand.matrix.translation-target).length<1e-6
    report[prefix]={'shoulder':list(s),'elbow':list(elbow),'wrist':list(target),'wristDelta':list(hand.matrix.translation-w),'lengths':[a,b],'elbowBendDegrees':math.degrees(math.acos(max(-1,min(1,(elbow-s).normalized().dot((target-elbow).normalized())))))}
gun.matrix_world=Matrix.Translation(delta)@gun_old;gun.hide_render=False
new_basis={b.name:list(map(list,b.matrix_basis)) for b in rig.pose.bones}
unchanged_fingers=[b.name for b in rig.pose.bones if any(t in b.name for t in ['Thumb','Index','Middle','Ring','Little'])]
assert all(max(abs(x-y) for ra,rb in zip(new_basis[n],basis[n]) for x,y in zip(ra,rb))<1e-5 for n in unchanged_fingers)
bpy.ops.wm.save_as_mainfile(filepath=str(O/'Hero_Garment19_Shotgun.blend'))
result={'status':'IK_CANDIDATE_STRESS_AND_ROOT_VISUAL_PENDING','weaponTranslation':list(delta),'weaponOriginalWorldMatrix':list(map(list,gun_old)),'weaponWorldMatrix':list(map(list,gun.matrix_world)),'hands':report,'boneBasis':new_basis,'fingersUnchanged':True}
(O/'pose19_receipt.json').write_text(json.dumps(result,indent=2));print(json.dumps({k:v for k,v in result.items() if k!='boneBasis'}))
