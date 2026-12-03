from pathlib import Path
import ast
script=Path('office_props_20261203/export_clean_v7.py').read_text()
segment=script[script.index('old='):script.index('def clean_coincident_mesh')]
ns={'source_code':Path('office_props_20261203/to_glb_runtime.py').read_text().split('def to_glb(',1)[1]}
ns['source_code']='def to_glb('+ns['source_code']
exec(segment,ns);ast.parse(ns['source_code'])
Path('office_props_20261203/to_glb_v7_patched.py').write_text(ns['source_code'])
assert ns['source_code'].count('clean_coincident_mesh(mesh)')==2
assert 'resolution = min(512, grid_size.max().item())' in ns['source_code']
print('PATCH_SYNTAX_AND_BRANCH_GUARDS_PASS')
