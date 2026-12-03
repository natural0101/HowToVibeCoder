"""Bind a visually reviewed normalized candidate; require pose render review."""
import bpy, math, sys, json, argparse
from pathlib import Path
from mathutils import Vector
ap=argparse.ArgumentParser()
ap.add_argument('--blend',required=True)
ap.add_argument('--out',required=True)
ap.add_argument('--name',required=True)
ap.add_argument('--kind',choices=['human','cat','torso'],default='human')
ap.add_argument('--height',type=float,required=True)
ap.add_argument('--faces',type=int,default=1000000)
ap.add_argument('--rest-arm',type=float)
args=ap.parse_args(sys.argv[sys.argv.index('--')+1:])
out=Path(args.out);out.mkdir(parents=True,exist_ok=True)
bpy.ops.wm.open_mainfile(filepath=str(Path(args.blend).resolve()))
body=bpy.data.objects['CandidateBody'];body.name=args.name+'_Body'
bpy.ops.object.select_all(action='DESELECT');body.select_set(True);bpy.context.view_layer.objects.active=body
original_faces=len(body.data.polygons)
high=body.copy();high.data=body.data.copy();bpy.context.collection.objects.link(high)
high.name='TextureBakeSource'
# glTF duplicates vertices at UV seams; weld positions while keeping loop UVs.
import bmesh
bm=bmesh.new();bm.from_mesh(body.data)
before_weld=len(bm.verts)
boundary_before=sum(e.is_boundary for e in bm.edges)
# Keep the native UV-island topology unchanged; use a voxel proxy only for
# solving weights. Welding textured thin layers can remove coincident faces.
# Keep source face winding. Recalculating tiny texture islands can flip patches.
boundary_after=sum(e.is_boundary for e in bm.edges)
print('SEAM_WELD',before_weld,len(bm.verts),'BOUNDARY',boundary_before,boundary_after)
bm.to_mesh(body.data);bm.free();body.data.update()
if original_faces>args.faces:
    dec=body.modifiers.new('GameplayTopology','DECIMATE');dec.ratio=args.faces/original_faces
    dec.use_collapse_triangulate=True;bpy.ops.object.modifier_apply(modifier=dec.name)
body.data.validate(verbose=True,clean_customdata=False);body.data.update()
# Re-bake the high-resolution material onto a fresh low-poly UV atlas. Merely
# collapsing across an existing atlas creates visible stray texture fragments.
if original_faces>args.faces:
    bpy.ops.object.mode_set(mode='EDIT');bpy.ops.mesh.select_all(action='SELECT')
    bpy.ops.uv.smart_project(angle_limit=math.radians(66),island_margin=.004)
    bpy.ops.object.mode_set(mode='OBJECT')
    mat=bpy.data.materials.new(args.name+'_Baked');mat.use_nodes=True
    body.data.materials.clear();body.data.materials.append(mat)
    nodes=mat.node_tree.nodes;principled=nodes.get('Principled BSDF')
    scene=bpy.context.scene;scene.cycles.samples=4
    scene.render.bake.use_selected_to_active=True;scene.render.bake.cage_extrusion=args.height*.018
    scene.render.bake.max_ray_distance=args.height*.04;scene.render.bake.margin=12
    for mode,socket in [('BaseColor','Base Color'),('Roughness','Roughness')]:
        img=bpy.data.images.new(args.name+'_'+mode,width=4096,height=4096)
        if mode!='BaseColor':img.colorspace_settings.name='Non-Color'
        tex=nodes.new('ShaderNodeTexImage');tex.image=img;nodes.active=tex
        for source_mat in high.data.materials:
            source_mat=source_mat
            nt=source_mat.node_tree;pbs=next(n for n in nt.nodes if n.type=='BSDF_PRINCIPLED')
            output=next(n for n in nt.nodes if n.type=='OUTPUT_MATERIAL')
            emission=nt.nodes.new('ShaderNodeEmission')
            inp=pbs.inputs[socket]
            if inp.is_linked:nt.links.new(inp.links[0].from_socket,emission.inputs['Color'])
            else:
                value=inp.default_value
                emission.inputs['Color'].default_value=value if hasattr(value,'__len__') else (value,value,value,1)
            nt.links.new(emission.outputs[0],output.inputs['Surface'])
        bpy.ops.object.select_all(action='DESELECT');high.select_set(True);body.select_set(True);bpy.context.view_layer.objects.active=body
        bpy.ops.object.bake(type='EMIT')
        img.pack();mat.node_tree.links.new(tex.outputs['Color'],principled.inputs[socket])
    scene.render.bake.use_selected_to_active=False;scene.cycles.samples=32
