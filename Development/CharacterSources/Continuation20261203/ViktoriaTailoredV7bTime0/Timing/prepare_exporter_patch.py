from pathlib import Path
import difflib,json,hashlib
s=Path(__file__).parent;owner=s.parent;patch=[];rows=[]
for name in ['build_viktoria_idle49.py','repair_viktoria_collar_v6.py','refine_viktoria_collar_v7b_lod1.py']:
    p=owner/name;before=p.read_text(encoding='utf-8-sig');needle='export_force_sampling=True,export_frame_range=True,export_frame_step=1)';assert before.count(needle)==1
    after=before.replace(needle,'export_force_sampling=True,export_frame_range=True,export_frame_step=1,export_anim_slide_to_zero=True)')
    patch.extend(difflib.unified_diff(before.splitlines(True),after.splitlines(True),fromfile='a/hero_modular/'+name,tofile='b/hero_modular/'+name))
    rows.append({'source':str(p),'sha256':hashlib.sha256(p.read_bytes()).hexdigest(),'applied':False})
(s/'future_exporter_time0.patch').write_text(''.join(patch),encoding='utf-8');(s/'exporter_patch_sources.json').write_text(json.dumps(rows,indent=2));print('Prepared sourcepatch for three owning export steps; none applied.')
