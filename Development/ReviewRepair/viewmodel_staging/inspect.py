import bpy,json,sys
from pathlib import Path
from mathutils import Vector
P=Path(r'C:\Users\se-20\.gemini\antigravity\scratch\HowToVibeCoder_Unity')
S=Path(__file__).parent
results={}
for path in ['Assets/Models/Weapons/fps_hands_shotgun.glb','Assets/Models/Weapons/fps_hands_solder.glb','Assets/Models/Hero/Hero90s_Unity.glb']:
 bpy.ops.wm.read_factory_settings(use_empty=True)
 bpy.ops.import_scene.gltf(filepath=str(P/path))
 out=[]
 for o in bpy.context.scene.objects:
  if o.type=='MESH':
   out.append(dict(name=o.name,matrix=[list(x) for x in o.matrix_world],verts=len(o.data.vertices),bounds=[list(min(v.co[k] for v in o.data.vertices) for k in range(3)),list(max(v.co[k] for v in o.data.vertices) for k in range(3))],materials=[m.name for m in o.data.materials],groups=[v.name for v in o.vertex_groups]))
  elif o.type=='ARMATURE':out.append(dict(name=o.name,bones=[dict(name=b.name,head=list(b.head_local),tail=list(b.tail_local),parent=b.parent.name if b.parent else '') for b in o.data.bones]))
 results[path]=out
(S/'inspection.json').write_text(json.dumps(results,indent=2))
print('INSPECTED')
