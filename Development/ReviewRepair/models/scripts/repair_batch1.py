import bpy,bmesh,sys,json,math,numpy as np
from pathlib import Path
from mathutils import Vector
root=Path(__file__).parents[1]
name=sys.argv[sys.argv.index('--')+1]
args=sys.argv[sys.argv.index('--')+1:]
source=Path(args[1]) if len(args)>1 else root/'backups'/(name+'.glb');out=root/'candidates'/name;out.mkdir(parents=True,exist_ok=True)
bpy.ops.wm.read_factory_settings(use_empty=True);bpy.ops.import_scene.gltf(filepath=str(source))
rig=next(o for o in bpy.context.scene.objects if o.type=='ARMATURE')
body=next(o for o in bpy.context.scene.objects if o.type=='MESH' and any(m.type=='ARMATURE' for m in o.modifiers))
action=rig.animation_data.action if rig.animation_data else None
if rig.animation_data:rig.animation_data.action=None
for pb in rig.pose.bones:pb.matrix_basis.identity()
bpy.context.view_layer.update()
coords=[body.matrix_world@v.co for v in body.data.vertices]
height=max(v.z for v in coords)-min(v.z for v in coords)
mat=body.data.materials[0];pbs=next(n for n in mat.node_tree.nodes if n.type=='BSDF_PRINCIPLED')
tex=pbs.inputs['Base Color'].links[0].from_node.image;tw,th=tex.size
pixels=np.empty(tw*th*4,dtype=np.float32);tex.pixels.foreach_get(pixels);pixels=pixels.reshape(th,tw,4)
colors=np.zeros((len(coords),3));ct=np.zeros(len(coords))
for loop,uv in zip(body.data.loops,body.data.uv_layers.active.data):
    u,v=uv.uv;colors[loop.vertex_index]+=pixels[int(v*th)%th,int(u*tw)%tw,:3];ct[loop.vertex_index]+=1
colors/=np.maximum(ct[:,None],1)
groups={g.name:g for g in body.vertex_groups}
def put(index,weights):
    for g in list(body.data.vertices[index].groups):body.vertex_groups[g.group].remove([index])
    total=sum(weights.values())
    for n,w in weights.items():
        if w>1e-8:groups[n].add([index],w/total,'REPLACE')
def keep(index,names,fallback):
    old={body.vertex_groups[g.group].name:g.weight for g in body.data.vertices[index].groups if body.vertex_groups[g.group].name in names}
    put(index,old if sum(old.values())>1e-6 else {fallback:1})
report={'name':name,'height':height,'source':str(source)}
if name=='f2_employee_cat_teamlead':
    tail=[];vest=[]
    for i,(p,c) in enumerate(zip(coords,colors)):
        x,y,z=p;r,g,b=c
        if z<.45 and (y>.15 or (y>.095 and max(r,g,b)>.25 and abs(r-g)<.16)):
            tail.append(i)
            t=max(0,min(1,(-x-.17)/.15));put(i,{'Tail':1-t,'TailTip':t})
        elif len(args)==1 and .35<z<.76 and g>r*1.10 and g>b*1.05:
            vest.append(i)
            t=max(0,min(1,(z-.43)/.23));put(i,{'Hips':1-t,'Chest':t})
    # Remove loose whisker fragments only: isolated components on the muzzle,
    # not connected ear/face triangles. UV duplicates are joined on a proxy
    # later for topology checks, never by deleting textured source seams.
    report.update(tail_vertices=len(tail),vest_vertices=len(vest),tail_leg_weight_sum=sum(g.weight for i in tail for g in body.data.vertices[i].groups if any(n in body.vertex_groups[g.group].name for n in ['Leg','Foot','Toes'])))
    proxy=bmesh.new();proxy.from_mesh(body.data);source_face=proxy.faces.layers.int.new('SourceFace')
    for i,f in enumerate(proxy.faces):f[source_face]=i
    for v in proxy.verts:v.co=body.matrix_world@v.co
    bmesh.ops.remove_doubles(proxy,verts=list(proxy.verts),dist=.0001)
    remaining=set(proxy.faces);remove_faces=set()
    while remaining:
        face=remaining.pop();component={face};todo=[face]
        while todo:
            face=todo.pop()
            for v in face.verts:
                for other in v.link_faces:
                    if other in remaining:remaining.remove(other);component.add(other);todo.append(other)
        if len(component)<20:
            verts={v for f in component for v in f.verts}
            if min(v.co.z for v in verts)>.80 and max(v.co.z for v in verts)<.92 and max(v.co.y for v in verts)<-.25:
                remove_faces.update(f[source_face] for f in component)
    proxy.free()
    bm=bmesh.new();bm.from_mesh(body.data);bm.faces.ensure_lookup_table()
    bmesh.ops.delete(bm,geom=[bm.faces[i] for i in remove_faces],context='FACES')
    invalid=[e for e in bm.edges if not e.is_manifold and not e.is_boundary]
    if invalid:bmesh.ops.split_edges(bm,edges=invalid)
    loose=[v for v in bm.verts if not v.link_faces]
    if loose:bmesh.ops.delete(bm,geom=loose,context='VERTS')
    bm.to_mesh(body.data);bm.free()
    report.update(removed_whisker_fragment_faces=len(remove_faces),split_nonmanifold_edges=len(invalid))
