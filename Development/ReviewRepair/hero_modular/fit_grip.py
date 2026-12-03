"""Bounded CPU rigid wrist / articulated finger fit. No vertex editing or rendering."""
from pathlib import Path
import bpy,json,math,time,numpy as np
from mathutils import Vector,Matrix,Quaternion
from mathutils.bvhtree import BVHTree
S=Path(__file__).parent;G=S/'grip_candidate';start=time.monotonic()
side='Left';short=side[0]
inp=G/'Hero_ShotgunFit_v3_Right.blend'
bpy.ops.wm.open_mainfile(filepath=str(inp));rig=bpy.data.objects['Armature']
gun=bpy.data.objects['Shotgun_SawedOff_90s'];vs=[gun.matrix_world@v.co for v in gun.data.vertices];tree=BVHTree.FromPolygons(vs,[tuple(f.vertices) for f in gun.data.polygons])
o=bpy.data.objects['MODULE_Hand_'+short];digits=['Thumb','Index','Middle','Ring','Little'];segments=['Proximal','Intermediate','Distal']
names=[side+'Hand']+[side+d+s for d in digits for s in segments];names.append(side+'LowerArm');idx={n:i for i,n in enumerate(names)}
base=[np.array(rig.pose.bones[n].matrix) for n in names];rest=[np.array(rig.data.bones[n].matrix_local) for n in names];invrest=np.linalg.inv(rest)
parents=[-1]+[0 if k==0 else 1+di*3+k-1 for di in range(5) for k in range(3)]+[-1]
local=[base[0]]+[np.linalg.inv(base[parents[i]])@base[i] for i in range(1,16)]+[base[-1]]
# Deterministic dense sampling includes every third vertex; full mesh audited after fit.
ids=np.arange(0,len(o.data.vertices));xyz=np.array([list(o.data.vertices[int(i)].co)+[1] for i in ids]);weights=np.zeros((len(ids),len(names)))
for vi,i in enumerate(ids):
 for group in o.data.vertices[int(i)].groups:
  name=o.vertex_groups[group.group].name
  if name in idx:weights[vi,idx[name]]=group.weight
dominant=np.argmax(weights,axis=1);digitids=[[i for i in range(len(ids)) if 1+di*3<=dominant[i]<=3+di*3] for di in range(5)]
tipids=[np.where(dominant==3+di*3)[0] for di in range(5)]
def rot(axis,angle):
 return np.array(Quaternion(Vector(axis),float(angle)).to_matrix().to_4x4())
jd=json.loads((S/'finger_anatomy.json').read_text())['joints'];w=Vector(jd['wrist.'+short][0]);middle=Vector(jd['finger3-1.'+short][0]);ind=Vector(jd['finger2-1.'+short][0]);little=Vector(jd['finger5-1.'+short][0]);dorsal=(middle-w).cross(ind-little).normalized()
axes={}
for i,n in enumerate(names[1:16],1):
 bone=rig.data.bones[n];direction=(bone.tail_local-bone.head_local).normalized();inverse=bone.matrix_local.to_3x3().inverted();axes[i]=(inverse@direction.cross(dorsal).normalized(),inverse@dorsal,inverse@direction)
def matrices(x):
 out=[base[0]@rot((1,0,0),x[48])@rot((0,1,0),x[49])@rot((0,0,1),x[50])];out[0][:3,3]+=x[:3]
 for i in range(1,16):
  a=x[3+(i-1)*3:6+(i-1)*3];out.append(out[parents[i]]@local[i]@rot(axes[i][0],a[0])@rot(axes[i][1],a[1])@rot(axes[i][2],a[2]))
 out.append(base[-1]);return np.array(out)
