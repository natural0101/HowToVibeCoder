from pathlib import Path
import bpy,bmesh,json,math
O=Path(__file__).parent;manifest=json.loads((O/'module_manifest.json').read_text());names={m['name'] for m in manifest['modules']}
bpy.ops.wm.open_mainfile(filepath=str(O/'Viktoria_Tailored_Modular.blend'));rig=bpy.data.objects['Armature'];rows=[]
for name in sorted(names):
 o=bpy.data.objects[name];bm=bmesh.new();bm.from_mesh(o.data);zero=sum(f.calc_area()<1e-12 for f in bm.faces);nonman=sum(not e.is_manifold and not e.is_boundary for e in bm.edges);boundary=sum(e.is_boundary for e in bm.edges);bm.free()
 bad=sum(abs(sum(g.weight for g in v.groups)-1)>1e-4 for v in o.data.vertices);unweighted=sum(not v.groups for v in o.data.vertices);unknown={o.vertex_groups[g.group].name for v in o.data.vertices for g in v.groups if o.vertex_groups[g.group].name not in rig.data.bones}
 rows.append({'module':name,'vertices':len(o.data.vertices),'zeroAreaFaces':zero,'internalNonmanifoldEdges':nonman,'boundaryEdges':boundary,'invalidWeights':bad,'unweighted':unweighted,'unknownBones':sorted(unknown)})
 bpy.ops.object.select_all(action='DESELECT');o.select_set(True);rig.select_set(True);bpy.context.view_layer.objects.active=rig
 bpy.ops.export_scene.gltf(filepath=str(O/'modules'/(name+'.glb')),export_format='GLB',use_selection=True,export_skins=True,export_animations=False)
result={'modules':rows,'pass':all(r['zeroAreaFaces']==r['internalNonmanifoldEdges']==r['invalidWeights']==r['unweighted']==0 and not r['unknownBones'] for r in rows),'status':'STRUCTURE_CHECKED_VISUAL_REQUIRED'}
(O/'structural_check.json').write_text(json.dumps(result,indent=2));print('STRUCTURE',json.dumps(result));assert result['pass']
