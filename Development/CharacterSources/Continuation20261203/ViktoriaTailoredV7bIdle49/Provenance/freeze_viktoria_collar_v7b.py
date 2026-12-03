from pathlib import Path
import json,shutil,hashlib,ast,runpy
S=Path(__file__).parent;BASE=S.parent/'models/candidates';O=BASE/'viktoria_collar_v7b_20261203';OLD=BASE/'viktoria_collar_v6_20261203'
sha=lambda p:hashlib.sha256(p.read_bytes()).hexdigest()
a=(S/'root_viktoria_idle49_review.py').read_text().replace('viktoria_idle49_v1_20261203','viktoria_collar_v7b_20261203').replace('vibecoder-viktoria-idle49-lod','vibecoder-viktoria-collar-v7b-lod').replace("['modular_front','modular_profile','modular_full']","['modular_front','modular_profile','modular_full','modular_deform']")
(S/'root_viktoria_collar_v7b_review.py').write_text(a)
b=(S/'run_root_viktoria_idle49_review.py').read_text().replace('root_viktoria_idle49_review.py','root_viktoria_collar_v7b_review.py').replace("['modular_front','modular_profile','modular_full']","['modular_front','modular_profile','modular_full','modular_deform']")
(S/'run_root_viktoria_collar_v7b_review.py').write_text(b)
(S/'check_viktoria_collar_v7b_binary.py').write_text((S/'check_viktoria_idle49_binary.py').read_text().replace('viktoria_idle49_v1_20261203','viktoria_collar_v7b_20261203'))
runpy.run_path(str(S/'check_viktoria_collar_v7b_binary.py'),run_name='__main__')
for i in [0,2]:
 assert all(sha(OLD/f'Viktoria_LOD{i}_Idle.{e}')==sha(O/f'Viktoria_LOD{i}_Idle.{e}') for e in ['blend','glb'])
 shutil.copy2(OLD/f'idle_lod{i}_diagnostics.json',O/f'idle_lod{i}_diagnostics.json')
sources=O/'sources';sources.mkdir(exist_ok=True)
for name in ['diagnose_viktoria_collar_v6.py','diagnose_viktoria_collar_v6_after.py','repair_viktoria_collar_v6.py','refine_viktoria_collar_v7_lod1.py','refine_viktoria_collar_v7b_lod1.py','check_viktoria_collar_v7b.py','check_viktoria_collar_v7b_deform.py','check_viktoria_collar_v7b_binary.py','package_viktoria_collar_v7b_neutral.py','root_viktoria_collar_v7b_review.py','run_root_viktoria_collar_v7b_review.py','root_viktoria_v5b_lod0_review.py','run_geometry.py']:
 ast.parse((S/name).read_text());shutil.copy2(S/name,sources/name)
for name in ['construction_diagnosis.json','construction_diagnosis_v6.json','repair_manifest.json']:shutil.copy2(OLD/name,O/name)
view=Path('C:/Users/se-20/AppData/Local/Temp/teamon-codex-artifacts/vibecoder-viktoria-collar-v6-lod0-frame19-20261203/modular_front.png')
receipt={'status':'FROZEN_V7B_CPU_PASS_LOD0_FRONT_PARTIAL_PROFILE_DEFORM_UNITY_PENDING','rootObservation':'V6 LOD0 frame19 front: horizontal light plates removed; collar reads more coherent. Partial front pass only. Right light inner edge requires profile review.',
 'reviewedView':{'path':view.as_posix(),'sha256':sha(view),'imageArchived':False},'lod0ByteIdenticalToReviewedV6':True,'lod2ByteIdenticalToV6':True,
 'lod1Fix':'184 neckline vertices: recomputed original anatomical arm gate at tucked coordinates; removed excess shoulder contribution folded into Chest. Geometry unchanged.',
 'idleChecks':[json.loads((O/f'idle_lod{i}_diagnostics.json').read_text())['pass'] for i in [0,1,2]],'idleCheckProvenance':'LOD1 rerun after final weight correction; LOD0/2 inherited only after exact blend/GLB byte equality to v6.',
 'stressPoseChecks':json.loads((O/'root_deform_cpu_check.json').read_text()),'immutablePolicy':'Frozen candidate: all further model changes require a new directory. No Assets/archive writes.',
 'pending':['Root profile and stress-deform pixels','Far LOD visual acceptance','Unity and exact standalone acceptance']}
assert all(receipt['idleChecks']) and all(r['pass'] for r in receipt['stressPoseChecks'])
(O/'FROZEN_MANIFEST.json').write_text(json.dumps(receipt,indent=2))
(O/'HANDOFF.md').write_text('''# Viktoria collar v7b — frozen candidate

Current acceptance: CPU pass and inherited LOD0 front partial pass only. Root profile, stress deformation pixels, far LOD visuals and Unity remain pending. See FROZEN_MANIFEST.json for exact viewed-image hash and acceptance wording. Do not overwrite any model here; use a new candidate directory for later changes.

The visible light plates came from an exposed horizontal undercollar allowance, not a lighting-only problem. It was already present in full v5 source. V6 reconstructs the allowance below the folded collar and tucks the local Jacket_Body neckline underneath. Only those two meshes changed. Face/hair and all other geometry hashes were preserved; untouched jacket/sleeve seam normals were retained. Root saw the plates removed in V6 front, but the right inner light edge remains a profile-review item.

V6 LOD1 then showed one tiny neckline triangle inversion during the existing stress pose. Copying neighboring LOD0 weights (failed v7, preserved separately) did not fix the causal spacing error: the tucked neckline still held shoulder influence from its previous wider coordinates. V7b re-evaluates the source cloth arm gate smooth(.055,.105,abs(x)) at the new positions, affecting 184 LOD1 neckline vertices and folding released arm weight into Chest. No rest geometry, neck weights or animation changed in this repair. LOD0 and LOD2 blend/GLB bytes are exactly V6.

All three LODs pass Head35/LeftUpperArm-45/LeftLowerArm-30/RightUpperArm-20 with zero inverted body/collar/sleeve/head triangles. Nine Idle phases pass weights, seams, loop and export correspondence; LOD1 was rerun after the fix, while identical LOD0/2 retain their V6 receipts. Neutral and animated pairs are preserved separately and have identical mesh attributes/indices/materials. Original Idle is three seconds, 49-bone rig, 29 independent meshes.

Root-only single-view CPU review (two threads, eight samples, hard 90 seconds):

`python hero_modular/run_root_viktoria_collar_v7b_review.py 0 19 modular_profile`

`python hero_modular/run_root_viktoria_collar_v7b_review.py 0 1 modular_deform`

Also accepts LOD1/2 and modular_front/modular_full. Worker has not rendered or run Unity. Source snapshots retain original staging dependencies. Screenshots remain TEMP-only. V5b repository archive and runtime Assets were not changed.
''')
h={p.relative_to(O).as_posix():sha(p) for p in sorted(O.rglob('*')) if p.is_file() and p.name!='package_hashes.json'}
(O/'package_hashes.json').write_text(json.dumps(h,indent=2));assert all(sha(O/n)==v for n,v in h.items());print('FROZEN',len(h),'files verified',receipt['status'])
