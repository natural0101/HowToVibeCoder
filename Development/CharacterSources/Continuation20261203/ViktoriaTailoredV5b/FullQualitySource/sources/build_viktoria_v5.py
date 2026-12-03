"""One CPU correction: narrow folded jacket collar, hair fold, smooth cloth skin.
No renderer/export. Preserves approved face and torso/trouser rest geometry.
"""
from pathlib import Path
import bpy,bmesh,json,math,ast,hashlib,struct
import numpy as np
from mathutils import Vector
from mathutils.bvhtree import BVHTree
BASE=Path(__file__).parent.parent/'models/candidates';OLD=BASE/'viktoria_tailored_modular_v4_20261203';O=BASE/'viktoria_tailored_modular_v5_20261203';O.mkdir(exist_ok=True)
bpy.ops.wm.open_mainfile(filepath=str(OLD/'Viktoria_Tailored_Modular_v4.blend'))
rig=bpy.data.objects['Armature'];body=bpy.data.objects['REFERENCE_Anatomy'];modules=[]
rawgroups=[g.name for g in body.vertex_groups];rawweights=[{rawgroups[g.group]:g.weight for g in v.groups} for v in body.data.vertices]
body.data.calc_loop_triangles();P=[v.co.copy() for v in body.data.vertices];T=[tuple(t.vertices) for t in body.data.loop_triangles];tree=BVHTree.FromPolygons(P,T,all_triangles=True)
M={key:bpy.data.materials[name] for key,name in [('navy','Viktoria_Navy_Wool'),('lapel','Viktoria_Navy_Lapel'),('shirt','Viktoria_Warm_Ivory_Cotton')]}
names={'active','apply','smooth','clean','bisect','transfer','finish','mesh','loft'}
source=ast.parse((BASE/'viktoria_tailored_modular_v1_20261203/build_modular.py').read_text());exec(compile(ast.Module(body=[n for n in source.body if isinstance(n,ast.FunctionDef) and n.name in names],type_ignores=[]),'<shared-geometry>','exec'))
def signature(o):return hashlib.sha256(b''.join(struct.pack('3f',*v.co) for v in o.data.vertices)).hexdigest()
hair=next(o for o in bpy.context.scene.objects if o.name.startswith('Viktoria_HairCap'));head=next(o for o in bpy.context.scene.objects if o.name.startswith('viktoria_HeadSkin'))
unchanged={o.name:signature(o) for o in bpy.context.scene.objects if o.type=='MESH' and o.name not in ['Jacket_Collar',hair.name]}
def bvh(o):return BVHTree.FromPolygons([v.co.copy() for v in o.data.vertices],[tuple(p.vertices) for p in o.data.polygons])
headtree=bvh(head);jacket=bpy.data.objects['Jacket_Body'];jtree=bvh(jacket)
def neck(a,z,clear=.0065):
 direction=Vector((math.cos(a),math.sin(a),0));hit=headtree.ray_cast(Vector((0,.035,z)),direction,.30)[0]
 if hit is None:raise RuntimeError(('No neck surface',a,z))
 return hit+direction*clear
def last_hit(a,z):
 direction=Vector((math.cos(a),math.sin(a),0));p=Vector((0,.035,z));hits=[]
 for i in range(8):
  hit=jtree.ray_cast(p,direction,.35)[0]
  if hit is None:break
  hits.append(hit);p=hit+direction*.0001
 if not hits:raise RuntimeError(('Collar seam lacks jacket',a,z))
 return hits[-1]
bpy.data.objects.remove(bpy.data.objects['Jacket_Collar'],do_unlink=True)
# A narrow collar FALL drops from its roll line. The stitched undercollar meets
# the neckline, while the folded outer cloth has a free, straight lower edge.
# No broad rounded ramp across the shoulders as in v4.
aa=[-.5+(math.pi+1)*i/112 for i in range(113)];rails=[]
for i,a in enumerate(aa):
 edge=min(i,112-i)/112;end=1-smooth(0,.15,edge);direction=Vector((math.cos(a),math.sin(a),0))
 seam=last_hit(a,1.486-.034*end)+direction*.0008
 roll=neck(a,1.491,.0062)
 # Notched tips meet the upper lapel, a straight edge rather than a shoulder tab.
 tip=Vector(((1 if math.cos(a)>0 else -1)*.081,-.020,1.438))
 top=Vector(((1 if math.cos(a)>0 else -1)*.047,-.021,1.478))
 roll=roll.lerp(top,end)
 fall=neck(a,1.468,.0062)+direction*.014;fall.z=1.468;fall=fall.lerp(tip,end)
 rails.append((seam,roll,fall))
rows=[]
# Under-collar first: actual stitching allowance remains under the fold.
for j in range(7):
 u=j/6;rows.append([seam.lerp(roll,u) for seam,roll,fall in rails])
