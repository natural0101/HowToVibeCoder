"""CPU assembly: canonical body, retained rig/Idle and v4 portrait modules. No render."""
from pathlib import Path
import bpy,bmesh,json,hashlib,math,struct
import numpy as np
from mathutils import Vector
O=Path(__file__).parent;BASE=O.parent/'viktoria_modular_cpu_v4_20261203';MASTER=Path('C:/Users/se-20/.gemini/antigravity/scratch/HowToVibeCoder_Unity/Assets/Models/Floor4_Characters/f4_hr_viktoria.glb')
bpy.ops.wm.read_factory_settings(use_empty=True);bpy.ops.import_scene.gltf(filepath=str(MASTER))
rig=next(o for o in bpy.data.objects if o.type=='ARMATURE');body=next(o for o in bpy.data.objects if o.type=='MESH')
action=rig.animation_data.action;rig.animation_data.action=None
for pb in rig.pose.bones:pb.matrix_basis.identity()
bpy.context.view_layer.update()
rig_contract={b.name:[list(r) for r in b.matrix_local] for b in rig.data.bones}
# Retain the source garment and body vertex data exactly; only remove replaced head/neck faces.
bm=bmesh.new();bm.from_mesh(body.data);bm.faces.ensure_lookup_table()
bs=next(n for n in body.data.materials[0].node_tree.nodes if n.type=='BSDF_PRINCIPLED')
tex=bs.inputs['Base Color'].links[0].from_node.image;tw,th=tex.size;pixels=np.empty(tw*th*4,dtype=np.float32);tex.pixels.foreach_get(pixels);pixels=pixels.reshape(th,tw,4);uv=bm.loops.layers.uv.active
remove=[];retained=[];removed_bounds=[]
for f in bm.faces:
 p=body.matrix_world@f.calc_center_median();kill=p.z>1.54
 if not kill and p.z>1.49 and abs(p.x)<.080:
  samples=[pixels[int(l[uv].uv.y*th)%th,int(l[uv].uv.x*tw)%tw,:3] for l in f.loops];r,g,b=np.mean(samples,axis=0);kill=r>.25 and r>b*1.15
 if kill:remove.append(f);removed_bounds.append(p)
 else:retained.append(f.index)
original_faces=len(bm.faces);bmesh.ops.delete(bm,geom=remove,context='FACES')
loose=[v for v in bm.verts if not v.link_faces]
if loose:bmesh.ops.delete(bm,geom=loose,context='VERTS')
bm.to_mesh(body.data);bm.free()
# Append the approved portrait source rather than round-tripping away vertex colors/materials.
with bpy.data.libraries.load(str(BASE/'portrait_candidate.blend'),link=False) as (src,dst):dst.objects=list(src.objects)
parts=[]
for o in dst.objects:
 if o is not None:
  bpy.context.scene.collection.objects.link(o)
  if o.type=='MESH':parts.append(o)
head=next(o for o in parts if o.name.startswith('viktoria_HeadSkin'))
for o in parts:
 bpy.ops.object.select_all(action='DESELECT');o.select_set(True);bpy.context.view_layer.objects.active=o;bpy.ops.object.transform_apply(location=True,rotation=True,scale=True)
# Remove only the portrait's bust flange, create an anatomical neck continuation into collar.
bm=bmesh.new();bm.from_mesh(head.data)
bmesh.ops.bisect_plane(bm,geom=list(bm.verts)+list(bm.edges)+list(bm.faces),dist=.00001,plane_co=(0,0,-.34),plane_no=(0,0,1),clear_inner=True,clear_outer=False)
edges=[e for e in bm.edges if e.is_boundary and all(abs(v.co.z+.34)<.0001 for v in e.verts)]
assert edges,'No neck boundary'
ex=bmesh.ops.extrude_edge_only(bm,edges=edges)
for v in ex['geom']:
 if isinstance(v,bmesh.types.BMVert):v.co.z=-.49
bmesh.ops.recalc_face_normals(bm,faces=list(bm.faces));bm.to_mesh(head.data);bm.free()
modules=[]
for o in parts:
 for v in o.data.vertices:
  v.co=v.co*.35+Vector((0,.04,1.60))
  if o==head and v.co.z<1.54:
   t=max(0,min(1,(1.54-v.co.z)/.075));v.co.x*=1-.60*t;v.co.y=.04+(v.co.y-.04)*(1-.78*t)
 o.vertex_groups.clear();ng=o.vertex_groups.new(name='Neck');hg=o.vertex_groups.new(name='Head')
 for v in o.data.vertices:
  t=max(0,min(1,(v.co.z-1.49)/.05)) if o==head else 1.;t=t*t*(3-2*t)
  if t<1:ng.add([v.index],1-t,'REPLACE')
  if t>0:hg.add([v.index],t,'REPLACE')
 mod=o.modifiers.new('CanonicalHeadRig','ARMATURE');mod.object=rig;o.parent=rig
 for f in o.data.polygons:f.use_smooth=True
 modules.append({'name':o.name,'vertices':len(o.data.vertices),'triangles':sum(len(f.vertices)-2 for f in o.data.polygons),'zRange':[min(v.co.z for v in o.data.vertices),max(v.co.z for v in o.data.vertices)]})
assert rig_contract=={b.name:[list(r) for r in b.matrix_local] for b in rig.data.bones}
rig.animation_data.action=action;bpy.context.scene.frame_set(1)
bpy.ops.object.select_all(action='DESELECT');rig.select_set(True);body.select_set(True)
for o in parts:o.select_set(True)
bpy.context.view_layer.objects.active=rig
bpy.ops.wm.save_as_mainfile(filepath=str(O/'f4_hr_viktoria_v4.blend'))
bpy.ops.export_scene.gltf(filepath=str(O/'f4_hr_viktoria_v4.glb'),export_format='GLB',use_selection=True,export_animations=True,export_force_sampling=True)
report={'status':'ROOT_ASSEMBLY_REVIEW_REQUIRED','canonicalSource':str(MASTER),'canonicalSha256':hashlib.sha256(MASTER.read_bytes()).hexdigest(),'portraitSource':str(BASE),'bones':len(rig.data.bones),'rigRestMatricesUnchanged':True,'preservedAction':action.name,'originalBodyFaces':original_faces,'replacedHeadFaces':len(remove),'retainedBodyFaces':len(body.data.polygons),'retainedBodyFaceOriginalIndices':retained,'bodyPositionsUvsWeightsNotAltered':True,'portraitUniformScale':.35,'portraitOffset':[0,.04,1.6],'neckTaperBelow':1.54,'neckBlendRange':[1.49,1.54],'neckExtensionBottom':1.4285,'modules':modules,'renders':0}
(O/'assembly_report.json').write_text(json.dumps(report,indent=2));print('ASSEMBLED',json.dumps({k:v for k,v in report.items() if k!='retainedBodyFaceOriginalIndices'}))
