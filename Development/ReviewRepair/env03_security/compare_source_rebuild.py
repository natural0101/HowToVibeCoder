"""Compare exported native wall against CPU prototype without rendering."""
from pathlib import Path
import ast,json,struct,itertools
import numpy as np
ROOT=Path(__file__).parent
source=ast.parse((ROOT/'audit_frame_overlap.py').read_text(encoding='utf-8'))
exec(compile(ast.Module(body=[n for n in source.body if isinstance(n,ast.FunctionDef)],type_ignores=[]),'<shared glb audit functions>','exec'))
rel='Assets/Models/Floor4_CAD/f4_wall.glb'
a,aa=glb(ROOT/rel);b,bb=glb(ROOT/'source_rebuild'/rel)
assert a==b,'GLB semantic JSON differs'
uv_count=0;uv_delta=0.0
for pa,pb in zip(a['meshes'][0]['primitives'],b['meshes'][0]['primitives']):
    assert np.array_equal(aa(pa['indices']),bb(pb['indices'])),'Index drift'
    for key in pa['attributes']:
        av=aa(pa['attributes'][key]);bv=bb(pb['attributes'][key])
        if key.startswith('TEXCOORD'):
            delta=float(np.max(np.abs(av-bv)));assert delta<1e-7,(key,delta)
            uv_count+=int(np.count_nonzero(av!=bv));uv_delta=max(uv_delta,delta)
        else:assert np.array_equal(av,bv),key+' drift'
report=dict(status='PASS_NUMERICAL_EQUIVALENCE',jsonSemanticEqual=True,positionNormalIndexBuffersExact=True,
    uvDifferingValues=uv_count,uvMaxDelta=uv_delta,note='Fresh independent native source reproduction. No rendering; byte identity not claimed.')
(ROOT/'source_rebuild_comparison.json').write_text(json.dumps(report,indent=2),encoding='utf-8')
print(json.dumps(report))
