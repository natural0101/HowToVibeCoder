from pathlib import Path
import bpy,json,math,hashlib,struct
O=Path(__file__).parent
expected=json.loads((O/'contact_receipt.json').read_text())['boneBasis']
bpy.ops.wm.open_mainfile(filepath=str(O/'Hero_SupportGrip_ContactPreview.blend'))
rig=bpy.data.objects['Armature'];sc=bpy.context.scene
assert rig.animation_data is None
errors=[]
for frame in [1,2,1]:
    sc.frame_set(frame);errors.append(max(abs(b.matrix_basis[i][j]-expected[b.name][i][j]) for b in rig.pose.bones for i in range(4) for j in range(4)))
assert max(errors)<1e-6,errors
def digest(ob):
    h=hashlib.sha256()
    for row in ob.matrix_world:h.update(struct.pack('<4f',*row))
    for v in ob.data.vertices:
        h.update(struct.pack('<3f',*v.co))
        for g in v.groups:h.update(struct.pack('<if',g.group,g.weight))
    for p in ob.data.polygons:h.update(str(tuple(p.vertices)).encode())
    return h.hexdigest()
protected=json.loads((O/'grip_build.json').read_text())['protectedMeshHashes']
assert all(digest(bpy.data.objects[n])==h for n,h in protected.items())
forearm=(rig.pose.bones['LeftLowerArm'].tail-rig.pose.bones['LeftLowerArm'].head).normalized();palm=(rig.pose.bones['LeftMiddleProximal'].head-rig.pose.bones['LeftHand'].head).normalized()
angle=math.degrees(forearm.angle(palm))
r={'pass':True,'scope':'Persistence, exact rest geometry/skin and weapon transform; not visual acceptance','reloadAndFrames':[1,2,1],'maxPoseBasisDelta':max(errors),'activeAction':False,'originalReviewActionRetained':bool(bpy.data.actions.get('Shotgun_Equipped_Review')),'meshGeometryWeightsVerified':len(protected),'wristForearmToPalmDegrees':angle,'candidateSHA256':hashlib.sha256((O/'Hero_SupportGrip_ContactPreview.blend').read_bytes()).hexdigest()}
(O/'reload_verification.json').write_text(json.dumps(r,indent=2));print(json.dumps(r))