# Rounded fold of 1 mm, then clean continuous fall. The width is ~14 mm at sides.
for j in range(1,13):
 u=j/12;row=[]
 for (seam,roll,fall),a in zip(rails,aa):
  p=roll.lerp(fall,u);p+=Vector((math.cos(a),math.sin(a),0))*(.001*math.sin(math.pi*u));row.append(p)
 rows.append(row)
finish(loft('NotchedFoldedCollar',rows,False),'Jacket_Collar','lapel',thick=.0013)
# The visible back 'seam' is a local fold left by the old constant-Y hair clamp,
# with 170-degree dihedrals and repeated positive-X ray hits. Fair only this
# interior side patch; fixed outer silhouette, hairline, face and bun are retained.
original=np.array([v.co[:] for v in hair.data.vertices],dtype=float);points=original.copy();cols=128;rowsN=48
mask=np.zeros(len(points));patch=[]
for r in range(1,rowsN):
 for c in range(cols):
  i=r*cols+c;p=original[i];side=abs(p[0]);w=smooth(.018,.035,side)*smooth(.040,.052,p[1])*(1-smooth(.080,.095,p[1]))*smooth(1.642,1.66,p[2])*(1-smooth(1.725,1.742,p[2]))
  # Never alter a silhouette vertex on the far back centreline or hairline.
  if w>0:mask[i]=w;patch.append(i)
patch=np.asarray(patch,dtype=int);r=patch//cols;c=patch%cols;neigh=np.stack([(r-1)*cols+c,(r+1)*cols+c,r*cols+(c-1)%cols,r*cols+(c+1)%cols],axis=1)
for it in range(70):
 target=points[neigh].mean(axis=1);points[patch]+=(target-points[patch])*(.55*mask[patch,None])
# Preserve the head clearance using the local positive/negative X skin surface.
for i in patch:
 p=Vector(points[i]);sg=1 if p.x>0 else -1;hit=headtree.ray_cast(Vector((sg*.3,p.y,p.z)),Vector((-sg,0,0)),.6)[0]
 if hit is not None and sg*p.x<sg*hit.x+.0008:p.x=hit.x+sg*.0008
 points[i]=p
for i in patch:hair.data.vertices[int(i)].co=points[i]
hair.data.update();bm=bmesh.new();bm.from_mesh(hair.data);bmesh.ops.recalc_face_normals(bm,faces=list(bm.faces));bm.to_mesh(hair.data);bm.free()
for f in hair.data.polygons:f.use_smooth=True
hair_delta=np.linalg.norm(points-original,axis=1);assert all((points[i]==original[i]).all() for i in range(len(points)) if mask[i]==0)
# Continuous cloth field, applied to all upper garments together. Closest-body
# skin transfer jumped between chest and arm at the loose axilla; exact seam
# copies alone could not prevent folds/inversion. No rest mesh is changed here.
jd=json.loads((BASE/'viktoria_tailored_modular_v1_20261203/anatomy.json').read_text())['joints'];J={k:Vector(v[0]) for k,v in jd.items()}
arms=[]
for sg,short,side in [(1,'L','Left'),(-1,'R','Right')]:
 sh,el,wr=[J[k+'.'+short] for k in ['upperarm01','lowerarm01','wrist']];arms.append((sg,side,sh,el,(el-sh).normalized(),(wr-el).normalized()))
def cloth_weights(p):
 hip=1-smooth(1.00,1.13,p.z);chest=smooth(1.12,1.26,p.z);w={'Hips':hip,'Spine':(1-hip)*(1-chest),'Chest':(1-hip)*chest}
 for sg,side,sh,el,axis,lower in arms:
  if sg*p.x<=.06:continue
  t=(p-sh).dot(axis)
  # Waist and forearm must never share the earlier extrapolated upper-arm
  # axis field: that kept a fraction of distant forearm cloth on the chest.
  inner=.12+.10*(1-smooth(1.02,1.28,p.z));outer=.23+.04*(1-smooth(1.02,1.20,p.z))
  elbow_zone=smooth(1.05,1.14,p.z)*(1-smooth(1.22,1.30,p.z));inner-=.015*elbow_zone;outer-=.040*elbow_zone
  amount=smooth(inner,outer,sg*p.x)*smooth(-.05,.14,t)
  low=smooth(-.07,.08,(p-el).dot(lower))
  w={k:v*(1-amount) for k,v in w.items()};w[side+'UpperArm']=amount*(1-low);w[side+'LowerArm']=amount*low
 nr=math.hypot(p.x,p.y-.035);nw=smooth(1.475,1.535,p.z)*(1-smooth(.065,.11,nr))
 w={k:v*(1-nw) for k,v in w.items()};w['Neck']=nw
 vals=sorted([(k,v) for k,v in w.items() if v>1e-7],key=lambda kv:-kv[1])[:4];total=sum(v for k,v in vals)
 return [(k,v/total) for k,v in vals]