elif name=='f2_employee_design_lead':
    trousers=[];shirt=[];hands=[]
    for i,(p,c) in enumerate(zip(coords,colors)):
        x,y,z=p;r,g,b=c;side='Left' if x>=0 else 'Right'
        if z<height*.56 and abs(x)<height*.20 and r>.27 and g>.25 and b>.15 and max(r,g,b)-min(r,g,b)<.30:
            trousers.append(i)
            # Cloth waist follows hips; whole trouser leg follows its leg chain.
            if z>height*.47:put(i,{'Hips':1})
            else:keep(i,{'Hips',side+'UpperLeg',side+'LowerLeg',side+'Foot',side+'Toes'},side+'UpperLeg')
        elif height*.43<z<height*.74 and b>r*1.4 and b>g*1.10 and abs(x)<height*(.15 if z<height*.60 else .10):
            shirt.append(i)
            t=max(0,min(1,(z/height-.47)/.24));put(i,{'Hips':1-t,'Chest':t})
        elif height*.40<z<height*.61 and abs(x)>height*.15 and r>g*1.25 and r>b*1.25:
            hands.append(i);keep(i,{side+'LowerArm',side+'Hand'},side+'Hand')
    # Hair receives a dedicated physically plausible roughness; the source
    # texture and silhouette are kept. Assign faces on the actual hair region.
    hair=mat.copy();hair.name='DesignLead_MatteHair';body.data.materials.append(hair);hbs=next(n for n in hair.node_tree.nodes if n.type=='BSDF_PRINCIPLED')
    for link in list(hbs.inputs['Roughness'].links):hair.node_tree.links.remove(link)
    hbs.inputs['Roughness'].default_value=.76
    for link in list(hbs.inputs['Metallic'].links):hair.node_tree.links.remove(link)
    hbs.inputs['Metallic'].default_value=0
    hair_faces=0
    for face in body.data.polygons:
        z=sum(coords[i].z for i in face.vertices)/len(face.vertices)
        color=np.mean(colors[list(face.vertices)],axis=0)
        if z>height*.78 and max(color)<.16:face.material_index=1;hair_faces+=1
    report.update(trouser_vertices=len(trousers),shirt_vertices=len(shirt),hand_vertices=len(hands),matte_hair_faces=hair_faces)
# All textures share the same UVs and are uniformly downsized to 2K; no atlas
# substitution between separately-baked LODs.
images=set()
for m in body.data.materials:
    m.use_backface_culling=True
    for n in m.node_tree.nodes:
        if n.type=='TEX_IMAGE' and n.image:images.add(n.image)
for img in images:
    if max(img.size)>2048:img.scale(2048,2048);img.pack()
bpy.ops.object.select_all(action='DESELECT');body.select_set(True);bpy.context.view_layer.objects.active=body
bpy.ops.object.vertex_group_limit_total(limit=4);bpy.ops.object.vertex_group_normalize_all(lock_active=False)
if action:rig.animation_data_create();rig.animation_data.action=action
bpy.context.scene.frame_set(1)
bpy.ops.wm.save_as_mainfile(filepath=str(out/(name+'.blend')))
rig.select_set(True)
bpy.ops.export_scene.gltf(filepath=str(out/(name+'.glb')),export_format='GLB',use_selection=True,export_animations=True,export_force_sampling=True)
report.update(triangles=len(body.data.polygons),unweighted=sum(sum(g.weight for g in v.groups)<1e-6 for v in body.data.vertices),texture_sizes=[list(i.size) for i in images])
(out/'repair_metrics.json').write_text(json.dumps(report,indent=2));print('REPAIR',json.dumps(report))