bpy.data.objects.remove(high,do_unlink=True)
h=args.height
span=max(abs(v.co.x) for v in body.data.vertices)
if args.kind=='torso':
    hips,spine,chest,neck,head=.13,.36,.59,.78,.96
    shoulder_z,elbow_z,wrist_z=.69,.42,.13
    shoulder_x,elbow_x,wrist_x=span*.43,span*.74,span*.94
elif args.kind=='cat':
    hips,spine,chest,neck,head=.34,.48,.62,.75,.98
    shoulder_z,elbow_z,wrist_z=.65,.50,.40
    shoulder_x,elbow_x,wrist_x=span*.48,span*.76,span*.95
else:
    hips,spine,chest,neck,head=.52,.63,.75,.85,.98
    shoulder_z,elbow_z,wrist_z=.79,.625,.49
    shoulder_x,elbow_x,wrist_x=span*.46,span*.76,span*.94
rigdata=bpy.data.armatures.new(args.name+'_Skeleton')
rig=bpy.data.objects.new(args.name+'_Rig',rigdata);bpy.context.collection.objects.link(rig)
bpy.ops.object.select_all(action='DESELECT');rig.select_set(True);bpy.context.view_layer.objects.active=rig
bpy.ops.object.mode_set(mode='EDIT')
segments={}
def bone(name,head,tail,parent=None,deform=True):
    b=rigdata.edit_bones.new(name);b.head=head;b.tail=tail;b.use_deform=deform
    if parent:b.parent=rigdata.edit_bones[parent]
    b.align_roll(Vector((0,-1,0)));segments[name]=(Vector(head),Vector(tail))
    return b
bone('Root',(0,0,0),(0,0,h*.08),deform=False)
bone('Hips',(0,0,h*hips),(0,0,h*(hips+.06)),'Root')
bone('Spine',(0,0,h*(hips+.06)),(0,0,h*spine),'Hips')
bone('Chest',(0,0,h*spine),(0,0,h*chest),'Spine')
bone('Neck',(0,0,h*chest),(0,0,h*neck),'Chest')
bone('Head',(0,0,h*neck),(0,0,h*head),'Neck')
for side,sign in [('Left',1),('Right',-1)]:
    arm_y=-.06*h if args.kind=='cat' else 0
    wrist_y=-.14*h if args.kind=='cat' else 0
    bone(side+'Shoulder',(sign*h*.025,0,h*chest),(sign*shoulder_x,0,h*shoulder_z),'Chest')
    bone(side+'UpperArm',(sign*shoulder_x,0,h*shoulder_z),(sign*elbow_x,arm_y,h*elbow_z),side+'Shoulder')
    bone(side+'LowerArm',(sign*elbow_x,arm_y,h*elbow_z),(sign*wrist_x,wrist_y,h*wrist_z),side+'UpperArm')
    bone(side+'Hand',(sign*wrist_x,wrist_y,h*wrist_z),(sign*span,wrist_y,h*max(.035,wrist_z-.055)),side+'LowerArm')
    if args.kind!='torso':
        hip_x=.075*h if args.kind=='human' else .17*h
        knee_z=.285*h if args.kind=='human' else .19*h
        ankle_z=.06*h if args.kind=='human' else .045*h
        bone(side+'UpperLeg',(sign*hip_x,0,h*hips),(sign*hip_x,0,knee_z),'Hips')
        bone(side+'LowerLeg',(sign*hip_x,0,knee_z),(sign*hip_x,0,ankle_z),side+'UpperLeg')
        bone(side+'Foot',(sign*hip_x,0,ankle_z),(sign*hip_x,-.085*h,.025*h),side+'LowerLeg')
        bone(side+'Toes',(sign*hip_x,-.085*h,.025*h),(sign*hip_x,-.12*h,.025*h),side+'Foot')
if args.kind=='cat':
    bone('Tail',(0,.12*h,.34*h),(-.25*h,.23*h,.24*h),'Hips')
    bone('TailTip',(-.25*h,.23*h,.24*h),(-.39*h,.23*h,.36*h),'Tail')
