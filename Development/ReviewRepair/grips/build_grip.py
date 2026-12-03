import bpy,math,json,sys
from pathlib import Path
from mathutils import Matrix,Vector as V,Quaternion
S=Path(__file__).parent
SRC=Path(r'C:/Users/se-20/.gemini/antigravity/scratch/HowToVibeCoder/generate_anatomy.py')
source=SRC.read_text(encoding='utf-8')
source=source.replace('        ids = sorted({i for face in faces for i in face})','''
        if kind == "fps_shotgun":
            faces=[f for f in faces if all((REST[i]-wrist).dot(axis)>-.030 for i in f)]
        ids = sorted({i for face in faces for i in face})''')
source=source.replace('                bmesh.ops.bisect_plane(bm,geom=geom,plane_co=plane,plane_no=normal,clear_inner=True)','''
                if kind != "fps_shotgun":
                    bmesh.ops.bisect_plane(bm,geom=geom,plane_co=plane,plane_no=normal,clear_inner=True)''')
source=source.replace('if kind in ("fps_shotgun","fps_uzi") and side=="r":','if kind == "fps_uzi" and side=="r":')
source=source.replace('str(OUT/(filename+".glb"))','str(STAGED_OUT/(filename+".glb"))')
g={'__file__':str(SRC),'__name__':'grip_source','STAGED_OUT':S/'raw'}
(S/'raw').mkdir(exist_ok=True)
exec(compile(source,str(SRC),'exec'),g)
J=g['JOINT'];DIGITS=g['DIGITS'];old=g['keyed_grip']
# Exact coordinate map of the existing Unity weapon transform, no guessed grip origin.
ry=Matrix.Rotation(math.radians(166),3,'Y')
palm=V((.188,-.161,.609));handle=V((0,-.068,.061))
pos=palm-ry@handle
A=Matrix.Rotation(math.radians(-166),3,'Y');T=V((-pos.x,pos.y,pos.z))
def ag(p):return T+A@p
def rg(v):return A@v
def oldgun(p):return V((-.18-p.x,p.y+.12,.66-p.z))
O=Matrix.Diagonal((-1,1,-1))
def frm(f,a):
 f=f.normalized();a=(a-f*a.dot(f)).normalized()
 return Matrix((f,a,f.cross(a))).transposed()
def transform_chain(ts,side,digit,root,dirs):
 d=DIGITS.index(digit)+1
 away=(J[side+'-finger-3-1']-J[side+'-hand']).cross(J[side+'-finger-2-1']-J[side+'-finger-5-1']).normalized()
 if side=='l':away=-away
 p=root.copy()
 for k,(direction,dorsal) in enumerate(dirs,1):
  org=J[f'{side}-finger-{d}-{k}'];delta=J[f'{side}-finger-{d}-{k+1}']-org
  rot=frm(direction,dorsal)@frm(delta,away).transposed()
  ts[f'{digit}_{k:02}_{side}']=(org,ag(p),A@rot)
  p+=rot@delta
 return p
