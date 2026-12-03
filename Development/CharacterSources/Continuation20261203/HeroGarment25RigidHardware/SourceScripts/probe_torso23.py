"""Read-only in-memory candidate weight field audit. Never saves a model."""
from pathlib import Path
import bpy,json,math,collections,numpy as np
from mathutils import Vector,Matrix,Quaternion
O=Path(__file__).parent;bpy.ops.wm.open_mainfile(filepath=str(O/'review_r6/Hero_Garment22_Neutral.blend'))
rig=bpy.data.objects['Armature'];basis=json.loads((O/'review_r6/bone_basis.json').read_text());desc={b.name for b in rig.data.bones if b.name=='Chest' or any(a.name=='Chest' for a in b.parent_recursive)}
names=['MODULE_JacketBody','MODULE_ShirtTorso','MODULE_JacketSleeve_L','MODULE_JacketSleeve_R','MODULE_ShirtSleeve_L','MODULE_ShirtSleeve_R','MODULE_Lapel_L','MODULE_Lapel_R','MODULE_TieBlade','MODULE_TieKnot','MODULE_BreastPocket','MODULE_Pocket_L','MODULE_Pocket_R']
original={n:[{bpy.data.objects[n].vertex_groups[g.group].name:g.weight for g in v.groups} for v in bpy.data.objects[n].data.vertices] for n in names}
def smooth(a,b,z):
 t=max(0,min(1,(z-a)/(b-a)));return t*t*(3-2*t)
def field(co,w,lo,hi):
 strength=1-smooth(.15,.24,abs(co.x));upper=sum(v for bn,v in w.items() if bn in desc);lower=sum(v for bn,v in w.items() if bn not in desc);old=upper/(upper+lower);target=old*(1-strength)+smooth(lo,hi,co.z)*strength
 out={bn:value*(target/upper if bn in desc and upper>1e-6 else (1-target)/lower if bn not in desc and lower>1e-6 else 0) for bn,value in w.items()}
 if upper<=1e-6:out['Chest']=target
 if lower<=1e-6:out['Spine']=1-target
 return out
result={}
for lo,hi in [(None,None),(.95,1.42),(.98,1.40),(1.0,1.38)]:
 label='R6_original' if lo is None else str(lo)+'_'+str(hi)
 for name in names:
  ob=bpy.data.objects[name]
  for vertex,w in zip(ob.data.vertices,original[name]):
   nw=w if lo is None else field(vertex.co,w,lo,hi)
   for g in list(vertex.groups):ob.vertex_groups[g.group].remove([vertex.index])
   for bn,val in nw.items():
    if val>1e-8:ob.vertex_groups.get(bn).add([vertex.index],val,'REPLACE')
 rests={};result[label]={}
 for pitch in [0,45,-45]:
  for bone in rig.pose.bones:bone.matrix_basis=Matrix(basis[bone.name])
  chest=rig.pose.bones['Chest'];axis=chest.bone.matrix_local.inverted().to_3x3()@Vector((1,0,0));chest.rotation_mode='QUATERNION';chest.rotation_quaternion=Quaternion(axis,math.radians(pitch));bpy.context.view_layer.update();deps=bpy.context.evaluated_depsgraph_get()
  for name in names:
   ob=bpy.data.objects[name];pts=[v.co.copy() for v in ob.evaluated_get(deps).data.vertices]
   if pitch==0:rests[name]=pts
   ratios=[];allratios=[]
   for e in ob.data.edges:
    i,j=e.vertices;d=(rests[name][i]-rests[name][j]).length
    if d<.00005:continue
    ratio=(pts[i]-pts[j]).length/d;allratios.append(ratio);co=(ob.data.vertices[i].co+ob.data.vertices[j].co)/2
    if co.y<-.02 and abs(co.x)<.15:ratios.append(ratio)
   result[label].setdefault(name,[]).append({'pitch':pitch,'frontEdgeRatio':np.percentile(ratios,[0,1,5,50,95,99,100]).tolist() if ratios else [],'allEdgeRatio':np.percentile(allratios,[0,1,5,50,95,99,100]).tolist()})
(O/'torso_field23_probe.json').write_text(json.dumps(result,indent=2))
for label,rows in result.items():
 print(label)
 for name in ['MODULE_JacketBody','MODULE_ShirtTorso','MODULE_Lapel_L','MODULE_TieBlade','MODULE_BreastPocket']:
  print(name,[(r['pitch'],r['frontEdgeRatio'][:3]) for r in rows[name] if r['pitch']])