bpy.ops.object.mode_set(mode='OBJECT')
proxy=body.copy();proxy.data=body.data.copy();bpy.context.collection.objects.link(proxy);proxy.name='WeightingProxy'
bpy.ops.object.select_all(action='DESELECT');proxy.select_set(True);bpy.context.view_layer.objects.active=proxy
proxy.data.remesh_voxel_size=h*.008
bpy.ops.object.voxel_remesh()
bm=bmesh.new();bm.from_mesh(proxy.data)
remaining=set(bm.verts);islands=[]
while remaining:
    seed=remaining.pop();component={seed};stack=[seed]
    while stack:
        v=stack.pop()
        for edge in v.link_edges:
            other=edge.other_vert(v)
            if other in remaining:remaining.remove(other);component.add(other);stack.append(other)
    islands.append(component)
main=max(islands,key=len)
discard=[v for part in islands if part is not main for v in part]
if discard:bmesh.ops.delete(bm,geom=discard,context='VERTS')
bm.to_mesh(proxy.data);bm.free();print('PROXY_COMPONENTS',len(islands),'DISCARDED',len(discard))
smooth=proxy.modifiers.new('ProxySmooth','SMOOTH');smooth.factor=1; smooth.iterations=3;bpy.ops.object.modifier_apply(modifier=smooth.name)
bpy.ops.object.select_all(action='DESELECT');proxy.select_set(True);rig.select_set(True);bpy.context.view_layer.objects.active=rig
heat_error=None
try:bpy.ops.object.parent_set(type='ARMATURE_AUTO')
except RuntimeError as exc:heat_error=str(exc)
proxy_weighted=sum(sum(g.weight for g in v.groups)>1e-6 for v in proxy.data.vertices)
print('PROXY_WEIGHTING',proxy_weighted,len(proxy.data.vertices))
if proxy_weighted:
    for group in proxy.vertex_groups:body.vertex_groups.new(name=group.name)
    # Sample a continuous volume field. Nearest-surface projection switches
    # between near-overlapping cloth shells and creates sharp weight islands.
    from mathutils.kdtree import KDTree
    from collections import defaultdict
    proxy_kd=KDTree(len(proxy.data.vertices))
    for v in proxy.data.vertices:proxy_kd.insert(v.co,v.index)
    proxy_kd.balance()
    for v in body.data.vertices:
        values=defaultdict(float);total=0
        for _,idx,dist in proxy_kd.find_n(v.co,24):
            factor=1/(dist*dist+(h*.008)**2)
            total+=factor
            for g in proxy.data.vertices[idx].groups:values[g.group]+=g.weight*factor
        for idx,w in values.items():body.vertex_groups[idx].add([v.index],w/total,'REPLACE')
bpy.data.objects.remove(proxy,do_unlink=True)
if not any(m.type=='ARMATURE' for m in body.modifiers):
    mod=body.modifiers.new('Armature','ARMATURE');mod.object=rig;body.parent=rig
deform=[n for n in segments if n!='Root']
groups={n:body.vertex_groups.get(n) or body.vertex_groups.new(name=n) for n in deform}
unweighted=[]
for v in body.data.vertices:
    if sum(g.weight for g in v.groups)<1e-6:unweighted.append(v.index)
def distance(p,a,b):
    ab=b-a;t=max(0,min(1,(p-a).dot(ab)/max(ab.length_squared,1e-12)))
    return (p-a-ab*t).length
# Repair only vertices missed by the heat solver; disclose and inspect them.
for index in unweighted:
    p=body.data.vertices[index].co
    nearest=sorted((distance(p,*segments[n]),n) for n in deform)[:3]
    values=[1/max(d,h*.003)**4 for d,n in nearest];total=sum(values)
    for (d,n),weight in zip(nearest,values):groups[n].add([index],weight/total,'REPLACE')