def evalpose(x,full=False):
 mats=matrices(x);trans=mats@invrest
 points=np.einsum('vbi,vb->vi',np.einsum('bij,vj->vbi',trans,xyz),weights)[:,:3]
 signed=[]
 for p in points:
  q,n,_,dist=tree.find_nearest(Vector(p));signed.append(-dist if (Vector(p)-q).dot(n)<0 else dist)
 signed=np.array(signed);neg=np.maximum(0,.0007-signed)
 # Deep collisions are expensive. Each finger pad approaches independently.
 loss=3000*np.mean(neg**2)+200*np.max(neg)**2
 for indices in tipids:
  dis=np.abs(signed[indices]);low=np.sort(dis)[:max(5,len(dis)//8)];loss+=.75*np.mean((low-.0013)**2)
 palm=np.abs(signed[dominant==0]);loss+=.6*np.mean(np.sort(palm)[:30]**2)
 loss+=.02*np.sum(x[:3]**2)+.0000006*np.sum(x[3:]**2)
 if full:return loss,mats,signed
 return loss
x=np.zeros(51);best=evalpose(x);history=[best];calls=1
import itertools
for offset in itertools.product([-.015,0,.015],[-.015,0,.015],[-.025,-.02,-.015,-.01,-.005,0,.005,.01,.015]):
 q=np.zeros(51);q[:3]=offset;value=evalpose(q);calls+=1
 if value<best:x=q;best=value
# Wrist first: move the complete anatomical hand, preserving its geometry.
for step in [.008,.004,.002,.001]:
 for repeat in range(3):
  changed=False
  for k in range(3):
   for sign in [-1,1]:
    q=x.copy();q[k]+=sign*step
    if abs(q[k])>.03:continue
    value=evalpose(q);calls+=1
    if value<best:x=q;best=value;changed=True
  if not changed:break
# Anatomical proximal joints can abduct; intermediate and distal have flexion only.
params=[48,49,50]+[3+(i-1)*3+a for i in range(1,16) for a in ([0,1] if (i-1)%3==0 else [0])]
for deg in [20,10,5,2,1]:
 for repeat in range(3):
  for k in params+[0,1,2]:
   if time.monotonic()-start>95:break
   step=math.radians(deg) if k>=3 else .0015
   for sign in [-1,1]:
    q=x.copy();q[k]+=sign*step
    limit=.03 if k<3 else math.radians(30 if k>=48 else (80 if (k-3)%3==0 else (60 if k<6 else 25)))
    if abs(q[k])>limit:continue
    value=evalpose(q);calls+=1
    if value<best:x=q;best=value
  history.append(best)
  if time.monotonic()-start>95:break
 if time.monotonic()-start>95:break
loss,mats,signed=evalpose(x,True)
for i,n in enumerate(names[:-1]):rig.pose.bones[n].matrix=Matrix(mats[i]);bpy.context.view_layer.update()
# Retarget the forearm to the shifted wrist using two-bone IK, preserving hand world pose.
upper=rig.pose.bones[side+'UpperArm'];lower=rig.pose.bones[side+'LowerArm'];sh=upper.head.copy();goal=Vector(mats[0][:3,3]);delta=goal-sh;dist=delta.length
l1=rig.data.bones[upper.name].length;l2=rig.data.bones[lower.name].length;direction=delta.normalized();oldbend=lower.head-sh;bend=(oldbend-direction*oldbend.dot(direction)).normalized();along=(l1*l1+dist*dist-l2*l2)/(2*dist);elbow=sh+direction*along+bend*math.sqrt(max(0,l1*l1-along*along))
for name,p,q in [(upper.name,sh,elbow),(lower.name,elbow,goal)]:
 bone=rig.data.bones[name];r=(bone.tail_local-bone.head_local).rotation_difference(q-p).to_matrix()@bone.matrix_local.to_3x3();rig.pose.bones[name].matrix=Matrix.Translation(p)@r.to_4x4();bpy.context.view_layer.update()
for i,n in enumerate(names[:-1]):rig.pose.bones[n].matrix=Matrix(mats[i]);bpy.context.view_layer.update()
report={'side':side,'variables':x.tolist(),'history':history,'evaluations':calls,'seconds':time.monotonic()-start,'sampleDeep':int(np.sum(signed<-.002)),'sampleMaxDepth':float(max(0,-min(signed)))}
(G/f'Fit_v5_{side}.json').write_text(json.dumps(report,indent=2));bpy.ops.wm.save_as_mainfile(filepath=str(G/f'Hero_ShotgunFit_v5_{side}.blend'));print('FIT',json.dumps(report))
