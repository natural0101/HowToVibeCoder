"""Read-only bend/root-cause audit; no candidate edits."""
from pathlib import Path
import bpy,json,math,collections,numpy as np
from mathutils import Vector,Matrix,Quaternion
O=Path(__file__).parent;bpy.ops.wm.open_mainfile(filepath=str(O/'review_r6/Hero_Garment22_Neutral.blend'))
rig=bpy.data.objects['Armature'];basis=json.loads((O/'review_r6/bone_basis.json').read_text())
desc={b.name for b in rig.data.bones if b.name=='Chest' or any(a.name=='Chest' for a in b.parent_recursive)}
names=['MODULE_JacketBody','MODULE_ShirtTorso','MODULE_Lapel_L','MODULE_Lapel_R','MODULE_TieBlade','MODULE_TieKnot','MODULE_BreastPocket','MODULE_Button_7','MODULE_Button_8','MODULE_Button_9']
report={'bones':{},'modules':{}}
for bn in ['Hips','Spine','Chest','Neck']:
 b=rig.data.bones[bn];report['bones'][bn]={'head':list(b.head_local),'tail':list(b.tail_local),'localBasis': [list(row) for row in b.matrix_local], 'parent':b.parent.name if b.parent else None}
axisParent=rig.data.bones['Chest'].parent.matrix_local.inverted().to_3x3()@Vector((1,0,0));axisBone=rig.data.bones['Chest'].matrix_local.inverted().to_3x3()@Vector((1,0,0))
report['axisAudit']={'previousParentSpace':list(axisParent),'correctBlenderBasisSpace':list(axisBone),'degreesBetween':math.degrees(axisParent.angle(axisBone))}
neutral={}
for name in names:
 ob=bpy.data.objects[name];weights=[];bins=[]
 for vertex in ob.data.vertices:
  w={ob.vertex_groups[g.group].name:g.weight for g in vertex.groups};weights.append(sum(w.get(bn,0) for bn in desc))
 for z in np.arange(1.05,1.461,.01):
  vs=[v for v in ob.data.vertices if abs(v.co.z-z)<.005 and v.co.y<-.02 and abs(v.co.x)<.15]
  if vs:bins.append({'z':round(float(z),3),'count':len(vs),'chestDescendantRange':[min(weights[v.index] for v in vs),max(weights[v.index] for v in vs)],'mean':sum(weights[v.index] for v in vs)/len(vs)})
 edges=[]
 for e in ob.data.edges:
  a,b=[ob.data.vertices[i] for i in e.vertices];d=(a.co-b.co).length
  if d>.00005:edges.append({'vertices':list(e.vertices),'mid':list((a.co+b.co)/2),'length':d,'weightDifference':abs(weights[a.index]-weights[b.index]),'gradientPerM':abs(weights[a.index]-weights[b.index])/d})
 report['modules'][name]={'chestWeightRange':[min(weights),max(weights)],'weightBinsFront':bins,'largestWeightGradients':sorted(edges,key=lambda r:r['gradientPerM'],reverse=True)[:12],'poses':[]}
for pitch in [0,45,-45]:
 for bone in rig.pose.bones:bone.matrix_basis=Matrix(basis[bone.name])
 chest=rig.pose.bones['Chest'];chest.rotation_mode='QUATERNION';chest.rotation_quaternion=Quaternion(axisBone,math.radians(pitch));bpy.context.view_layer.update();deps=bpy.context.evaluated_depsgraph_get()
 for name in names:
  ob=bpy.data.objects[name];ev=ob.evaluated_get(deps);pts=[v.co.copy() for v in ev.data.vertices]
  if pitch==0:neutral[name]=pts
  ratios=[];worst=[]
  for edge in ob.data.edges:
   i,j=edge.vertices;d=(neutral[name][i]-neutral[name][j]).length
   if d<.00005:continue
   ratio=(pts[i]-pts[j]).length/d;ratios.append(ratio)
   co=(ob.data.vertices[i].co+ob.data.vertices[j].co)/2
   if co.y<-.02 and abs(co.x)<.15:worst.append({'vertices':[i,j],'ratio':ratio,'restMid':list(co),'restLength':d})
  # PCA singular stretches: an actually rigid small accessory should remain1.
  a=np.array([p[:] for p in neutral[name]]);b=np.array([p[:] for p in pts]);A=np.linalg.lstsq(a-a.mean(0),b-b.mean(0),rcond=None)[0];stretch=np.linalg.svd(A,compute_uv=False)
  report['modules'][name]['poses'].append({'pitch':pitch,'edgeRatioPercentiles':np.percentile(ratios,[0,1,5,50,95,99,100]).tolist(),'worstFrontCompression':sorted(worst,key=lambda r:r['ratio'])[:12],'overallAffineStretch':stretch.tolist()})
(O/'torso22_bend_diagnosis.json').write_text(json.dumps(report,indent=2))
print('Axis',report['axisAudit'])
print('Bones',[(k,v['head']) for k,v in report['bones'].items()])
for name,r in report['modules'].items():print(name,'weights',r['chestWeightRange'],'pitch45',r['poses'][1]['edgeRatioPercentiles'],'stretch',r['poses'][1]['overallAffineStretch'])