bpy.ops.object.select_all(action='DESELECT');body.select_set(True);bpy.context.view_layer.objects.active=body
if args.kind!='torso':
    removed_leaks=0
    vest_vertices=set()
    if args.kind=='cat':
        import numpy as np
        mat=body.data.materials[0]
        pbs=next(n for n in mat.node_tree.nodes if n.type=='BSDF_PRINCIPLED')
        texture=pbs.inputs['Base Color'].links[0].from_node.image
        tw,th=texture.size
        pixels=np.empty(tw*th*4,dtype=np.float32);texture.pixels.foreach_get(pixels);pixels=pixels.reshape(th,tw,4)
        for loop,uv in zip(body.data.loops,body.data.uv_layers.active.data):
            u,v=uv.uv
            r,g,b=pixels[min(th-1,int(v*th)),min(tw-1,int(u*tw)),:3]
            if g>r*1.1 and g>b*1.05:vest_vertices.add(loop.vertex_index)
    for v in body.data.vertices:
        z=v.co.z/h;x=abs(v.co.x)/h
        side='Left' if v.co.x>=0 else 'Right'
        allowed=None
        leg_distance=min(distance(v.co,*segments[side+n]) for n in ('UpperLeg','LowerLeg','Foot'))
        arm_distance=min(distance(v.co,*segments[side+n]) for n in ('UpperArm','LowerArm','Hand'))
        if z<hips*.92 and leg_distance<arm_distance:
            allowed={'Hips',side+'UpperLeg',side+'LowerLeg',side+'Foot',side+'Toes'}
        elif args.kind=='human' and .54<z<.77 and x<.11:
            allowed={'Hips','Spine','Chest','Neck'}
        elif args.kind=='cat' and .34<z<.67 and (v.index in vest_vertices or x<.15):
            allowed={'Hips','Spine','Chest','Neck'}
        if allowed:
            for entry in list(v.groups):
                if body.vertex_groups[entry.group].name not in allowed:
                    body.vertex_groups[entry.group].remove([v.index]);removed_leaks+=1
            if sum(e.weight for e in v.groups)<1e-8:groups['Hips' if z<.54 else 'Chest'].add([v.index],1,'REPLACE')
    print('ANATOMICAL_WEIGHT_LEAKS_REMOVED',removed_leaks)
if args.kind=='human':
    for v in body.data.vertices:
        if v.co.z>.825*h:
            for entry in list(v.groups):body.vertex_groups[entry.group].remove([v.index])
            groups['Head'].add([v.index],1,'REPLACE')
        elif args.name.endswith('_lod1') and abs(v.co.x)<.14*h and v.co.z>.50*h:
            z=v.co.z/h
            marks=[(.50,'Hips'),(.60,'Spine'),(.72,'Chest'),(.825,'Head')]
            for entry in list(v.groups):body.vertex_groups[entry.group].remove([v.index])
            for (lo,b1),(hi,b2) in zip(marks,marks[1:]):
                if lo<=z<=hi:
                    t=(z-lo)/(hi-lo);groups[b1].add([v.index],1-t,'REPLACE');groups[b2].add([v.index],t,'REPLACE');break
# UV seam duplicates must share exactly the same skin weights. Surface transfer
# can pick either side of the proxy and otherwise open visible cracks in motion.
from collections import defaultdict
from mathutils.kdtree import KDTree
# Close cloth layers need the same continuous weight field, otherwise heat
# weights on near-coincident shells pull them through each other.
kd=KDTree(len(body.data.vertices))
weights=[]
for v in body.data.vertices:
    kd.insert(v.co,v.index)
    weights.append({g.group:g.weight for g in v.groups})
kd.balance()
radius=h*.012
smoothed=[]
for v in body.data.vertices:
    tally=defaultdict(float);total=0
    for _,idx,dist in kd.find_n(v.co,20):
        if dist>radius:continue
        factor=(1-dist/radius)**2
        total+=factor
        for gi,w in weights[idx].items():tally[gi]+=w*factor
    smoothed.append({gi:w/total for gi,w in tally.items()})
for v,new in zip(body.data.vertices,smoothed):
    for e in list(v.groups):body.vertex_groups[e.group].remove([v.index])
    for gi,w in sorted(new.items(),key=lambda kv:kv[1],reverse=True)[:4]:body.vertex_groups[gi].add([v.index],w,'REPLACE')
seams=defaultdict(list)
for v in body.data.vertices:
    seams[tuple(round(c/(h*.00001)) for c in v.co)].append(v)
seam_count=0
for vertices in seams.values():
    if len(vertices)<2:continue
    totals=defaultdict(float)
    for v in vertices:
        for g in v.groups:totals[g.group]+=g.weight/len(vertices)
    strongest=sorted(totals.items(),key=lambda kv:kv[1],reverse=True)[:4]
    weight_sum=sum(w for _,w in strongest)
    ids=[v.index for v in vertices]
    for group in body.vertex_groups:group.remove(ids)
    for group,weight in strongest:body.vertex_groups[group].add(ids,weight/weight_sum,'REPLACE')
    seam_count+=len(vertices)
