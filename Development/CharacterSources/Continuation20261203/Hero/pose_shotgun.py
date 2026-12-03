"""CPU pose proof: actual shotgun + two-bone arms + anatomical finger articulation.
Uses measured FPS grip direction reference, never copies/warps its hand contour.
"""
from pathlib import Path
import bpy,json,math,hashlib
from mathutils import Vector as V,Matrix,Quaternion
from mathutils.bvhtree import BVHTree
S=Path(__file__).parent;G=S/'grip_candidate'
# Load the measured source pose definitions, stopping before any export or mesh work.
reference=S.parent/'grips/build_grip.py';code=reference.read_text().split('# Compress only sub-millimetre')[0]
code=code[code.index("J=g['JOINT']"):]
source=Path(r'C:/Users/se-20/.gemini/antigravity/scratch/HowToVibeCoder/generate_anatomy.py')
g={'__file__':str(source),'__name__':'pose_reference'};exec(compile(source.read_text(),str(source),'exec'),g)
scope={'g':g,'math':math,'Matrix':Matrix,'V':V,'Quaternion':Quaternion};exec(compile(code,str(reference),'exec'),scope)
refs={s:scope['new_grip']('fps_shotgun',s)[0] for s in ['l','r']}
J=scope['J'];A=scope['A'];T=scope['T'];C=Matrix.Rotation(math.pi/2,3,'X')
bpy.ops.wm.open_mainfile(filepath=str(G/'Hero_Fingers.blend'))
rig=bpy.data.objects['Armature'];d=json.loads((S/'finger_anatomy.json').read_text());j=d['joints']
digits=['Thumb','Index','Middle','Ring','Little'];refdigits=['thumb','index','middle','ring','pinky'];segments=['Proximal','Intermediate','Distal']
def frame(f,a):
 f=f.normalized();a=(a-f*a.dot(f)).normalized();return Matrix((f,a,f.cross(a))).transposed()
def current(short,name):return V(j[name+'.'+short][0])
def weapon_point(q):return C@(A.inverted()@(q-T))
weaponMatrix=Matrix.Translation(V((-.04,-.16,1.30)))@Matrix.Rotation(math.pi,4,'Z')
def setbone(name,head,rotation):
 b=rig.pose.bones[name];b.matrix=Matrix.Translation(head)@rotation.to_4x4();bpy.context.view_layer.update()
def ik(side,goal):
 upper=rig.pose.bones[side+'UpperArm'];lower=rig.pose.bones[side+'LowerArm'];hand=rig.pose.bones[side+'Hand'];sh=upper.head.copy()
 l1=rig.data.bones[side+'UpperArm'].length;l2=rig.data.bones[side+'LowerArm'].length;delta=goal-sh;dist=delta.length
 assert abs(l1-l2)+.001<dist<l1+l2-.001,('Unreachable wrist',side,dist,l1+l2)
 direction=delta.normalized();hint=V((.28 if side=='Left' else -.28,.08,-.45));bend=(hint-direction*hint.dot(direction)).normalized()
 along=(l1*l1+dist*dist-l2*l2)/(2*dist);elbow=sh+direction*along+bend*math.sqrt(max(0,l1*l1-along*along))
 for name,p,q in [(side+'UpperArm',sh,elbow),(side+'LowerArm',elbow,goal)]:
  rest=rig.data.bones[name];rot=(rest.tail_local-rest.head_local).rotation_difference(q-p).to_matrix()@rest.matrix_local.to_3x3();setbone(name,p,rot)
profile={'weapon':'SawedOff','heroAnchorUnity':[.04,1.30,.16],'weaponYawDegrees':180,'hands':[],'fingerDeltas':[]}
# Blender->Unity world vector, including glTFast's x reflection.
U=Matrix(((-1,0,0),(0,0,1),(0,-1,0)))
def unityquat(rot):
 q=(U@rot@U.inverted()).to_quaternion();return {'x':q.x,'y':q.y,'z':q.z,'w':q.w}
