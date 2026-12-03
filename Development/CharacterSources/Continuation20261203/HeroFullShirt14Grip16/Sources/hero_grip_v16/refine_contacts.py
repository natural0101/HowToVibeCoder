"""Bounded local finger articulation around the manually authored support pose."""
from pathlib import Path
import bpy,json,math,time,numpy as np
from mathutils import Vector,Matrix,Quaternion
from mathutils.bvhtree import BVHTree
O=Path(__file__).parent;started=time.monotonic()
bpy.ops.wm.open_mainfile(filepath=str(O/'Hero_SupportGrip_Preview.blend'))
rig=bpy.data.objects['Armature'];gun=bpy.data.objects['Shotgun_SawedOff_90s'];gm=gun.matrix_world.copy()
tree=BVHTree.FromPolygons([gm@v.co for v in gun.data.vertices],[tuple(p.vertices) for p in gun.data.polygons])
hand=bpy.data.objects['MODULE_Hand_L'];digits=['Thumb','Index','Middle','Ring','Little'];segments=['Proximal','Intermediate','Distal']
names=['LeftHand']+['Left'+d+s for d in digits for s in segments]+['LeftLowerArm'];idx={n:i for i,n in enumerate(names)}
base=[np.array(rig.pose.bones[n].matrix) for n in names];rest=[np.array(rig.data.bones[n].matrix_local) for n in names];invrest=np.linalg.inv(rest)
parents=[-1]+[0 if k==0 else 1+di*3+k-1 for di in range(5) for k in range(3)]+[-1]
local=[base[0]]+[np.linalg.inv(base[parents[i]])@base[i] for i in range(1,16)]+[base[-1]]
xyz=np.array([list(v.co)+[1] for v in hand.data.vertices]);weights=np.zeros((len(xyz),len(names)))
for vi,v in enumerate(hand.data.vertices):
    for g in v.groups:
        if hand.vertex_groups[g.group].name in idx:weights[vi,idx[hand.vertex_groups[g.group].name]]=g.weight
assert np.max(np.abs(weights.sum(axis=1)-1))<1e-5
dominant=weights.argmax(axis=1);axes={i:Vector(np.linalg.inv(base[i][:3,:3])@np.array(gm.to_3x3()@Vector((0,-1,0)))) for i in range(1,16)}
sample=np.arange(0,len(xyz),2);sx=xyz[sample];sw=weights[sample];sd=dominant[sample]
def matrices(x):
    out=[base[0]]
    for i in range(1,16):out.append(out[parents[i]]@local[i]@np.array(Quaternion(axes[i],float(x[i-1])).to_matrix().to_4x4()))
    out.append(base[-1]);return np.array(out)
def evalpose(x,full=False):
    mats=matrices(x);trans=mats@invrest
    coords=xyz if full else sx;ws=weights if full else sw;dom=dominant if full else sd
    pts=np.einsum('vbi,vb->vi',np.einsum('bij,vj->vbi',trans,coords),ws)[:,:3]
    signed=[]
    for p in pts:
        p=Vector(p);q,n,fi,d=tree.find_nearest(p);signed.append(-d if (p-q).dot(n)<0 else d)
    signed=np.array(signed);negative=np.maximum(0,.0007-signed)
    loss=5000*np.mean(negative**2)+500*np.max(negative)**2
    # Contact at proximal pad and distal pad; middle phalanx must stay nearby,
    # preventing the old fingertip-only hanging solution.
    for i in range(1,16):
        vals=np.sort(np.abs(signed[dom==i]));low=vals[:max(5,len(vals)//5)]
        loss+=2*np.mean((low-.0015)**2)
    loss+=.00002*np.sum(x*x)
    return (loss,mats,signed) if full else loss
x=np.zeros(15);best=evalpose(x);initial=best;calls=1
for deg in [12,6,3,1]:
    for repeat in range(3):
        improved=False
        for k in range(15):
            if time.monotonic()-started>85:break
            for sign in [-1,1]:
                q=x.copy();q[k]+=sign*math.radians(deg)
                if abs(q[k])>math.radians(30):continue
                val=evalpose(q);calls+=1
                if val<best:x=q;best=val;improved=True
        if not improved or time.monotonic()-started>85:break
    if time.monotonic()-started>85:break
loss,mats,signed=evalpose(x,True)
for i,n in enumerate(names[1:16],1):rig.pose.bones[n].matrix=Matrix(mats[i]);bpy.context.view_layer.update()
assert gun.matrix_world==gm
rows=[]
for i,n in enumerate(names):
    d=signed[dominant==i]
    if len(d):rows.append({'bone':n,'minSignedDistance':float(d.min()),'maxPenetration':float(max(0,-d.min())),'verticesWithin3mm':int(np.sum(np.abs(d)<.003)),'deepVerticesOver2mm':int(np.sum(d<-.002)),'medianAbsoluteDistance':float(np.median(np.abs(d)))})
bpy.ops.wm.save_as_mainfile(filepath=str(O/'Hero_SupportGrip_ContactPreview.blend'))
r={'status':'BOUNDED_CONTACT_CANDIDATE_ROOT_VISUAL_REQUIRED','seconds':time.monotonic()-started,'evaluations':calls,'initialSampleLoss':initial,'finalSampleLoss':best,'fingerDeltaDegrees':dict(zip(names[1:16],np.degrees(x).tolist())),'contactAudit':rows,'geometryAndWeightsUnchanged':True,'weaponMatrixUnchanged':True,'boneBasis':{b.name:[list(r) for r in b.matrix_basis] for b in rig.pose.bones}}
(O/'contact_receipt.json').write_text(json.dumps(r,indent=2));print(json.dumps({k:v for k,v in r.items() if k!='boneBasis'}))
