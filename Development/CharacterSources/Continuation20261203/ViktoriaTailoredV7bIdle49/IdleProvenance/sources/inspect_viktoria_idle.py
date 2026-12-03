from pathlib import Path
import bpy,json,math
S=Path(__file__).parent; B=S.parent/'models/candidates'; O=B/'viktoria_idle49_v1_20261203';O.mkdir(exist_ok=True)
def inspect(label):
 rig=next(o for o in bpy.data.objects if o.type=='ARMATURE')
 action=rig.animation_data.action if rig.animation_data else None
 report={'bones':[{'name':b.name,'parent':b.parent.name if b.parent else None,'head':list(b.head_local),'tail':list(b.tail_local)} for b in rig.data.bones],
 'action':action.name if action else None,'frameRange':list(action.frame_range) if action else None,'fps':bpy.context.scene.render.fps,'actions':[a.name for a in bpy.data.actions]}
 if action:
  phases=[]
  for f in [action.frame_range[0]+(action.frame_range[1]-action.frame_range[0])*i/8 for i in range(9)]:
   bpy.context.scene.frame_set(int(f),subframe=f-int(f));phases.append({'frame':f,'bones':{p.name:{'basis':[list(r) for r in p.matrix_basis],'matrix':[list(r) for r in p.matrix]} for p in rig.pose.bones}})
  report['phases']=phases
 (O/(label+'_inspection.json')).write_text(json.dumps(report,indent=2))
 print(label,json.dumps({k:v for k,v in report.items() if k not in ['bones','phases']}), 'bones',[b['name'] for b in report['bones']])
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.gltf(filepath='C:/Users/se-20/.gemini/antigravity/scratch/HowToVibeCoder_Unity/Assets/Models/Floor4_Characters/f4_hr_viktoria.glb')
inspect('canonical')
bpy.ops.wm.open_mainfile(filepath=str(B/'viktoria_optimized_v5b_20261203/Viktoria_LOD0.blend'))
inspect('candidate')