print('UV_SEAM_WEIGHTS_UNIFIED',seam_count)
bpy.ops.object.vertex_group_limit_total(limit=4)
bpy.ops.object.vertex_group_normalize_all(lock_active=False)
for p in body.data.polygons:p.use_smooth=True
scene=bpy.context.scene;scene.render.fps=24;scene.frame_start=1;scene.frame_end=73
scene.camera.location=(0,-h*3,h*.52)
scene.camera.rotation_euler=(Vector((0,0,h*.52))-scene.camera.location).to_track_quat('-Z','Y').to_euler()
for pb in rig.pose.bones:pb.rotation_mode='XYZ'
# Feet remain planted. Individual joints animate; the mesh object has no keys.
for frame in range(1,74,6):
    phase=2*math.pi*(frame-1)/72
    rest_arm=max(0,min(math.radians(25),math.atan2(elbow_x-shoulder_x,h*(shoulder_z-elbow_z))-math.radians(8))) if args.kind=='human' else math.radians(8)
    if args.rest_arm is not None:rest_arm=math.radians(args.rest_arm)
    rotations={
        'Spine':(math.radians(.45)*math.sin(phase),0,0),
        'Chest':(math.radians(.65)*math.sin(phase+.2),0,math.radians(.25)*math.sin(phase)),
        'Neck':(0,math.radians(1.3)*math.sin(phase),0),
        'Head':(math.radians(.55)*math.sin(phase+.35),math.radians(.8)*math.sin(phase+.2),0),
        'LeftShoulder':(0,0,math.radians(.35)*math.sin(phase+.3)),
        'RightShoulder':(0,0,-math.radians(.35)*math.sin(phase+.3)),
        'LeftUpperArm':(0,0,-rest_arm+math.radians(.5)*math.sin(phase)),
        'RightUpperArm':(0,0,rest_arm-math.radians(.5)*math.sin(phase)),
        'LeftLowerArm':(math.radians(5)+math.radians(.8)*math.sin(phase+.4),0,0),
        'RightLowerArm':(math.radians(5)-math.radians(.65)*math.sin(phase+.5),0,0),
        'LeftHand':(0,math.radians(.4)*math.sin(phase),0),
        'RightHand':(0,-math.radians(.4)*math.sin(phase),0),
    }
    if args.kind=='cat':rotations['Tail']=(0,math.radians(3)*math.sin(phase),math.radians(2)*math.sin(phase))
    for name,value in rotations.items():
        rig.pose.bones[name].rotation_euler=value
        rig.pose.bones[name].keyframe_insert('rotation_euler',frame=frame,group=name)
rig.animation_data.action.name='Idle'
scene.frame_set(1)
bpy.ops.wm.save_as_mainfile(filepath=str(out/(args.name+'_rigged.blend')))
bpy.ops.object.select_all(action='DESELECT');body.select_set(True);rig.select_set(True);bpy.context.view_layer.objects.active=rig
params={'filepath':str(out/(args.name+'.glb')),'export_format':'GLB','use_selection':True,'export_yup':True,'export_animations':True,'export_force_sampling':True,'export_all_influences':False}
allowed=bpy.ops.export_scene.gltf.get_rna_type().properties.keys()
bpy.ops.export_scene.gltf(**{k:v for k,v in params.items() if k in allowed})
for label,frame in [('idle_start',1),('idle_breath',19),('idle_return',55)]:
    scene.frame_set(frame);scene.render.filepath=str(out/(label+'.png'));bpy.ops.render.render(write_still=True)
scene.frame_set(1)
rig.animation_data.action=None
for pb in rig.pose.bones:pb.rotation_euler=(0,0,0)
rig.pose.bones['LeftLowerArm'].rotation_euler.x=math.radians(38)
rig.pose.bones['RightUpperArm'].rotation_euler.z=math.radians(-12)
if args.kind!='torso':rig.pose.bones['LeftLowerLeg'].rotation_euler.x=math.radians(18)
scene.render.filepath=str(out/'joint_deformation_test.png');bpy.ops.render.render(write_still=True)
report={'name':args.name,'kind':args.kind,'height_m':h,'input_faces':original_faces,'gameplay_faces':len(body.data.polygons),
        'bones':len(rigdata.bones),'idle_frames':73,'fps':24,'heat_error':heat_error,
        'vertices_repaired_after_heat':len(unweighted),'vertices':len(body.data.vertices),
        'proxy_vertices_weighted':proxy_weighted,
        'max_influences':max(len(v.groups) for v in body.data.vertices),
        'unweighted_final':sum(sum(g.weight for g in v.groups)<1e-6 for v in body.data.vertices),
        'boundary_edges_before_weld':boundary_before,'boundary_edges_after_weld':boundary_after,
        'status':'PENDING_VISUAL_REVIEW_OF_REST_AND_JOINT_POSES'}
(out/'rig_inspection.json').write_text(json.dumps(report,indent=2))
print('CHARACTER_RIG_EXPORTED',json.dumps(report))
