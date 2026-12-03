"""Local LOD neck repair: protect source neck through selection-limited reduction.
No face re-sculpt, hair or garment change. Writes new v5b candidates only.
"""
from pathlib import Path
import bpy,json,hashlib,struct,math
S=Path(__file__).parent;BASE=S.parent/'models/candidates';OLD=BASE/'viktoria_optimized_v5a_20261203';SOURCE=BASE/'viktoria_tailored_modular_v5_20261203';O=BASE/'viktoria_optimized_v5b_20261203';O.mkdir(exist_ok=True)
def signature(o):return hashlib.sha256(b''.join(struct.pack('3f',*v.co) for v in o.data.vertices)).hexdigest()
def neck_signature(o):
 rows=[]
 for v in o.data.vertices:
  if v.co.z<1.555:rows.append((tuple(v.co),tuple(sorted((o.vertex_groups[g.group].name,g.weight) for g in v.groups))))
 return hashlib.sha256(repr(sorted(rows)).encode()).hexdigest(),len(rows)
reports=[]
for level,target in [(0,30000),(1,16000),(2,6000)]:
 bpy.ops.wm.open_mainfile(filepath=str(OLD/f'Viktoria_LOD{level}.blend'));rig=bpy.data.objects['Armature'];old=bpy.data.objects['viktoria_HeadSkin'];mats=list(old.data.materials);unchanged={o.name:signature(o) for o in bpy.context.scene.objects if o.type=='MESH' and o!=old}
 bpy.data.objects.remove(old,do_unlink=True)
 with bpy.data.libraries.load(str(SOURCE/'Viktoria_Tailored_Modular_v5.blend'),link=False) as (available,loaded):loaded.objects=['viktoria_HeadSkin']
 head=loaded.objects[0];bpy.context.scene.collection.objects.link(head);head.parent=rig;head.modifiers.clear();head.data.materials.clear()
 for m in mats:head.data.materials.append(m)
 before,protected=neck_signature(head);head.data.calc_loop_triangles();total=len(head.data.loop_triangles);fixed=sum(any(head.data.vertices[i].co.z<=1.565 for i in t.vertices) for t in head.data.loop_triangles);upper=total-fixed;upperTarget=max(2000,target-fixed)
 bpy.ops.object.select_all(action='DESELECT');head.select_set(True);bpy.context.view_layer.objects.active=head
 bpy.context.tool_settings.mesh_select_mode=(True,False,False)
 for v in head.data.vertices:v.select=v.co.z>1.565
 for e in head.data.edges:e.select=all(head.data.vertices[i].select for i in e.vertices)
 for p in head.data.polygons:p.select=all(head.data.vertices[i].select for i in p.vertices)
 bpy.ops.object.mode_set(mode='EDIT');bpy.ops.mesh.decimate(ratio=min(1.,upperTarget/upper));bpy.ops.object.mode_set(mode='OBJECT')
 # Head above the protected neck is rigid on Head; leave all source neck
 # weights exact rather than re-normalizing or averaging the critical blend.
 after,count=neck_signature(head);assert before==after and protected==count,'Protected source neck changed'
 m=head.modifiers.new('Common anatomical skeleton','ARMATURE');m.object=rig
 assert unchanged=={o.name:signature(o) for o in bpy.context.scene.objects if o.type=='MESH' and o.name in unchanged}
 objects=[o for o in bpy.context.scene.objects if o.type=='MESH' and o.parent==rig and not o.name.startswith('REFERENCE')];triangles=sum(sum(len(p.vertices)-2 for p in o.data.polygons) for o in objects);headtris=sum(len(p.vertices)-2 for p in head.data.polygons)
 bpy.context.scene.frame_set(1);bpy.ops.wm.save_as_mainfile(filepath=str(O/f'Viktoria_LOD{level}.blend'))
 reports.append({'lod':level,'status':'NECK_REPAIR_CANDIDATE_ROOT_DEFORM_RECHECK_REQUIRED','totalTriangles':triangles,'headTriangles':headtris,'sourceProtectedNeckVertices':protected,'sourceProtectedNeckHash':before,'protectedNeckExact':True,'selectionMinimumZ':1.565,'sourceFixedNeckTriangles':fixed,'allOtherMeshesGeometryUnchanged':True,'commonRigBones':49,'independentModules':len(objects)})
 print('NECK_REPAIR_LOD',level,'head',headtris,'total',triangles,'protected',protected,flush=True)
(O/'neck_repair_manifest.json').write_text(json.dumps(reports,indent=2));print('ALL_NECK_CANDIDATES_READY')
