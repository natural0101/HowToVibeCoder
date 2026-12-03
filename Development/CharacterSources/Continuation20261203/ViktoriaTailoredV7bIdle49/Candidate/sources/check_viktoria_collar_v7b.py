"""CPU key-phase skin/joint/seam and exact exported vertex motion verification."""
from pathlib import Path
import bpy,json,math,hashlib,collections
import numpy as np
from mathutils.kdtree import KDTree
S=Path(__file__).parent;BASE=S.parent/'models/candidates';O=BASE/'viktoria_collar_v7b_20261203';LODS=globals().get('LODS',[0,1,2]);FRAMES=[1,10,19,28,37,46,55,64,73]
def points(obj,dg=None):
 if dg:
  ev=obj.evaluated_get(dg);mesh=ev.to_mesh()
 else:ev=obj;mesh=obj.data
 a=np.empty((len(mesh.vertices),3));mesh.vertices.foreach_get('co',a.ravel());m=np.asarray(ev.matrix_world);a=a@m[:3,:3].T+m[:3,3]
 if dg:ev.to_mesh_clear()
 return a
reports=[]
for lod in LODS:
 bpy.ops.wm.open_mainfile(filepath=str(O/f'Viktoria_LOD{lod}_Idle.blend'));rig=bpy.data.objects['Armature'];names=sorted(o.name for o in bpy.context.scene.objects if o.type=='MESH' and o.parent==rig and not o.name.startswith('REFERENCE'))
 bpy.context.scene.frame_set(1);rest={n:points(bpy.data.objects[n]) for n in names};data={};shared=collections.defaultdict(list);invalid=0;badseams=0
 bonenames=[b.name for b in rig.data.bones];boneindex={n:i for i,n in enumerate(bonenames)}
 for name in names:
  o=bpy.data.objects[name];o.data.calc_loop_triangles();tris=np.array([t.vertices[:] for t in o.data.loop_triangles]);weights=np.zeros((len(rest[name]),49));ws=[]
  for v in o.data.vertices:
   w={o.vertex_groups[g.group].name:g.weight for g in v.groups if g.weight>1e-8};ws.append(w)
   if abs(sum(w.values())-1)>1e-4 or len(w)>4 or any(n not in boneindex for n in w):invalid+=1
   for n,value in w.items():weights[v.index,boneindex[n]]=value
   family='jacket' if name in ['Jacket_Body','Jacket_Sleeve_L','Jacket_Sleeve_R'] else 'shirt' if name in ['Shirt_Body','Shirt_CollarStand'] else 'neck' if name=='viktoria_HeadSkin' and 1.48<v.co.z<1.565 else None
   if family:shared[(family,tuple(round(x,6 if family=='neck' else 7) for x in v.co))].append((name,v.index,w))
  p=rest[name];norm=np.cross(p[tris[:,1]]-p[tris[:,0]],p[tris[:,2]]-p[tris[:,0]])
  data[name]={'tris':tris,'normals':norm,'weights':weights}
 seams=[entries for entries in shared.values() if len(entries)>1]
 for entries in seams:
  if any(e[2]!=entries[0][2] for e in entries):badseams+=1
 sourcephases={};phases=[];jointposes={}
 for frame in FRAMES:
  bpy.context.scene.frame_set(frame);bpy.context.view_layer.update();dg=bpy.context.evaluated_depsgraph_get();posed={n:points(bpy.data.objects[n],dg) for n in names};sourcephases[frame]=posed
  matrices=np.array([np.asarray((rig.pose.bones[n].matrix@rig.data.bones[n].matrix_local.inverted()).to_3x3()) for n in bonenames]);jointposes[frame]=np.array([np.asarray(rig.pose.bones[n].matrix@rig.data.bones[n].matrix_local.inverted()) for n in bonenames]);inverted={}
  for name in names:
   row=data[name];tri=row['tris'];p=posed[name];norm=np.cross(p[tri[:,1]]-p[tri[:,0]],p[tri[:,2]]-p[tri[:,0]]);weighted=np.einsum('vb,bij->vij',row['weights'],matrices);expected=np.einsum('tij,tj->ti',weighted[tri].mean(axis=1),row['normals']);inverted[name]=int(np.sum(np.einsum('ti,ti->t',norm,expected)<-1e-14))
  gap=max((np.linalg.norm(posed[e[0]][e[1]]-posed[entries[0][0]][entries[0][1]]) for entries in seams for e in entries[1:]),default=0)
  feet=max(np.max(np.linalg.norm(posed[n]-rest[n],axis=1)) for n in ['Shoe_Sole_L','Shoe_Sole_R'] if n in names) if 'Shoe_Sole_L' in names else 0
  phases.append({'frame':frame,'seconds':(frame-1)/24,'invertedTriangles':sum(inverted.values()),'invertedByModule':{n:v for n,v in inverted.items() if v},'maxSharedSeamGapMetres':float(gap),'maxFootMotionMetres':float(feet)})
 # Compare exported actual animated GLB, including all UV-split vertices, against
 # source corresponding rest vertex; nearest-surface-only checks could hide drift.
 bpy.ops.wm.read_factory_settings(use_empty=True);bpy.ops.import_scene.gltf(filepath=str(O/f'Viktoria_LOD{lod}_Idle.glb'));irig=next(o for o in bpy.data.objects if o.type=='ARMATURE');assert len(irig.data.bones)==49
 assert irig.animation_data.action.name=='Idle'
 mappings={};resterrors=[]
 for name in names:
  tree=KDTree(len(rest[name]))
  for i,p in enumerate(rest[name]):tree.insert(p,i)
  tree.balance();ids=[]
  for p in points(bpy.data.objects[name]):
   co,i,d=tree.find(p);ids.append(i);resterrors.append(d)
  mappings[name]=np.array(ids)
 roundtrips=[];importedfirst=None
 for frame in FRAMES:
  bpy.context.scene.frame_set(frame);bpy.context.view_layer.update();dg=bpy.context.evaluated_depsgraph_get();errors={n:float(np.max(np.linalg.norm(points(bpy.data.objects[n],dg)-sourcephases[frame][n][mappings[n]],axis=1))) for n in names}
  imatrices=np.array([np.asarray(irig.pose.bones[n].matrix@irig.data.bones[n].matrix_local.inverted()) for n in bonenames]);jointerror=float(np.max(np.abs(imatrices-jointposes[frame])))
  if importedfirst is None:importedfirst=imatrices.copy()
  jointdeltaerror=float(np.max(np.abs((imatrices-importedfirst)-(jointposes[frame]-jointposes[1]))))
  roundtrips.append({'frame':frame,'maxVertexMotionErrorMetres':max(errors.values()),'maxSkinningJointMatrixError':jointerror,'maxAnimationJointDeltaError':jointdeltaerror,'modules':errors})
 loop=max(float(np.max(np.linalg.norm(sourcephases[1][n]-sourcephases[73][n],axis=1))) for n in names)
 result={'lod':lod,'commonRigBones':49,'modules':len(names),'invalidWeights':invalid,'sharedSeamGroups':len(seams),'seamWeightMismatches':badseams,'phases':phases,'restVertexRoundtripMaxMetres':max(resterrors),'animatedRoundtrips':roundtrips,'loopVertexGapMetres':loop,
 'tolerances':{'restVertexMetres':2e-5,'animatedVertexMetres':2e-5,'jointMatrixAbsolute':.0002,'animationJointDelta':2e-5,'seamAndLoopMetres':2e-6},
 'precisionBasis':'Absolute joint tolerance matches existing CharacterAnimationBuilder.NativeLod NativeMatricesMatch. Animation delta is checked independently from static import numerical error. Rest/export vertex tolerance matches prior accepted CPU roundtrip gate; neutral/animated attributes are additionally byte-identical.',
 'pass':invalid==badseams==0 and all(r['invertedTriangles']==0 and r['maxSharedSeamGapMetres']<2e-6 for r in phases) and max(resterrors)<2e-5 and all(r['maxVertexMotionErrorMetres']<2e-5 and r['maxSkinningJointMatrixError']<.0002 and r['maxAnimationJointDeltaError']<2e-5 for r in roundtrips) and loop<2e-6}
 (O/f'idle_lod{lod}_diagnostics.json').write_text(json.dumps(result,indent=2));reports.append(result)
 print('IDLE_DIAGNOSTICS',lod,'pass',result['pass'],'invalid',invalid,'badseams',badseams,'inversions',sum(r['invertedTriangles'] for r in phases),'gap',max(r['maxSharedSeamGapMetres'] for r in phases),'roundtrip',max(r['maxVertexMotionErrorMetres'] for r in roundtrips),'joint',max(r['maxSkinningJointMatrixError'] for r in roundtrips),'loop',loop,flush=True)
assert all(r['pass'] for r in reports)
