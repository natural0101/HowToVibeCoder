"""Owner-authorized Development archive only. No Assets, PNG, preferences or saves."""
from pathlib import Path
import json,shutil,hashlib,datetime
s=Path(__file__).parent;base=s.parents[1]/'models/candidates';repo=Path('C:/Users/se-20/.gemini/antigravity/scratch/HowToVibeCoder_Unity');dev=repo/'Development/CharacterSources/Continuation20261203';sha=lambda p:hashlib.sha256(p.read_bytes()).hexdigest()
installed=json.loads((s/'installed_wip_audit.json').read_text());guard={row['path']:sha(repo/row['path']) for row in installed['installedFiles']};assert all(guard[r['path']]==r['actual'] for r in installed['installedFiles'])
auditout=dev/'ViktoriaInstalledV7bWipAudit';out=dev/'ViktoriaLayerFitV10cCandidate';assert not auditout.exists() and not out.exists()
auditout.mkdir();out.mkdir();manifests={auditout:[],out:[]}
def copy(src,root,relative):
 assert src.is_file() and src.suffix.lower() in {'.py','.cs','.json','.md','.blend','.glb','.bin','.npz'}
 target=root/relative;target.parent.mkdir(parents=True,exist_ok=True);shutil.copy2(src,target);assert sha(src)==sha(target);manifests[root].append({'path':str(relative).replace('\\','/'),'source':src.as_posix(),'sha256':sha(target),'bytes':target.stat().st_size})
for n in ['installed_wip_audit.json','audit_installed_wip.py']:copy(s/n,auditout,Path(n))
install=s.parent/'viktoria_v7b_install_v4';backup=install/'atomic_20261203_081124_865_install/transaction_backup'
for n in ['install-receipt.json','root-wrapper-result.json','installed-files.json','anchor-identity.json']:copy(backup/n,auditout,Path('HistoricalInstallationProof')/n)
for n in ['scene_cleanup_proposal.json','scene_object_diff.json']:copy(install/n,auditout,Path('HistoricalSceneAudit')/n)
(auditout/'README.md').write_text('''# Installed Viktoria V7b/Time0 WIP audit

Status: installed structural evidence verified read-only; whole-model and standalone acceptance remain open. `installed_wip_audit.json` is the latest owning evidence in this archive. All 12 installed files match the successful transaction, substituting only the approved exact scene-light-cleanup SHA. Historical records retain their original bytes and statuses.

The large scene diff contains 371 added YAML documents within the canonical Viktoria subtree: 141 GameObjects, 141 Transforms, 87 SkinnedMeshRenderers, one Animator and one LODGroup. The old prefab instance and stripped transform were removed. The sole changed pre-existing object document replaces its child-anchor reference in Floor4_Props. All 196 embedded material documents have unchanged content; document order accounts for apparent material movement. The 32 accidental URP light-data additions were removed by the exact scoped cleanup. Current installed visual is V7b/Time0, not V10c.

This archive contains hashes, audit code and transaction evidence only. No Assets, scene, PNG, saves or preferences were copied or changed.
''',encoding='utf-8')
for folder,label in [('viktoria_layer_fit_v10c_20261203','CandidateLOD0'),('viktoria_layer_fit_v10c_lods_20261203','CandidateFarLODs')]:
 for p in sorted((base/folder).iterdir()):
  if p.is_file() and p.suffix.lower() in {'.blend','.glb','.json'}:copy(p,out,Path(label)/p.name)
sources=['build_scoped_v8.py','build_scoped_v9.py','build_scoped_v10b.py','build_scoped_v10c.py','build_v10c_far_lod.py','build_v10c_lod1.py','build_v10c_lod2.py','check_v10c_collar_pose.py','check_v10c_cuff_pose.py','check_v10c_shells.py','check_v10c_far_poses.py','verify_scoped_v8.py','verify_scoped_v10c.py','verify_v10c_far_exports.py','build_v10c_patch.py','prepare_v10c_preview.py','prepare_v10c_extended.py','CandidateCaptureV10c.cs','ScopedV10cPreview.cs','CandidateCaptureV10cExtended.cs','ScopedV10cExtended.cs','run_v10c_preview_phase.py','run_v10c_extended_phase.py','compile_v10c_preview.py','compile_v10c_extended.py','analyze_actual_pose.py','predict_v10c_pose.py','project_v10c_predicted_geometry.py','analyze_v10c_predicted_pose.py','archive_v10c_and_installed_audit.py']
for n in sources:copy(s/n,out,Path('Sources')/n)
copy(s.parent/'run_geometry.py',out,Path('Sources/run_geometry.py'))
for p in sorted(s.glob('preview_v10c*.cs')):copy(p,out,Path('RootOnlyPreview')/p.name)
evidence=['v9_actual_pose.bin','v9_actual_pose.preview.json','v9_actual_pose_phase_receipt.json','v9_actual_intersections.json','visible_intersection_source_coordinates.json','v10c_measured_skin_prediction.json','v10c_predicted_intersections.json','v10c_predicted_visible_intersections.json','v10c_preview_phase_receipt.json','v10c_extended_phase_receipt.json','v10c_compile_receipt.json','v10c_extended_compile_receipt.json','v10c_extended_cases.json','v10c_lod_source_inventory.json','live_surface_attribution.json']
for n in evidence:copy(s/n,out,Path('Evidence')/n)
temp=Path('C:/Users/se-20/AppData/Local/Temp/teamon-codex-artifacts/vibecoder-review-characters/viktoria-v7b-installed');views=[]
reviewed=['v10c_cuff_threequarter','v10c_collar_threequarter','v10c_full_threequarter_left','v10c_ext_left_cuff','v10c_ext_left_collar','v10c_ext_profile','v10c_ext_cuff_flex','v10c_ext_cuff_extend','v10c_ext_cuff_twist']
for n in reviewed:
 p=temp/(n+'.png');assert p.is_file();views.append({'path':p.as_posix(),'sha256':sha(p),'imageArchived':False})
 for suffix in ['.json','.preview.json']:copy(temp/(n+suffix),out,Path('Evidence/CapturedViews')/(n+suffix))
