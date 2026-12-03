from pathlib import Path
import ast
S=Path(__file__).parent
ORIGINAL=Path(r'C:\Users\se-20\.gemini\antigravity\scratch\HowToVibeCoder\scratch\build_unity_hero_mpfb.py')
text=ORIGINAL.read_text(encoding='utf-8-sig')
text=text.replace(r'C:\Users\se-20\.gemini\antigravity\scratch\HowToVibeCoder_Unity_Staging\Models\Hero',str(S/'source_export'))
# Neutral standing forearms; original baked 32 degree bend looked braced even at rest.
text=text.replace('(1, 0, 0), +32.0)', '(1, 0, 0), +9.0)')
text=text.replace('(0, 1, 0), +24.0)', '(0, 1, 0), +16.0)').replace('(0, 1, 0), -24.0)', '(0, 1, 0), -16.0)')
text=text.replace('neck_rx = max(0.054, max(abs(p.x) for p in mid_neck_v))','neck_rx = 0.052')
text=text.replace('neck_ry = max(0.056, (ny_back - ny_front) * 0.5)','neck_ry = 0.047')
# Original helper incorrectly clamped the denominator for descending smoothstep edges.
text=text.replace('/ max(1e-5, edge1 - edge0)', '/ (edge1 - edge0 if abs(edge1 - edge0) > 1e-5 else 1e-5)')
tree=ast.parse(text)
tree.body=[node for node in tree.body if not (isinstance(node,ast.FunctionDef) and node.name=='main') and not (isinstance(node,ast.If) and '__name__' in ast.unparse(node.test))]
exec(compile(tree,str(ORIGINAL),'exec'),globals())