cloth=[o for o in bpy.context.scene.objects if o.type=='MESH' and (o.name.startswith('Jacket_') or o.name.startswith('Shirt_'))]
# Smooth the actual anatomical field in 3D; hand-written extrapolated arm
# thresholds caused extra elbow folds, so they are not used in this source.
fieldNames=['Spine','Chest','Neck','LeftUpperArm','LeftLowerArm','RightUpperArm','RightLowerArm']
def canonical(name):
 if name in fieldNames:return name
 if name=='Head':return 'Neck'
 if name.endswith('Shoulder'):return 'Chest'
 if name=='Hips' or any(part in name for part in ['Leg','Foot']):return 'Spine'
 if name.startswith('Left'):return 'LeftLowerArm'
 if name.startswith('Right'):return 'RightLowerArm'
 return 'Spine'
sourceW=np.zeros((len(P),len(fieldNames)),dtype=np.float32)
for i,weights_ in enumerate(rawweights):
 for name,w in weights_.items():sourceW[i,fieldNames.index(canonical(name))]+=w
triW=sourceW[np.asarray(T)].mean(axis=1)
step=.012;origin=np.array([-.46,-.27,.85]);end=np.array([.46,.24,1.58]);dims=np.ceil((end-origin)/step).astype(int)+1
grid=np.zeros((*dims,len(fieldNames)),dtype=np.float32)
for ix in range(dims[0]):
 for iy in range(dims[1]):
  for iz in range(dims[2]):
   p=Vector(origin+np.array([ix,iy,iz])*step);hit,normal,ti,dist=tree.find_nearest(p);grid[ix,iy,iz]=triW[ti]
for repeat in range(5):
 for axis in range(3):
  padding=[(0,0)]*4;padding[axis]=(2,2);padded=np.pad(grid,padding,mode='edge');new=np.zeros_like(grid)
  for offset,coefficient in enumerate([1,4,6,4,1]):
   slices=[slice(None)]*4;slices[axis]=slice(offset,offset+dims[axis]);new+=padded[tuple(slices)]*(coefficient/16)
  grid=new
for o in cloth:
 coords=np.array([v.co[:] for v in o.data.vertices]);indices=(coords-origin)/step;lo=np.floor(indices).astype(int);fraction=indices-lo;values=np.zeros((len(coords),len(fieldNames)),dtype=np.float32)
 for dx in [0,1]:
  for dy in [0,1]:
   for dz in [0,1]:
    weight=np.prod(np.where(np.array([dx,dy,dz]),fraction,1-fraction),axis=1);ii=lo+np.array([dx,dy,dz]);values+=grid[ii[:,0],ii[:,1],ii[:,2]]*weight[:,None]
 # Avoid discontinuous top-four pruning: a weak fifth bone crossing rank four
 # created an actual position jump on tiny triangles. Each anatomical region
 # has at most four applicable bones before normalization, with remote-arm
 # influence folded continuously back into the chest.
 for i,p in enumerate(coords):
  side=3 if p[0]>=0 else 5;remote=5 if side==3 else 3
  values[i,1]+=values[i,remote]+values[i,remote+1];values[i,remote:remote+2]=0
  armgate=smooth(.055,.105,abs(p[0]));values[i,1]+=(values[i,side]+values[i,side+1])*(1-armgate);values[i,side:side+2]*=armgate
  drop=0 if p[2]>1.44 else 2;values[i,1]+=values[i,drop];values[i,drop]=0
 top=np.argsort(values,axis=1)[:,-4:];kept=np.take_along_axis(values,top,axis=1);kept/=kept.sum(axis=1)[:,None]
 o.vertex_groups.clear()
 for b in rig.data.bones:o.vertex_groups.new(name=b.name)
 for i in range(len(coords)):
  for k,w in zip(top[i],kept[i]):
   if w>1e-7:o.vertex_groups[fieldNames[int(k)]].add([i],float(w),'REPLACE')
assert unchanged=={o.name:signature(o) for o in bpy.context.scene.objects if o.type=='MESH' and o.name in unchanged}
bpy.context.scene.frame_set(1)
manifest={'status':'SOURCE_CORRECTION_ROOT_PROFILE_AND_DEFORM_REQUIRED','scope':['narrow folded notched jacket collar','local self-fold repair in rear hair cap','continuous cloth weights across upper garments'],'faceAndTorsoRestGeometryUnchanged':True,'unchangedGeometryHashes':unchanged,'hairChangedVertices':int(sum(hair_delta>1e-8)),'hairMaxDeltaMm':float(hair_delta.max()*1000),'hairOutsidePatchUnchanged':True,'upperGarmentsReweighted':[o.name for o in cloth],'renders':0,'glbExports':0}
bpy.ops.wm.save_as_mainfile(filepath=str(O/'Viktoria_Tailored_Modular_v5.blend'));(O/'source_manifest.json').write_text(json.dumps(manifest,indent=2));print('V5_SOURCE',json.dumps({k:v for k,v in manifest.items() if k not in ['unchangedGeometryHashes']}))