status={'status':'V10C_CANDIDATE_SCOPED_LOD0_IMPROVEMENT_FAR_LODS_CPU_PASS_FULL_REVIEW_PENDING','createdUtc':datetime.datetime.now(datetime.timezone.utc).isoformat(),'installed':False,'installedVisual':'V7b/Time0','rootObserved':['Right and left cuff stripes removed in fresh transient views; skin continuation remains continuous.','Collar sawtooth seam replaced by a smoother continuous contact curve; tiny pale slits/flecks remain on its lower rim.','Whole side silhouette coherent in reviewed profile.','Synthetic wrist flex/extend/twist views show no zebra stripes or broad anatomical hole. Small dark triangular recess at upper-right inner cuff in flex remains a review item; thickness is retained.'],'openIssues':['Dark angular hem patches below pocket/hand remain visible and unresolved. Do not equate central/right hem-normal improvement with complete hem repair.','Tiny pale collar slits/flecks remain.','Small cuff interior recess in flex needs proportionate visual review.'],'verification':['LOD0 collar five Idle phases plus extreme; cuffs flex/extend30 and twist25; shell manifold and skin weights pass.','LOD1/2 108 changed-module pose checks pass with zero inverted triangles/invalid skin weights; six cloth shells closed manifold.','Each far LOD preserves 23 unrelated modules byte-for-byte, canonical body positions/weights, materials, 49-joint skin/binds and animation outputs; time exported0..3.'],'pending':['Remaining root collar-extreme and Idle-mid visual review','Fresh candidate LOD1/2 visual review and transitions','Final hem/collar assessment','Root-only installation and installed-state visual/interactions review','Exact standalone and installer acceptance'],'reviewedViews':views,'sourcePolicy':'Editable blends are self-contained geometry handoff. Scripts are provenance snapshots referencing the original staging layout and retained V7b sources. Historical statuses remain unchanged; this receipt describes current scope.','cpuPredictionPolicy':'Measured-pose prediction and mesh-ID diagrams diagnose geometry only. Near-visible segment counts use a conservative1.5mm tolerance, not exact visibility proof.'}
(out/'STATUS.json').write_text(json.dumps(status,indent=2),encoding='utf-8')
(out/'README.md').write_text('''# Viktoria V10c candidate and equivalent far LODs

Candidate only, not installed or whole-model accepted. The installed character remains V7b/Time0. See STATUS.json for exact partial visual scope, open defects and hashes of reviewed images kept exclusively in TEMP.

The source correction restores missing anatomical forearm inside cuffs, fits upper cuff overlap under the sleeve without altering the lower20mm opening, seats the collar against the actual shoulder and joins its lower facing to the hidden seam while retaining a closed thickness shell. Hem normals separate vertical cloth from the bottom cap. The V9 upper-neckline-normal experiment is reverted. All materials and shadows are unchanged.

CandidateLOD0 contains the exact transient-reviewed V10c editable source and GLB. CandidateFarLODs contains equivalent corrections applied to each original V7b LOD1/2 source, preserving their canonical geometry/weights outside the six scoped modules. These far LODs passed CPU checks but have not yet been visually reviewed. No source was installed into Assets.

OPEN: dark angular hem patches below the pocket/hand, tiny pale collar slits/flecks, and a small dark inner-cuff recess during synthetic flex. Cleaner seams do not close these findings. Whole-model, native LOD-transition, standalone and installer acceptance remain open.

Sources and RootOnlyPreview preserve guarded preparation and CPU diagnosis. Root alone owns Unity and installation. The existing extended preview intentionally labels installed V7b LOD1/2 comparators as NOT V10c; it does not preview the new far candidates. All screenshots remain TEMP-only. No preferences, saves, credentials or runtime build are archived.
''',encoding='utf-8')
for root,records in manifests.items():
 (root/'.gitattributes').write_text('* -text\n**/* -text\n')
 (root/'COPY_MANIFEST.json').write_text(json.dumps({'files':records},indent=2))
 hashes={p.relative_to(root).as_posix():sha(p) for p in sorted(root.rglob('*')) if p.is_file() and p.name!='ARCHIVE_HASHES.json'}
 (root/'ARCHIVE_HASHES.json').write_text(json.dumps(hashes,indent=2))
 assert all(sha(root/n)==h for n,h in hashes.items())
 assert not any(p.suffix.lower() in {'.png','.jpg','.pyc','.blend1','.dll'} for p in root.rglob('*') if p.is_file())
 print(json.dumps({'archive':root.as_posix(),'verifiedFiles':len(hashes),'bytes':sum((root/n).stat().st_size for n in hashes),'status':status['status'] if root==out else installed['status']}))
assert guard=={path:sha(repo/path) for path in guard},'Installed files changed while archiving'
