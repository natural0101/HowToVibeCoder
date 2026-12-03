"""Append-only requested production archive. No Assets/index/PNG/private QA snapshot writes."""
from pathlib import Path
import hashlib,json,shutil,datetime
H=Path(__file__).parent
R=H.parent
P=Path('C:/Users/se-20/.gemini/antigravity/scratch/HowToVibeCoder_Unity')
OLD=P/'Development/CharacterSources/Continuation20261203/ViktoriaLayerFitV10cCandidate/FollowupExactPoseAndV11d'
OUT=OLD/'V11deInstalledAndGuardDiagnosis'
sha=lambda p:hashlib.sha256(p.read_bytes()).hexdigest()
assert not OUT.exists(),'Append-only archive already exists'
prior={p.relative_to(OLD).as_posix():sha(p) for p in OLD.rglob('*') if p.is_file()}
v3=H/'viktoria_v11de_upgrade_v3'
m=json.loads((v3/'manifest.json').read_text());installed=dict(m['guards']);installed.update({x['target']:x['sha256'] for x in m['models']})
assert all(sha(P/rel)==h for rel,h in installed.items()),'Actual installed source drift'
phase=json.loads((v3/'runs/v11de-atomic-v3-install01/phase.json').read_text());assert phase['status']=='V11DE_THREE_GLB_IN_PLACE_UPGRADE_VERIFIED_VISUAL_PENDING'
backup=Path(phase['atomicResult']['backup']);post=json.loads((backup/'root-wrapper-result.json').read_text());assert post['status']=='POST_EXIT_INSTALL_FILES_VERIFIED_VISUAL_PENDING' and post['checked']==12
plan=[]
def add(src,dest):
 src=Path(src);assert src.is_file(),src
 assert src.suffix.lower() not in ['.png','.jpg','.jpeg','.pickle','.dll','.pdb','.pyc','.rsp'],src
 plan.append((src,Path(dest)))
def folder(src,dest,skip_parts=()):
 for p in Path(src).rglob('*'):
  if not p.is_file():continue
  rel=p.relative_to(src)
  if any(part in set(skip_parts)|{'__pycache__','policy_test_runtime','differential_test_runtime','dirty_diagnostic_compile','post_exit_preserved','preparing_backup'} for part in rel.parts):continue
  if 'transaction_backup' in rel.parts and 'Assets' in rel.parts:continue
  if rel.parts[:2]==('installed_review','runs'):continue
  if p.suffix.lower() not in {'.cs','.py','.json','.md','.log','.diff'}:continue
  add(p,Path(dest)/rel)
for name in ['viktoria_v11de_upgrade','viktoria_v11de_upgrade_v2','viktoria_v11de_upgrade_v3']:
 folder(H/name,Path('GuardedPackages')/name)
folder(H/'viktoria_v11e_combined_probe','TransientV11eCombinedEvidence')
candidates=R/'models/candidates'
for lod,name,selected in [
 (0,'viktoria_inner_shirt_fit_v11d_20261203',None),
 (1,'viktoria_inner_shirt_fit_v11d_lods_20261203',lambda p:'lod1' in p.name.lower() or p.name=='far_payload_receipt.json'),
 (2,'viktoria_lod2_cap_adjacency_v11e_20261203',None)]:
 for p in (candidates/name).iterdir():
  if p.is_file() and p.suffix.lower() in ['.blend','.glb','.json'] and (selected is None or selected(p)):
   add(p,Path('EditableAndPayload')/f'LOD{lod}'/p.name)
source=H/'viktoria_hem_collar_review'
for p in source.iterdir():
 if p.is_file() and p.suffix.lower() in ['.py','.cs','.json'] and ('v11d' in p.name.lower() or 'v11e' in p.name.lower() or 'lod2_body' in p.name.lower()):
  # Old V1 far preview remains archived as historical diagnostic only, never the active route.
  add(p,Path('GenerationAndReviewSources')/p.name)
for name in ['prepare_v11de_upgrade.py','run_geometry.py','archive_v11de_installed.py']:add(H/name,Path('GenerationAndReviewSources')/name)
# Exact cause probe, as distinct from the original mesh serializer installation code.
for name in ['DirtyReadProbe.cs','dirty_read_probe.cs','dirty_read_probe_20261203_121541_066.json','dirty_weight_correlation.json','dirty_weight_correlation.py','preflight_20261203_114647_563.json','dirty51_analysis.json','analyze_dirty_receipt.py']:
 add(H/'viktoria_v11d_upgrade'/name,Path('OriginalDirtyCauseEvidence')/name)
assert len({r.as_posix() for _,r in plan})==len(plan)
OUT.mkdir();rows=[]
for src,rel in plan:
 target=OUT/rel;target.parent.mkdir(parents=True,exist_ok=True);shutil.copy2(src,target);digest=sha(src);assert sha(target)==digest
 rows.append({'source':str(src),'archived':rel.as_posix(),'sha256':digest,'bytes':target.stat().st_size})
