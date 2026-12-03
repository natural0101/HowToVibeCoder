"""Build clean female MPFB anatomy; no render/bake/export-to-Unity."""
from pathlib import Path
import bpy,bmesh,ast,json,math
O=Path(__file__).parent
source=Path('C:/Users/se-20/.gemini/antigravity/scratch/HowToVibeCoder/scratch/build_unity_hero_mpfb.py')
text=source.read_text(encoding='utf-8-sig').replace(r'C:\Users\se-20\.gemini\antigravity\scratch\HowToVibeCoder_Unity_Staging\Models\Hero',str(O/'sources'))
text=text.replace('"gender": 1.0','"gender": 0.0').replace('"muscle": 0.68','"muscle": 0.42').replace('"weight": 0.48','"weight": 0.46').replace('"proportions": 0.58','"proportions": 0.52')
a=text.index('    targets = [',text.index('def build_mpfb_hero'))
b=text.index('    for rel, val in targets:',a);text=text[:a]+'    targets = []\n'+text[b:]
text=text.replace('(1, 0, 0), +32.0)', '(1, 0, 0), +8.0)').replace('(0, 1, 0), +24.0)', '(0, 1, 0), +16.0)').replace('(0, 1, 0), -24.0)', '(0, 1, 0), -16.0)')
text=text.replace('scale_f = 1.676 / raw_h','scale_f = 1.742 / raw_h').replace('head_boost = 1.065','head_boost = 1.0')
text=text.replace('    bpy.context.scene.collection.objects.link(body_obj)','    bpy.context.scene.collection.objects.link(body_obj)\n    for group in human.vertex_groups:body_obj.vertex_groups.new(name=group.name)')
text=text.replace('    for jn in joint_names:','    for jn in [b.name for b in rig.pose.bones]:')
text=text.replace('/ max(1e-5, edge1 - edge0)', '/ (edge1 - edge0 if abs(edge1 - edge0) > 1e-5 else 1e-5)')
tree=ast.parse(text);tree.body=[n for n in tree.body if not (isinstance(n,ast.FunctionDef) and n.name=='main') and not (isinstance(n,ast.If) and '__name__' in ast.unparse(n.test))]
scope={'__file__':str(source),'__name__':'anatomy_library'};exec(compile(tree,str(source),'exec'),scope)
body,joints=scope['build_mpfb_hero']();body.name='ANATOMY_FemaleSource'
# Skin source is anatomical quad mesh, with raw deform weights retained for controlled mapping.
bpy.ops.wm.save_as_mainfile(filepath=str(O/'anatomy.blend'))
d={'joints':{n:[list(h),list(t),[list(r) for r in rot]] for n,(h,t,rot) in joints.items()},'body':body.name,'vertices':len(body.data.vertices),'groups':[g.name for g in body.vertex_groups],'source':'MPFB female macro; no generated body geometry','renders':0}
(O/'anatomy.json').write_text(json.dumps(d,indent=2));print('FEMALE_ANATOMY',d['vertices'],len(joints),{n:[list(joints[n][0]),list(joints[n][1])] for n in ['root','spine01','spine02','spine03','spine04','spine05','neck01','neck02','head','upperarm01.L','wrist.L']})
