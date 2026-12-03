import bpy,bmesh,sys,argparse,math,json,numpy as np
from pathlib import Path
from mathutils import Vector,Matrix
p=argparse.ArgumentParser();p.add_argument('--body',required=True);p.add_argument('--arm',required=True);p.add_argument('--out',required=True)
a=p.parse_args(sys.argv[sys.argv.index('--')+1:]);out=Path(a.out);out.mkdir(parents=True,exist_ok=True)
bpy.ops.wm.open_mainfile(filepath=a.body);body=bpy.data.objects['CandidateBody'];body.name='LeviathanBody'
with bpy.data.libraries.load(a.arm,link=False) as (source,target):target.objects=['CandidateBody']
arm=target.objects[0];bpy.context.collection.objects.link(arm);arm.name='ArmTemplate'
# Align the long mechanical axis, rather than treating image vertical as length.
coords=np.array([v.co[:] for v in arm.data.vertices]);vals,vecs=np.linalg.eigh(np.cov(coords[:,1:].T));axis=vecs[:,-1]
if axis[1]<0:axis=-axis
angle=math.atan2(axis[0],axis[1]);rot=Matrix.Rotation(angle,4,'X')
for v in arm.data.vertices:v.co=rot@v.co
zs=[v.co.z for v in arm.data.vertices];lowz,highz=min(zs),max(zs)
top=[v.co for v in arm.data.vertices if v.co.z>highz-(highz-lowz)*.20]
anchor=sum(top,Vector())/len(top);anchor.z=highz-(highz-lowz)*.10
for v in arm.data.vertices:v.co=(v.co-anchor)/(highz-lowz)
rigdata=bpy.data.armatures.new('LeviathanSkeleton');rig=bpy.data.objects.new('f3_boss_leviathan_Rig',rigdata);bpy.context.collection.objects.link(rig)
bpy.ops.object.select_all(action='DESELECT');rig.select_set(True);bpy.context.view_layer.objects.active=rig;bpy.ops.object.mode_set(mode='EDIT')
def bone(name,head,tail,parent=None):
    b=rigdata.edit_bones.new(name);b.head=head;b.tail=tail;b.align_roll(Vector((0,-1,0)))
    if parent:b.parent=rigdata.edit_bones[parent]
bone('Root',(0,0,0),(0,0,.2));rigdata.edit_bones['Root'].use_deform=False
bone('Hips',(0,0,1.15),(0,0,1.5),'Root');bone('Chest',(0,0,1.5),(0,0,2.7),'Hips');bone('Head',(0,-.45,2.55),(0,-.45,3.15),'Chest')
for side,sign in [('Left',1),('Right',-1)]:
    bone(side+'Thigh',(sign*.62,0,1.4),(sign*.62,0,.84),'Hips')
    bone(side+'Shin',(sign*.62,0,.84),(sign*.67,0,.24),side+'Thigh')
    bone(side+'Foot',(sign*.67,0,.24),(sign*.67,-.5,.1),side+'Shin')
arm_specs=[]
for tier,length,x,z,y,spread in [('Upper',1.80,1.0,2.48,.05,18),('Lower',1.38,.66,1.60,-.32,31)]:
    for side,sign in [('Left',1),('Right',-1)]:
        prefix=tier+side;transform=Matrix.Translation((sign*x,y,z))@Matrix.Rotation(-sign*math.radians(spread),4,'Y')@Matrix.Scale(length,4)
        points=[transform@Vector((0,0,v)) for v in [0,-.38,-.75,-.90]]
        for i,suffix in enumerate(['UpperArm','LowerArm','Claw']):bone(prefix+suffix,points[i],points[i+1],('Chest' if tier=='Upper' else 'Hips') if i==0 else prefix+['UpperArm','LowerArm'][i-1])
        arm_specs.append((prefix,transform,points))
bpy.ops.object.mode_set(mode='OBJECT')
meshes=[]
def part(source,name,choose,transform=None):
    ob=source.copy();ob.data=source.data.copy();bpy.context.collection.objects.link(ob);ob.name=name
    bm=bmesh.new();bm.from_mesh(ob.data)
    doomed=[f for f in bm.faces if not choose(f.calc_center_median())]
    bmesh.ops.delete(bm,geom=doomed,context='FACES')
    unused=[v for v in bm.verts if not v.link_faces]
    if unused:bmesh.ops.delete(bm,geom=unused,context='VERTS')
    if transform:
        for v in bm.verts:v.co=transform@v.co
    bm.to_mesh(ob.data);bm.free()
    group=ob.vertex_groups.new(name=name);group.add(list(range(len(ob.data.vertices))),1,'REPLACE')
    mod=ob.modifiers.new('RigidJoint','ARMATURE');mod.object=rig;ob.parent=rig
    meshes.append(ob)
