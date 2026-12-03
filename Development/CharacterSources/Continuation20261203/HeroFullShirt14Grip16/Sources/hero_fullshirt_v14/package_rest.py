"""Package exact V14 as editable neutral49-rig candidate, never posed-only."""
from pathlib import Path
import bpy,json,hashlib
from mathutils import Matrix
O=Path(__file__).parent;P=O.parents[1]/'Neutral';P.mkdir(exist_ok=True)
source=O/'Hero_ModularShirt_Preview.blend';bpy.ops.wm.open_mainfile(filepath=str(source));sc=bpy.context.scene;sc.frame_set(1);rig=bpy.data.objects['Armature']
assert len(rig.data.bones)==49
pose={'sourceSHA256':hashlib.sha256(source.read_bytes()).hexdigest(),'status':'LAYERS_CPU_CORRECTED_ROOT_BOTH_VIEWS_PENDING_GRIP_REJECTED','boneBasis':{b.name:[list(r) for r in b.matrix_basis] for b in rig.pose.bones},'weaponWorld':[list(r) for r in bpy.data.objects['Shotgun_SawedOff_90s'].matrix_world]}
(P/'V14_PoseProfile.json').write_text(json.dumps(pose,indent=2))
rig.animation_data_clear()
for b in rig.pose.bones:
    assert not b.constraints
    b.matrix_basis=Matrix.Identity(4)
rig.data.pose_position='POSE';bpy.context.view_layer.update()
modules=[o for o in bpy.data.objects if o.type=='MESH' and o.name.startswith('MODULE_')]
rows=[]
for ob in sorted(modules,key=lambda x:x.name):
    ob.hide_set(False);ob.hide_render=False
    rows.append({'module':ob.name,'vertices':len(ob.data.vertices),'polygons':len(ob.data.polygons),'triangles':sum(len(p.vertices)-2 for p in ob.data.polygons),'materials':[m.name for m in ob.data.materials],'uvLayers':[u.name for u in ob.data.uv_layers],'maxInfluences':max(len(v.groups) for v in ob.data.vertices),'weightMaxError':max(abs(sum(g.weight for g in v.groups)-1) for v in ob.data.vertices),'skeleton':rig.name,'attributes':[a.name for a in ob.data.attributes if not a.name.startswith('.')],'status':'candidate-not-installed'})
for ob in bpy.data.objects:
    if ob.name=='Shotgun_SawedOff_90s' or ob.name.startswith(('REF_','SOURCE_')):ob.hide_render=True;ob.hide_set(True)
neutral=P/'Hero_FullShirt14.blend';bpy.ops.wm.save_as_mainfile(filepath=str(neutral))
bpy.ops.object.select_all(action='DESELECT')
for ob in modules+[rig]+[o for o in bpy.data.objects if o.name.startswith('Socket_')]:ob.select_set(True)
bpy.context.view_layer.objects.active=rig
bpy.ops.export_scene.gltf(filepath=str(P/'Hero_FullShirt14.glb'),export_format='GLB',use_selection=True,export_yup=True,export_skins=True,export_animations=False,export_def_bones=False)
manifest={'status':pose['status'],'GLBMode':'NEUTRAL_REST_WITH_SKIN_NO_ANIMATION_NOT_POSED_ONLY','bones':[b.name for b in rig.data.bones],'boneCount':49,'moduleCount':len(rows),'modules':rows,'referenceAnatomy':'Full REF_AnatomicalBody retained in editable blend, hidden fitting reference; not exported as duplicate visible skin','sourcePreviewSHA256':pose['sourceSHA256'],'neutralBlendSHA256':hashlib.sha256(neutral.read_bytes()).hexdigest(),'GLBSHA256':hashlib.sha256((P/'Hero_FullShirt14.glb').read_bytes()).hexdigest(),'sourceWarnings':['Layer corrections need root review on both views','Grip remains rejected','Inherited body custom-normal/deformation warnings remain; see source CPUreport','Semantic split uses original corner normal input; Blender output re-encoding max vector delta0.001179, not bit exact'],'AssetsChanged':False}
(P/'modules_manifest.json').write_text(json.dumps(manifest,indent=2));print(json.dumps({'modules':len(rows),'bones':49,'triangles':sum(r['triangles'] for r in rows),'GLBBytes':(P/'Hero_FullShirt14.glb').stat().st_size,'status':manifest['status']}))