(OUT/'COPY_MANIFEST.json').write_text(json.dumps(rows,indent=2))
status={'status':'INSTALLED_IN_PROJECT_VISUAL_ACCEPTANCE_PENDING','utc':datetime.datetime.now(datetime.timezone.utc).isoformat(),'payload':'V11d LOD0 Time0 + V11d LOD1 Neutral + V11e LOD2 cap-adjacency Neutral','installedFiles':installed,'rootObserved':'Root reported nativeExit0 and exact preferences/saves restore for install session. Wrapper receipt independently verifies12 installed source/meta/scene/animation files. No private QA state is included.','postExitReceipt':str(backup/'root-wrapper-result.json'),'rootInstalledVisualReview':'In progress outside this frozen archive; no installed visual PASS asserted','transientAcceptance':'Root scoped collar/hem/idle PASS only; full character remains unaccepted','open':['Dark/mottled skin is separate and unaccepted','Two baseline far sleeve extreme pose inversions','Natural LOD transitions','Standalone and owner acceptance'],'counterEvidence':'V3 actual four-import install now proves23 recorded runtimeFontTexture updateCount deltas+4, with source hashes/fullmaterialdigests/contenthashes/metadata unchanged','privateSnapshotsRollbackBytesOrImagesIncluded':False,'priorArchiveFilesVerifiedUnchanged':len(prior),'gitIndexTouched':False}
(OUT/'STATUS.json').write_text(json.dumps(status,indent=2))
(OUT/'README.md').write_text('''# V11de installed source and guarded-update archive

Status: installed in the Unity project; installed visual review is pending. This archive does not claim whole-character, natural LOD-switch, standalone or owner acceptance.

`EditableAndPayload` holds the editable Blender sources and exact production GLBs/patches for V11d LOD0/1 and V11e LOD2. LOD1/2 Idle exports are review sources; the installed far GLBs are Neutral. All three share the original rig, textures and material contracts.

`GuardedPackages` preserves V1/V2/V3 scripts, tests and actual receipts. V1 stopped before imports because a global dirty test included engine resources. V2 proved all15 full material clean predictions and strict owning reads, but rejected23 runtime font upload counters. V3 permits only the evidenced counter field on the exact23 identities, bounded by its import-call count; every other field and source hash remains strict. The installed run passed and post-exit wrapper verified all12 owning files. V3 observed delta4 after four imports, while V2 observed delta1 after one import. Native callback attribution remains unproven.

The earlier dirty-mesh cause is separately proven: EditorJsonUtility.ToJson(mesh) introduced42 dirty meshes; bindpose reads introduced0. Active checks now use read-only native buffers and variable skin weights, with no legacy boneWeights or mesh serialization.

`OriginalDirtyCauseEvidence` and `TransientV11eCombinedEvidence` preserve diagnostic and scoped transient receipts. `GenerationAndReviewSources` includes historical failed preview helpers for provenance; never use old V1 far-renderer replacement scripts. Active installed capture helpers are under the V1 package installed_review folder and require exact installed source hashes. Root owns all Unity launches and acceptance.

No screenshots, user preference/save snapshots, rollback asset bytes, native DLLs or cache directories are archived. JSON image paths/hashes are references only. Existing parent archives remain frozen. Script absolute paths identify the original external staging environment; this archive is evidence and editable source, not a new automatically executed installer.

Open: dark/mottled skin, two prior far sleeve extreme-pose inversions, natural LOD switching, standalone and owner acceptance. Current root is separately reviewing installed cloth views. Add later results in a new append-only sibling; do not rewrite this status.
''',encoding='utf-8')
assert all(sha(OLD/rel)==digest for rel,digest in prior.items()),'Prior archive mutated'
hashes={p.relative_to(OUT).as_posix():sha(p) for p in OUT.rglob('*') if p.is_file()}
(OUT/'HASHES.json').write_text(json.dumps(hashes,indent=2));assert all(sha(OUT/rel)==digest for rel,digest in hashes.items())
assert not any(p.suffix.lower() in ['.png','.jpg','.jpeg','.pickle','.dll','.pdb','.pyc'] for p in OUT.rglob('*') if p.is_file())
report={'status':'APPEND_ONLY_INSTALLED_V11DE_ARCHIVE_VERIFIED','archive':str(OUT),'hashCoveredFiles':len(hashes),'bytes':sum(p.stat().st_size for p in OUT.rglob('*') if p.is_file()),'priorFilesUnchanged':len(prior),'installed12Exact':all(sha(P/rel)==h for rel,h in installed.items()),'installedVisualPending':True,'gitIndexTouched':False}
(H/'archive_v11de_installed_receipt.json').write_text(json.dumps(report,indent=2));print(json.dumps(report))
