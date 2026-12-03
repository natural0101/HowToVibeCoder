from pathlib import Path
import json,struct,hashlib,ast
ROOT=Path(r'C:\Users\se-20\.gemini\antigravity\scratch\HowToVibeCoder_Unity');BASE=Path(__file__).parent
source=ast.parse((BASE/'prepare_source_patches.py').read_text(encoding='utf-8'))
exec(compile(ast.Module(body=[n for n in source.body if isinstance(n,ast.FunctionDef)],type_ignores=[]),'<shared metrics>','exec'))
patches=[dict(scope='f4',path=str(BASE.parent/'visual_staging/build_cad.py'),
 old="for x in (-1.25,1.25):box('Suite entry upright',(x,0,1.37),(.06,.12,2.74),steel,.008)",
 new="for x in (-1.25,1.25):box('Suite entry upright',(x,0,1.255),(.06,.12,2.51),steel,.008)"),
 dict(scope='f2',path=str(ROOT/'BuildTools/generate_floor2_fitout.py'),
 old="for x in [-1.25,1.25]:box('Door portal jamb',(x,0,1.6),(.07,.17,3.2),black,.007)",
 new="for x in [-1.25,1.25]:box('Door portal jamb',(x,0,1.5825),(.07,.17,3.165),black,.007)"),
 dict(scope='f2',path=str(ROOT/'BuildTools/generate_floor2_fitout.py'),
 old="box('Door transom infill',(0,0,3.8),(2.57,.16,1.2),white,.012)",
 new="box('Door transom infill',(0,0,3.8175),(2.57,.16,1.165),white,.012)")]
for patch in patches:
    text=Path(patch['path']).read_text(encoding='utf-8-sig');assert text.count(patch['old'])==1
    patch['sourceSha256']=hashlib.sha256(Path(patch['path']).read_bytes()).hexdigest()
assets=[]
for scope,rel in [('f4','Assets/Models/Floor4_CAD/f4_room_header.glb'),('f2','Assets/Models/Floor2_CAD/f2_door_portal.glb')]:
    before=metrics(ROOT/rel);after=metrics(BASE/'portal_fix'/rel)
    delta=max(abs(a-b)for k in ['min','max']for a,b in zip(before[k],after[k]));assert delta<1e-6
    assert before['materials']==after['materials'],(rel,'material drift')
    assert before['triangles']==after['triangles'],(rel,'triangle drift')
    assets.append(dict(scope=scope,target=str(ROOT/rel),source=str(BASE/'portal_fix'/rel),before=before,after=after,maxBoundsDelta=delta))
manifest=dict(status='CPU_PROVEN_GEOMETRY_PENDING_LIVE_AB',sourcePatches=patches,assets=assets,
 interpretation='F4 screen triangle is exactly projected onto the overlapping room-header side faces. F2 portal overlap independently proved, but not yet identified as its screenshot defect.')
(BASE/'portal_fix/manifest.json').write_text(json.dumps(manifest,indent=2),encoding='utf-8')
print(json.dumps([dict(scope=a['scope'],boundsDelta=a['maxBoundsDelta'],triangles=a['after']['triangles'],materialsExact=True)for a in assets]))