def body_region(c):
    if c.z>2.42 and c.y<-.42 and abs(c.x)<.45:return 'Head'
    if c.z>1.55:return 'Chest'
    if c.z>1.15 and abs(c.x)<.40:return 'Hips'
    side='Left' if c.x>=0 else 'Right'
    return side+('Thigh' if c.z>.84 else 'Shin' if c.z>.24 else 'Foot')
for name in ['Head','Chest','Hips','LeftThigh','RightThigh','LeftShin','RightShin','LeftFoot','RightFoot']:part(body,name,lambda c,n=name:body_region(c)==n)
for prefix,transform,points in arm_specs:
    part(arm,prefix+'UpperArm',lambda c:c.z>-.38,transform)
    part(arm,prefix+'LowerArm',lambda c:-.75<c.z<=-.38,transform)
    part(arm,prefix+'Claw',lambda c:c.z<=-.75,transform)
bpy.data.objects.remove(body,do_unlink=True);bpy.data.objects.remove(arm,do_unlink=True)
# Mechanical bearings conceal intentional rigid shell splits at the pivots.
metal=bpy.data.materials.new('JointGraphite');metal.use_nodes=True
pbs=metal.node_tree.nodes.get('Principled BSDF');pbs.inputs['Base Color'].default_value=(.025,.03,.035,1);pbs.inputs['Metallic'].default_value=.8;pbs.inputs['Roughness'].default_value=.35
for prefix,transform,points in arm_specs:
    for idx,point in enumerate(points[1:3]):
        bpy.ops.mesh.primitive_cylinder_add(vertices=16,radius=.13 if prefix.startswith('Upper') else .10,depth=.11 if prefix.startswith('Upper') else .086,location=point,rotation=(math.pi/2,0,0))
        ob=bpy.context.object;ob.name=prefix+'Bearing'+str(idx);ob.data.materials.append(metal)
        bevel=ob.modifiers.new('MechanicalBevel','BEVEL');bevel.width=.008;bevel.segments=2;bpy.ops.object.modifier_apply(modifier=bevel.name)
        for face in ob.data.polygons:face.use_smooth=True
        bpy.ops.object.transform_apply(location=True,rotation=False,scale=False)
        group=ob.vertex_groups.new(name=prefix+('LowerArm' if idx==0 else 'Claw'));group.add(list(range(len(ob.data.vertices))),1,'REPLACE')
        mod=ob.modifiers.new('RigidBearing','ARMATURE');mod.object=rig;ob.parent=rig;meshes.append(ob)
scene=bpy.context.scene;scene.render.fps=24;scene.frame_start=1;scene.frame_end=73
for pb in rig.pose.bones:pb.rotation_mode='XYZ'
for frame in range(1,74,6):
    phase=2*math.pi*(frame-1)/72
    rig.pose.bones['Chest'].rotation_euler.x=math.radians(.4)*math.sin(phase)
    rig.pose.bones['Head'].rotation_euler.y=math.radians(1)*math.sin(phase)
    for prefix,_,_ in arm_specs:
        rig.pose.bones[prefix+'UpperArm'].rotation_euler.z=math.radians(.8)*math.sin(phase+(.7 if prefix.startswith('Lower') else 0))
        rig.pose.bones[prefix+'LowerArm'].rotation_euler.x=math.radians(1.2)*math.sin(phase+.3)
        rig.pose.bones[prefix+'Claw'].rotation_euler.y=math.radians(1)*math.sin(phase+.6)
    for pb in rig.pose.bones:pb.keyframe_insert('rotation_euler',frame=frame,group=pb.name)
rig.animation_data.action.name='Idle';scene.frame_set(1)
scene.camera.data.ortho_scale=5.1
bpy.ops.wm.save_as_mainfile(filepath=str(out/'f3_boss_leviathan_rigged.blend'))
bpy.ops.object.select_all(action='DESELECT');rig.select_set(True)
for ob in meshes:ob.select_set(True)
bpy.context.view_layer.objects.active=rig
bpy.ops.export_scene.gltf(filepath=str(out/'f3_boss_leviathan_lod1.glb'),export_format='GLB',use_selection=True,export_yup=True,export_animations=True,export_force_sampling=True)

print('LOD_ASSEMBLED',sum(len(o.data.polygons) for o in meshes))
