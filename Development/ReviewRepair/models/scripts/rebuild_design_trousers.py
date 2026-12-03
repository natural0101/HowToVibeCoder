import bpy,bmesh,math,sys,json,numpy as np
from pathlib import Path
from mathutils import Vector
p=Path(__file__).parents[1];name='f2_employee_design_lead';out=p/'candidates'/name
bpy.ops.wm.open_mainfile(filepath=str(p/'candidates/design_volume'/(name+'_rigged.blend')))
body=next(o for o in bpy.context.scene.objects if o.type=='MESH' and any(m.type=='ARMATURE' for m in o.modifiers));rig=next(o for o in bpy.context.scene.objects if o.type=='ARMATURE')
action=rig.animation_data.action;rig.animation_data.action=None
for pb in rig.pose.bones:pb.matrix_basis.identity()
bpy.context.view_layer.update()
mat=body.data.materials[0];pbs=next(n for n in mat.node_tree.nodes if n.type=='BSDF_PRINCIPLED');tex=pbs.inputs['Base Color'].links[0].from_node.image;tw,th=tex.size
pixels=np.empty(tw*th*4,dtype=np.float32);tex.pixels.foreach_get(pixels);pixels=pixels.reshape(th,tw,4)
def color(face):
    values=[]
    for i in face.loop_indices:
        uv=body.data.uv_layers.active.data[i].uv;values.append(pixels[int(uv.y*th)%th,int(uv.x*tw)%tw,:3])
    return np.mean(values,axis=0)
remove=[];cream=[]
for face in body.data.polygons:
    center=sum((body.data.vertices[i].co for i in face.vertices),Vector())/len(face.vertices)
    r,g,b=color(face)
    blue=b>r*1.35 and b>g*1.08
    if .16<center.z<.975 and abs(center.x)<.355 and not blue and (center.z<.89 or max(r,g,b)>.3):
        remove.append(face.index)
        if .25<center.z<.6 and center.y<0 and r>.4 and g>.4:cream.append((r,g,b))
bm=bmesh.new();bm.from_mesh(body.data);bm.faces.ensure_lookup_table()
bmesh.ops.delete(bm,geom=[bm.faces[i] for i in remove],context='FACES')
loose=[v for v in bm.verts if not v.link_faces]
if loose:bmesh.ops.delete(bm,geom=loose,context='VERTS')
bm.to_mesh(body.data);bm.free()
cloth=bpy.data.materials.new('CreamTailoredCloth');cloth.use_nodes=True;cloth.use_backface_culling=True
bs=cloth.node_tree.nodes.get('Principled BSDF');base=np.median(np.array(cream),axis=0) if cream else (.8,.76,.65)
base=np.power(base,2.2);bs.inputs['Base Color'].default_value=(*base,1);bs.inputs['Roughness'].default_value=.87
bs.inputs['Sheen Weight'].default_value=.10
verts=[];faces=[];weights=[];uvcoords=[];count=48;rows=30
for side,sign in [('Left',1),('Right',-1)]:
    start=len(verts)
    for j in range(rows):
        t=j/(rows-1);z=.181+.79*t
        cx=sign*(.134-.025*t);cy=-.014+.012*t
        rx=.107+.012*math.sin(math.pi*t);ry=.080+.025*t
        for i in range(count):
            a=2*math.pi*i/count
            fold=(.0023*math.sin(5*a+.7)*math.sin(math.pi*t)+.0018*math.sin(9*a-2*t))*math.sin(math.pi*t)
            x=cx+(rx+fold)*math.cos(a);y=cy+(ry+fold)*math.sin(a)
            verts.append((x,y,z));uvcoords.append((i/count,t))
            hip=max(0,min(1,(z-.76)/.12));knee=max(0,min(1,(.54-z)/.20))
            weights.append({ 'Hips':hip,side+'UpperLeg':(1-hip)*(1-knee),side+'LowerLeg':(1-hip)*knee })
    for j in range(rows-1):
        for i in range(count):
            n=(i+1)%count;a=start+j*count+i;b=start+j*count+n;faces.append((a,b,b+count,a+count))
    # Inset folded hem with an open, closed-edged cuff, rather than a paper rim.
    inner=len(verts)
    for i in range(count):
        outer=Vector(verts[start+i]);outer.x=sign*.134+(outer.x-sign*.134)*.96;outer.y=-.014+(outer.y+.014)*.96;outer.z+=.008
        verts.append(tuple(outer));uvcoords.append((i/count,.01));weights.append({side+'LowerLeg':1})
    for i in range(count):n=(i+1)%count;faces.append((start+n,start+i,inner+i,inner+n))
    faces.append(tuple(start+(rows-1)*count+i for i in range(count)))
mesh=bpy.data.meshes.new('TailoredTrousersMesh');mesh.from_pydata(verts,[],faces);mesh.update()
obj=bpy.data.objects.new('TailoredTrousers',mesh);bpy.context.collection.objects.link(obj);obj.data.materials.append(cloth)
uv=obj.data.uv_layers.new(name='ClothUV')
for face in mesh.polygons:
    face.use_smooth=True
    for li in face.loop_indices:uv.data[li].uv=uvcoords[mesh.loops[li].vertex_index]
for n in ['Hips','LeftUpperLeg','LeftLowerLeg','RightUpperLeg','RightLowerLeg']:obj.vertex_groups.new(name=n)
for i,values in enumerate(weights):
    for n,w in values.items():
        if w>0:obj.vertex_groups[n].add([i],w,'REPLACE')
obj.parent=rig;mod=obj.modifiers.new('ClothSkin','ARMATURE');mod.object=rig
# Original UVs and head/hair identity are unchanged; separate hair roughness.
hair=mat.copy();hair.name='MatteCurls';body.data.materials.append(hair);hbs=next(n for n in hair.node_tree.nodes if n.type=='BSDF_PRINCIPLED')
for socket,value in [('Roughness',.76),('Metallic',0)]:
    for link in list(hbs.inputs[socket].links):hair.node_tree.links.remove(link)
    hbs.inputs[socket].default_value=value
for face in body.data.polygons:
    c=sum((body.data.vertices[i].co for i in face.vertices),Vector())/len(face.vertices)
    if c.z>1.28 and max(color(face))<.17:face.material_index=1
for image in bpy.data.images:
    if image.name not in {'Render Result','Viewer Node'} and max(image.size)>2048:image.scale(2048,2048);image.pack()
for m in body.data.materials:m.use_backface_culling=True
rig.animation_data.action=action;bpy.context.scene.frame_set(1)
bpy.ops.object.select_all(action='DESELECT');body.select_set(True);obj.select_set(True);rig.select_set(True)
bpy.ops.wm.save_as_mainfile(filepath=str(out/(name+'.blend')))
bpy.ops.export_scene.gltf(filepath=str(out/(name+'.glb')),export_format='GLB',use_selection=True,export_animations=True,export_force_sampling=True)
print('REBUILT_TROUSERS',json.dumps({'removed_source_faces':len(remove),'new_quad_faces':len(faces),'new_vertices':len(verts),'cream_color':list(map(float,base))}))

