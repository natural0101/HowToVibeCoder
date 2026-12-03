from pathlib import Path
import bpy,json
S=Path(__file__).parent
bpy.ops.wm.open_mainfile(filepath=str(S.parent/'hero_rebuild/anatomy.blend'))
body=bpy.data.objects['HeroBodyFull']
print('BODY',len(body.data.vertices),len(body.data.polygons),'groups',[(g.index,g.name) for g in body.vertex_groups])
print('BONES',[(b.name,list(b.head_local),list(b.tail_local)) for b in bpy.data.objects['Armature'].data.bones])
print('MODS',[(m.name,m.type) for m in body.modifiers])
print('BODY BOUNDS',[[min(v.co[k] for v in body.data.vertices),max(v.co[k] for v in body.data.vertices)] for k in range(3)])
