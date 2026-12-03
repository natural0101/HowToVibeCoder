"""Verify preserved grip frames and deformed hand contact vertices numerically."""
from pathlib import Path
import bpy,json
from mathutils import Vector,Matrix
O=Path(__file__).parent
def snapshot(path,pose=None):
    bpy.ops.wm.open_mainfile(filepath=str(path));rig=bpy.data.objects['Armature']
    if pose:
        rig.animation_data_clear()
        for bone in rig.pose.bones:bone.matrix_basis=Matrix(pose['boneBasis'][bone.name])
        bpy.data.objects['Shotgun_SawedOff_90s'].matrix_world=Matrix(pose['weaponWorldMatrix'])
    bpy.context.view_layer.update();deps=bpy.context.evaluated_depsgraph_get();meshes={}
    for side in ['L','R']:
        ob=bpy.data.objects['MODULE_Hand_'+side];ev=ob.evaluated_get(deps);me=ev.to_mesh()
        meshes[side]={'positions':[ev.matrix_world@v.co for v in me.vertices],'weights':[{ob.vertex_groups[g.group].name:g.weight for g in v.groups} for v in ob.data.vertices]}
        ev.to_mesh_clear()
    return {'meshes':meshes,'bones':{b.name:b.matrix.copy() for b in rig.pose.bones},'gun':bpy.data.objects['Shotgun_SawedOff_90s'].matrix_world.copy()}
old=snapshot(O.parent/'hero_grip_v16/Hero_SupportGrip_ContactPreview.blend')
pose=json.loads((O/'pose19_receipt.json').read_text());new=snapshot(O/'Hero_Garment19_Neutral.blend',pose);delta=Vector(pose['weaponTranslation'])
rows={}
for side in ['L','R']:
    before=old['meshes'][side];after=new['meshes'][side]
    assert before['weights']==after['weights']
    errors=[(q-p-delta).length for p,q in zip(before['positions'],after['positions'])]
    digits=[i for i,w in enumerate(before['weights']) if sum(value for name,value in w.items() if any(d in name for d in ['Thumb','Index','Middle','Ring','Little']))>.99]
    rigid=[i for i,w in enumerate(before['weights']) if sum(value for name,value in w.items() if name.endswith('Hand') or any(d in name for d in ['Thumb','Index','Middle','Ring','Little']))>1-1e-7]
    rows[side]={'vertices':len(errors),'mostlyDigitVertices':len(digits),'maximumMostlyDigitDifference':max(errors[i] for i in digits),'rigidHandVertices':len(rigid),'maximumRigidHandDifference':max(errors[i] for i in rigid),'maximumWholeHandDifference':max(errors)}
    print(side,json.dumps(rows[side]))
    assert rows[side]['maximumRigidHandDifference']<2e-6
bone_errors={}
for name,m in old['bones'].items():
    if name.endswith('Hand') or any(d in name for d in ['Thumb','Index','Middle','Ring','Little']):
        expected=Matrix.Translation(delta)@m;bone_errors[name]=max(abs(expected[i][j]-new['bones'][name][i][j]) for i in range(4) for j in range(4))
print('Bone frame error',max(bone_errors.values()))
assert max(bone_errors.values())<2e-6
report={'pass':True,'gripFrames':bone_errors,'hands':rows,'weaponRigidDelta':list(delta),'scope':'Both wrist/finger frames and purely hand-weighted vertices preserve rigid contact. Blended wrist and mostly-finger vertices have measured changes; sleeve/wrist transition requires pixels.'}
(O/'pose19_contact_preservation.json').write_text(json.dumps(report,indent=2));print(json.dumps(report))