for short,long,rs in [('L','Left','l'),('R','Right','r')]:
 ts=refs[rs];wr=current(short,'wrist');mid=current(short,'finger3-1');index=current(short,'finger2-1');little=current(short,'finger5-1')
 sourceFrame=frame(mid-wr,index-little)
 refFrame=frame(J[rs+'-finger-3-1']-J[rs+'-hand'],J[rs+'-finger-2-1']-J[rs+'-finger-5-1'])
 targetFrame=C@(A.inverted()@ts['hand_'+rs][2])@refFrame
 handChange=targetFrame@sourceFrame.transposed();wrist=weapon_point(ts['hand_'+rs][1]);handRotation=handChange@rig.data.bones[long+'Hand'].matrix_local.to_3x3()
 worldWrist=weaponMatrix@wrist;ik(long,worldWrist);setbone(long+'Hand',worldWrist,weaponMatrix.to_3x3()@handRotation)
 refAway=(J[rs+'-finger-3-1']-J[rs+'-hand']).cross(J[rs+'-finger-2-1']-J[rs+'-finger-5-1']).normalized()
 if rs=='l':refAway=-refAway
 heroAway=(mid-wr).cross(index-little).normalized()
 if short=='L':heroAway=-heroAway
 for fi,(digit,refdigit) in enumerate(zip(digits,refdigits),1):
  root=wrist+handChange@(current(short,f'finger{fi}-1')-wr)
  for k,segment in enumerate(segments,1):
   name=long+digit+segment;bone=rig.data.bones[name];refDelta=J[f'{rs}-finger-{fi}-{k+1}']-J[f'{rs}-finger-{fi}-{k}'];refRot=A.inverted()@ts[f'{refdigit}_{k:02}_{rs}'][2]
   goalFrame=frame(C@(refRot@refDelta),C@(refRot@refAway));sourceFrame=frame(bone.tail_local-bone.head_local,heroAway)
   change=goalFrame@sourceFrame.transposed();rotation=change@bone.matrix_local.to_3x3()
   setbone(name,weaponMatrix@root,weaponMatrix.to_3x3()@rotation)
   root+=change@(bone.tail_local-bone.head_local)
  
 wp=U@wrist
 profile['hands'].append({'side':long,'positionWeaponUnity':{'x':wp.x,'y':wp.y,'z':wp.z},'rotationWeaponUnity':unityquat(handRotation)})
for b in rig.pose.bones:
 if any(digit in b.name for digit in digits):
  q=b.matrix_basis.to_quaternion()
  # Local glTF node quaternion -> Unity quaternion (NodeExtension.cs).
  profile['fingerDeltas'].append({'bone':b.name,'rotation':{'x':q.x,'y':-q.y,'z':-q.z,'w':q.w}})
weapon=Path(r'C:/Users/se-20/.gemini/antigravity/scratch/HowToVibeCoder_Unity/Assets/Models/Weapons/weapon_shotgun_90s.glb')
before=set(bpy.data.objects);bpy.ops.import_scene.gltf(filepath=str(weapon));gunobs=[o for o in set(bpy.data.objects)-before if o.type=='MESH']
verts=[];faces=[]
for o in gunobs:
 o.matrix_world=weaponMatrix@o.matrix_world;off=len(verts);verts.extend(o.matrix_world@v.co for v in o.data.vertices);faces.extend(tuple(off+i for i in f.vertices) for f in o.data.polygons)
tree=BVHTree.FromPolygons(verts,faces);contacts=[];deps=bpy.context.evaluated_depsgraph_get()
for short in ['L','R']:
 o=bpy.data.objects['MODULE_Hand_'+short];eo=o.evaluated_get(deps);me=eo.to_mesh();near=0;deep=0;maxdeep=0
 for v in me.vertices:
  p=eo.matrix_world@v.co;q,n,_,dist=tree.find_nearest(p)
  if dist<.003:near+=1
  if (p-q).dot(n)<0 and .002<dist<.03:deep+=1;maxdeep=max(maxdeep,dist)
 contacts.append({'side':short,'verticesWithin3mm':near,'suspectedPenetratingVerticesOver2mm':deep,'maxSuspectedDepth':maxdeep})
 eo.to_mesh_clear()
profile['contactAudit']=contacts;profile['weaponSHA']=hashlib.sha256(weapon.read_bytes()).hexdigest()
profile['status']='CPU_POSE_PROTOTYPE_REQUIRES_ROOT_VISUAL_AND_CONTACT_REVIEW'
(G/'ShotgunGripProfile.json').write_text(json.dumps(profile,indent=2))
bpy.ops.wm.save_as_mainfile(filepath=str(G/'Hero_ShotgunPose.blend'))
print('SHOTGUN_POSE_PREPARED',json.dumps(contacts))
