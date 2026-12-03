"""Anatomical support grip using rigid palm and preserved-length finger chains."""
from pathlib import Path
import bpy,json,math,hashlib,struct
from mathutils import Vector as V,Matrix
O=Path(__file__).parent
bpy.ops.wm.open_mainfile(filepath=str(O.parent/'hero_fullshirt_v14/Hero_ModularShirt_Preview.blend'))
sc=bpy.context.scene;sc.frame_set(1);rig=bpy.data.objects['Armature'];gun=bpy.data.objects['Shotgun_SawedOff_90s'];gm=gun.matrix_world.copy();gi=gm.inverted()
# Preserve the inherited review action as source data, but prevent it from
# overriding the authored candidate on load or frame changes.
source_action=rig.animation_data.action if rig.animation_data else None
if source_action:source_action.use_fake_user=True
rig.animation_data_clear()
def digest(ob):
    h=hashlib.sha256()
    for row in ob.matrix_world:h.update(struct.pack('<4f',*row))
    for v in ob.data.vertices:
        h.update(struct.pack('<3f',*v.co))
        for g in v.groups:h.update(struct.pack('<if',g.group,g.weight))
    for p in ob.data.polygons:h.update(str(tuple(p.vertices)).encode())
    return h.hexdigest()
protected={o.name:digest(o) for o in bpy.data.objects if o.type=='MESH'}
def frame(f,a):
    f=f.normalized();a=(a-f*a.dot(f)).normalized();return Matrix((f,a,f.cross(a))).transposed()
def setbone(name,head,rotation):
    rig.pose.bones[name].matrix=Matrix.Translation(head)@rotation.to_4x4();bpy.context.view_layer.update()
def ik(goal):
    upper=rig.pose.bones['LeftUpperArm'];lower=rig.pose.bones['LeftLowerArm'];sh=upper.head.copy();l1=rig.data.bones[upper.name].length;l2=rig.data.bones[lower.name].length
    delta=goal-sh;dist=delta.length;direction=delta.normalized();hint=V((.28,.08,-.45));bend=(hint-direction*hint.dot(direction)).normalized();along=(l1*l1+dist*dist-l2*l2)/(2*dist)
    assert abs(l1-l2)<dist<l1+l2
    elbow=sh+direction*along+bend*math.sqrt(l1*l1-along*along)
    for name,p,q in [(upper.name,sh,elbow),(lower.name,elbow,goal)]:
        rest=rig.data.bones[name];rot=(rest.tail_local-rest.head_local).rotation_difference(q-p).to_matrix()@rest.matrix_local.to_3x3();setbone(name,p,rot)
resthand=rig.data.bones['LeftHand'];wr=resthand.head_local.copy();mid=rig.data.bones['LeftMiddleProximal'].head_local.copy();index=rig.data.bones['LeftIndexProximal'].head_local.copy();little=rig.data.bones['LeftLittleProximal'].head_local.copy()
source=frame(mid-wr,index-little)
target=frame(V((.75,.65,.10)),V((-.65,.75,0)))
change=target@source.transposed()
# Place middle MCP beneath the fore-end; rigid palm size stays anatomical.
middle_goal=V((.008,.146,-.049));wrist=middle_goal-change@(mid-wr)
ik(gm@wrist);setbone('LeftHand',gm@wrist,gm.to_3x3()@change@resthand.matrix_local.to_3x3())
segments=['Proximal','Intermediate','Distal'];paths=[]
for digit in ['Index','Middle','Ring','Little']:
    first=rig.data.bones['Left'+digit+'Proximal'];root=wrist+change@(first.head_local-wr);points=[root.copy()]
    # All four digits wrap around the same fore-end in a coherent flexion plane.
    # Tangents rotate smoothly upwards and back, never pull individual vertices.
    angles={'Index':[0,45,95],'Middle':[30,70,120],'Ring':[40,80,120],'Little':[40,70,100]}[digit]
    for segment,angle in zip(segments,angles):
        name='Left'+digit+segment;bone=rig.data.bones[name]
        tangent=V((math.cos(math.radians(angle)),0,math.sin(math.radians(angle))))
        restdir=bone.tail_local-bone.head_local
        # Preserve the palm's roll, then rotate the actual bone direction onto tangent.
        initial=change@restdir;rotation=initial.rotation_difference(tangent).to_matrix()@change@bone.matrix_local.to_3x3()
        setbone(name,gm@root,gm.to_3x3()@rotation);root+=tangent*bone.length;points.append(root.copy())
    paths.append({'digit':digit,'gunPoints':[list(p) for p in points]})
# Thumb opposes the four fingers along the other side of the fore-end.
first=rig.data.bones['LeftThumbProximal'];root=wrist+change@(first.head_local-wr);points=[root.copy()]
for segment,tangent in zip(segments,[V((.60,.70,.38)),V((.25,.78,.58)),V((.05,.98,.15))]):
    name='LeftThumb'+segment;bone=rig.data.bones[name];tangent.normalize();initial=change@(bone.tail_local-bone.head_local)
    rotation=initial.rotation_difference(tangent).to_matrix()@change@bone.matrix_local.to_3x3();setbone(name,gm@root,gm.to_3x3()@rotation);root+=tangent*bone.length;points.append(root.copy())
paths.append({'digit':'Thumb','gunPoints':[list(p) for p in points]})
assert gun.matrix_world==gm
assert all(digest(bpy.data.objects[n])==h for n,h in protected.items())
length_error=max(abs(b.length-b.bone.length) for b in rig.pose.bones)
assert length_error<1e-6
bpy.ops.wm.save_as_mainfile(filepath=str(O/'Hero_SupportGrip_Preview.blend'))
r={'status':'ANATOMICAL_CHAIN_CANDIDATE_CPU_PENDING_CONTACT_AND_VISUAL','wristGun':list(wrist),'fingerPaths':paths,'boneLengthMaxError':length_error,'meshGeometryWeightsUnchanged':True,'weaponMatrixUnchanged':True,'protectedMeshHashes':protected,'boneBasis':{b.name:[list(r) for r in b.matrix_basis] for b in rig.pose.bones}}
(O/'grip_build.json').write_text(json.dumps(r,indent=2));print(json.dumps({k:v for k,v in r.items() if k not in ['protectedMeshHashes','boneBasis']}))
