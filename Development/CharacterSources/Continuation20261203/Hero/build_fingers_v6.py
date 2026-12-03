"""Add anatomical finger chains to frozen v3, without moving any rest vertex."""
from pathlib import Path
import bpy,json,math,hashlib
from mathutils import Vector,Matrix
from mathutils.bvhtree import BVHTree
S=Path(__file__).parent;G=S/'grip_candidate/rig_rest_v6';G.mkdir(exist_ok=True)
d=json.loads((S/'finger_anatomy.json').read_text());j=d['joints']
bpy.ops.wm.open_mainfile(filepath=str(S/'frozen_v3/Hero_Modular.blend'))
rig=bpy.data.objects['Armature'];hands=[bpy.data.objects['MODULE_Hand_'+s] for s in ['L','R']]
before={o.name:hashlib.sha256(b''.join(__import__('struct').pack('<3f',*v.co) for v in o.data.vertices)).hexdigest() for o in bpy.data.objects if o.type=='MESH'}
bpy.ops.object.select_all(action='DESELECT');rig.select_set(True);bpy.context.view_layer.objects.active=rig;bpy.ops.object.mode_set(mode='EDIT')
digits=['Thumb','Index','Middle','Ring','Little'];segments=['Proximal','Intermediate','Distal'];mapping={}
for short,long in [('L','Left'),('R','Right')]:
 for fi,digit in enumerate(digits,1):
  parent=rig.data.edit_bones[long+'Hand']
  for k,segment in enumerate(segments,1):
   source=f'finger{fi}-{k}.{short}';name=long+digit+segment;h,t,rot=j[source]
   bone=rig.data.edit_bones.new(name);bone.head=Vector(h);bone.tail=Vector(t);bone.align_roll(Matrix(rot)@Vector((0,0,1)));bone.parent=parent
   bone.use_connect=k>1;parent=bone;mapping[source]=name
bpy.ops.object.mode_set(mode='OBJECT')
source=d['handSourceVertices'];points=[Vector(v['co']) for v in source];triangles=d['triangles'];tree=BVHTree.FromPolygons(points,triangles,all_triangles=True)
def bary(p,a,b,c):
 u=b-a;v=c-a;w=p-a;den=u.dot(u)*v.dot(v)-u.dot(v)**2
 if abs(den)<1e-14:return [1,0,0]
 y=(v.dot(v)*w.dot(u)-u.dot(v)*w.dot(v))/den;z=(u.dot(u)*w.dot(v)-u.dot(v)*w.dot(u))/den
 q=[max(0,1-y-z),max(0,y),max(0,z)];return [x/sum(q) for x in q]
stats=[]
for o in hands:
 side='Left' if o.name.endswith('_L') else 'Right';o.vertex_groups.clear();groups={b.name:o.vertex_groups.new(name=b.name) for b in rig.data.bones};maxdist=0;fingerverts=0
 for v in o.data.vertices:
  p,_,idx,dist=tree.find_nearest(v.co);assert p is not None;maxdist=max(maxdist,dist)
  ids=triangles[idx];factors=bary(p,*[points[i] for i in ids]);weights={}
  for i,t in zip(ids,factors):
   for bone,w in source[i]['weights'].items():
    # MPFB also has selection masks (body, Left, Right, fingernails).
    # They are not deform bones and must never become Hand influences.
    if bone not in mapping and not bone.startswith(('wrist.','metacarpal','lowerarm')):continue
    # MPFB source includes a tiny left-middle weight on a right-index vertex.
    # Side-isolated modules must never inherit a contralateral bone.
    if not bone.endswith('.L' if side=='Left' else '.R'):continue
    dest=mapping.get(bone,side+'Hand')
    if bone.startswith('lowerarm'):dest=side+'LowerArm'
    weights[dest]=weights.get(dest,0)+w*t
  vals=sorted([(n,w) for n,w in weights.items() if w>1e-6],key=lambda t:-t[1])[:4];total=sum(w for _,w in vals);assert total>0
  for n,w in vals:groups[n].add([v.index],w/total,'REPLACE')
  if any(n not in [side+'Hand',side+'LowerArm'] for n,w in vals):fingerverts+=1
 stats.append({'module':o.name,'vertices':len(o.data.vertices),'fingerWeightedVertices':fingerverts,'maxSourceDistance':maxdist})
after={o.name:hashlib.sha256(b''.join(__import__('struct').pack('<3f',*v.co) for v in o.data.vertices)).hexdigest() for o in bpy.data.objects if o.type=='MESH'}
assert before==after,'Rest geometry changed'
bpy.ops.wm.save_as_mainfile(filepath=str(G/'Hero_Fingers.blend'))
bpy.ops.object.select_all(action='DESELECT')
for o in bpy.data.objects:
 if o.name.startswith('MODULE_') or o==rig or o.name.startswith('Socket_'):o.select_set(True)
bpy.context.view_layer.objects.active=rig
bpy.ops.export_scene.gltf(filepath=str(G/'Hero_Fingers.glb'),export_format='GLB',use_selection=True,export_yup=True,export_skins=True,export_def_bones=False)
(G/'finger_contract.json').write_text(json.dumps({'bones':len(rig.data.bones),'mapping':mapping,'hands':stats,'restGeometryUnchanged':True,'frozenV3':hashlib.sha256((S/'frozen_v3/Hero_Modular.glb').read_bytes()).hexdigest()},indent=2))
print('FINGER_RIG_READY',len(rig.data.bones),json.dumps(stats))