metrics={}
def new_grip(kind,side):
 if kind!='fps_shotgun':return old(kind,side)
 ts={};j=lambda k:J[side+'-'+k]
 if side=='r':
  fr=frm(j('finger-3-1')-j('hand'),j('finger-2-1')-j('finger-5-1'))
  target=frm(V((-.18,-.15,-.972)),V((0,.989,-.15)))
  hand=target@fr.transposed();mid=V((.029,-.044,.035))
  wrist=mid-hand@(j('finger-3-1')-j('hand'));elbow=V((.18,-.15,.36))
 else:
  oldts,_=old(kind,side)
  hand=O@oldts['hand_l'][2]
  wrist=oldgun(oldts['hand_l'][1])+V((.004,-.005,.035));elbow=V((-.40,-.26,.34))
 ts['hand_'+side]=(j('hand'),ag(wrist),A@hand)
 src=j('hand')-j('elbow');axis=src.normalized()
 stretch=Matrix.Identity(3)+Matrix([list(axis*axis[n]) for n in range(3)])*((wrist-elbow).length/src.length-1)
 ts['lowerarm_'+side]=(j('elbow'),ag(elbow),A@src.rotation_difference(wrist-elbow).to_matrix()@stretch)
 for d,name in enumerate(DIGITS,1):
  root=wrist+hand@(j(f'finger-{d}-1')-j('hand'))
  if side=='r' and name not in ('thumb','index'):
   axis=V((0,-.55,.835)).normalized();center=V((0,-.055,.050))
   center+=axis*(root-center).dot(axis);radial=root-center;radius=radial.length
   dirs=[]
   for k in range(1,4):
    length=(j(f'finger-{d}-{k+1}')-j(f'finger-{d}-{k}')).length
    target_radius=max(.029, radius-length+.002)
    cosine=max(-.99,min(.99,(radius*radius+target_radius*target_radius-length*length)/(2*radius*target_radius)))
    angle=-math.acos(cosine)
    nxt=(Quaternion(axis,angle)@radial)*(target_radius/radius)
    dirs.append((nxt-radial,(nxt+radial).normalized()));radial=nxt;radius=target_radius
  elif side=='r' and name=='index':
   dirs=[(V((0,-.50,-.866)),V((1,0,0))),(V((-.3,-.30,-.905)),V((.94,0,-.3))),(V((-.60,.15,-.786)),V((.79,0,-.6)))]
  elif side=='r':
   dirs=[(V((-.85,.10,-.5)),V((0,1,0))),(V((-.50,.15,-.85)),V((0,1,-.2))),(V((.3,-.2,-.93)),V((-1,0,0)))]
  elif name=='thumb':
   dirs=[(V((-.1,.68,-.72)),V((-1,.1,0))),(V((.12,.58,-.805)),V((-1,.3,0))),(V((.40,.35,-.846)),V((0,1,0)))]
  else:
   # Lay the phalanges around the forend cross-section, with their full rest lengths.
   c=V((0,-.002,root.z));rad=root-c;rad.z=0;radius=rad.length
   dirs=[]
   for k in range(1,4):
    length=(j(f'finger-{d}-{k+1}')-j(f'finger-{d}-{k}')).length
    target_radius=max(.039,radius-length+.002)
    cosine=max(-.99,min(.99,(radius*radius+target_radius*target_radius-length*length)/(2*radius*target_radius)))
    angle=math.acos(cosine)
    nxt=(Quaternion(V((0,0,1)),angle)@rad)*(target_radius/radius)
    dirs.append((nxt-rad,(nxt+rad).normalized()));rad=nxt;radius=target_radius
  tip=transform_chain(ts,side,name,root,dirs)
  metrics[side+'_'+name]={'root':list(root),'tip':list(tip)}
 org,p,rot=ts['ring_01_'+side];delta=rot@(j('finger-4-2')-org)
 return ts,(p+delta*.5,delta.normalized())

# Compress only sub-millimetre pad overlap against the actual stock surface.
# Larger intersections are rejected by the audit and must be fixed in the pose.
from mathutils.bvhtree import BVHTree
bpy.ops.wm.read_factory_settings(use_empty=True)
weapon=Path(r'C:/Users/se-20/.gemini/antigravity/scratch/HowToVibeCoder_Unity/Assets/Models/Weapons/weapon_shotgun_90s.glb')
bpy.ops.import_scene.gltf(filepath=str(weapon))
verts=[];faces=[]
for ob in bpy.context.scene.objects:
 if ob.type!='MESH':continue
 off=len(verts)
 for v in ob.data.vertices:
  q=ob.matrix_world@v.co;verts.append(V((q.x,q.z,-q.y)))
 faces.extend(tuple(off+i for i in f.vertices) for f in ob.data.polygons)
contact_tree=BVHTree.FromPolygons(verts,faces)
original_detail=g['skin_detail']
def contact_detail(obj,transforms,side):
 corrected=0
 for v in obj.data.vertices:
  arm=V((v.co.x,v.co.z,-v.co.y));p=A.inverted()@(arm-T)
  if p.z<-.015:continue
  q,n,_,dist=contact_tree.find_nearest(p)
  if 0<dist<.0016 and (p-q).dot(n)<0:
   v.co=g['xyz'](ag(q+n*.00025));corrected+=1
 print('Pad contact corrections',side,corrected)
 original_detail(obj,transforms,side)
g['skin_detail']=contact_detail
g['keyed_grip']=new_grip
g['export']('fps_shotgun','fps_hands_shotgun')
(S/'pose-metrics.json').write_text(json.dumps(metrics,indent=2))
print('GRIP_BUILT')
