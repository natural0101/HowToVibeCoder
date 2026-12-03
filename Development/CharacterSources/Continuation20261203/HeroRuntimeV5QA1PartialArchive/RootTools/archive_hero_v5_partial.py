"""Append-only preservation, no Unity, no Assets/checkpoint edits, no screenshots/saves."""
from pathlib import Path
import json,hashlib,shutil,re,datetime
s=Path(__file__).parent;stage=s.parent;repo=Path('C:/Users/se-20/.gemini/antigravity/scratch/HowToVibeCoder_Unity');out=repo/'Development/CharacterSources/Continuation20261203/HeroRuntimeV5QA1PartialArchive';assert not out.exists(),'Append-only archive already exists';out.mkdir()
sha=lambda p:hashlib.sha256(p.read_bytes()).hexdigest()
allowed={'.blend','.glb','.json','.cs','.py','.txt','.md','.meta','.asset','.log'}
mapping=[];excluded=[]
def copy(p,rel):
 target=(out/rel).resolve();assert target.is_relative_to(out.resolve());assert not target.exists();target.parent.mkdir(parents=True,exist_ok=True);before=sha(p);shutil.copy2(p,target);assert sha(target)==before==sha(p);mapping.append({'source':p.as_posix(),'path':target.relative_to(out).as_posix(),'sha256':before,'bytes':p.stat().st_size})
frozen=s/'hero_runtime_v5/PACKAGE_SHA256.json';frozen_entries=json.loads(frozen.read_text());frozen_rows=[]
for path,expected in frozen_entries.items():
 p=frozen.parent/path;actual=sha(p);assert actual==expected,('Frozen V5 changed',path);frozen_rows.append({'path':path,'sha256':actual})
for folder,label in [(s/'hero_runtime_v5','HeroV5'),(s/'hero_runtime_v5_qa1','QA1'),(s/'hero_v5_neck_diagnosis','NeckDiagnosis')]:
 for p in sorted(folder.rglob('*')):
  if not p.is_file():continue
  if '__pycache__' in p.parts or p.suffix.lower() not in allowed:excluded.append({'source':p.as_posix(),'reason':'Compiled library/cache/intermediate excluded; sources and receipts retained'});continue
  if p.suffix.lower()=='.log' and p.name!='compile.log':excluded.append({'source':p.as_posix(),'reason':'Unscoped log excluded'});continue
  copy(p,Path(label)/p.relative_to(folder))
copy(s/'hero_v5_wardrobe_dump_root.py',Path('RootTools/hero_v5_wardrobe_dump_root.py'))
copy(Path(__file__),Path('RootTools/archive_hero_v5_partial.py'))
temp=Path('C:/Users/se-20/AppData/Local/Temp/teamon-codex-artifacts/hero-runtime-v1');runs=['hero-v5-hardware-live01','hero-v5-hardware-live01-registry','hero-v5-neck-live01','hero-v5-wardrobe-live01','hero-v5-runtime-live01','hero-v5-wardrobe-live02','hero-v5-headmesh-live01'];statuses=[];images=[]
for name in runs:
 folder=temp/name;assert folder.is_dir(),name
 for p in sorted(folder.iterdir()):
  if not p.is_file():continue
  if p.suffix.lower()=='.json':
   copy(p,Path('ActualEditorEvidence')/name/p.name)
   if not p.stem.endswith(('-cli','-start','-before')):
    value=json.loads(p.read_text(encoding='utf-8-sig'));statuses.append({'run':name,'file':p.name,'status':value.get('status'),'modelSha':value.get('modelSha',value.get('sourceModelSha')),'realFrameAdvance':value.get('realFrameAdvance'),'completedExitStates':value.get('completedExitStates')})
  elif p.suffix.lower()=='.png':images.append({'source':p.as_posix(),'sha256':sha(p),'bytes':p.stat().st_size,'archived':False,'visualAcceptanceNotInferred':True})
wrappers=[]
rootreceipts=stage/'continuation_campaign/root_qa_helpers/acceptance_receipts'
for stdout in sorted(rootreceipts.glob('*/phase.stdout.log')):
 content=stdout.read_text(encoding='utf-8-sig',errors='replace')
 if not any(run in content for run in runs):continue
 folder=stdout.parent;receipt=folder/'receipt.json';value=json.loads(receipt.read_text());wrappers.append({'runFolder':folder.name,'phaseExitCode':value.get('phase_exit_code'),'editorExited':value.get('graceful_exit',{}).get('editor_exited'),'nativeExitAndOwnerRestore':'Not asserted by wrapper; requires separate launcher/root confirmation'})
 for name in ['receipt.json','phase.stdout.log','phase.stderr.log']:
  p=folder/name
  if p.is_file():copy(p,Path('RootWrappers')/folder.name/name)
m=json.loads((s/'hero_runtime_v5/candidate_manifest.json').read_text());installed=[]
for entry in m['payload']:
 p=repo/entry['target'];actual=sha(p);installed.append({'path':entry['target'],'expectedV5Sha256':entry['sha256'],'actualSha256':actual,'matchesV5':actual==entry['sha256']})
assert all(r['matchesV5'] for r in installed),'Current installed Hero differs; revise partial status before accepting archive'
dump=json.loads((temp/'hero-v5-headmesh-live01/headmesh.json').read_text());assert dump['status']=='READ_ONLY_IMPORTED_MESH_DUMP' and dump['vertexCount']==12015
status={'status':'HERO_V5_INSTALLED_EDITOR_MACHINE_CHECKS_PARTIAL_VISUAL_AND_STANDALONE_OPEN','preservedUtc':datetime.datetime.now(datetime.timezone.utc).isoformat(),'archiveOnly':True,'assetsOrCheckpointWritten':False,'unityLaunched':False,'installedPayloadObserved':installed,'frozenV5ManifestVerifiedFiles':len(frozen_rows),'receipts':statuses,'wrappers':wrappers,'actualDump':{'source':dump['source'],'modelSha':dump['modelSha'],'vertices':dump['vertexCount'],'archivePath':'ActualEditorEvidence/hero-v5-headmesh-live01/headmesh.json'},'acceptedScope':['Source26b scoped neck review is root-reported in the original receipt, not whole Unity acceptance','Hardware engine-bind/rigid lifecycle machine PASS','QA1 wardrobe-live02 machine PASS after probe-only deferred-destroy reference fix','Runtime-live01 machine PASS,12exit/reset states,504advancing frames','Actual sharedMesh versus GLB audit passes positions/normals/UVs/indices; no production zero normals'],'open':['Residual narrow source neck shading strips remain; production normals were not changed by diagnosis','Original geometric-normal A/B is invalid because Vector3.normalized zeroed small valid area vectors; its black slit is diagnostic failure, not proof of a production geometry hole','Original wardrobe-live01 FAIL preserved; QA1 live02 supersedes machine probe only','Breast-pocket visual finding unchanged/open','Full character and palette/runtime pixel acceptance is not established by machine receipts','Exact Windows standalone, installer and full campaign remain separate root gates'],'notIncluded':['PNG images and masks: hashes/paths only','User saves, preference snapshots, credentials','Managed Unity DLLs, compiled libraries/PDBs and Python caches','QA2 staging sibling is outside this requested V5/QA1 archive; no QA2 live acceptance is claimed']}
(out/'STATUS.json').write_text(json.dumps(status,indent=2));(out/'IMAGE_REFERENCES.json').write_text(json.dumps(images,indent=2));(out/'FROZEN_V5_VERIFICATION.json').write_text(json.dumps({'manifestSource':frozen.as_posix(),'manifestSha256':sha(frozen),'allListedFilesUnchanged':True,'files':frozen_rows},indent=2));(out/'EXCLUDED.json').write_text(json.dumps(excluded,indent=2));(out/'COPY_MANIFEST.json').write_text(json.dumps(mapping,indent=2))
(out/'README.md').write_text('''# Hero V5 / QA1 preservation — partial acceptance

This append-only archive preserves frozen HeroV5 source26b and neutral payload, the original guarded installer/rollback, QA1 source and generated probes, actual imported mesh dump, seven Editor run folders, five root wrapper sessions and read-only neck diagnosis. No Assets or continuation checkpoint was edited by this archival task.

Current installed Hero bytes match V5. Hardware, runtime and repaired QA1 wardrobe machine checks pass. Runtime records 12 exit/reset states and 504 advancing frames. The original wardrobe failure remains preserved. Full visual/standalone acceptance is **not** claimed.

The actual 12015-vertex imported head mesh matches GLB positions, normals, UVs and index handedness; production has no zero normals. Narrow neck shading strips are traced to the source normal field. A separate transient geometric-normal diagnostic incorrectly used Unity Vector3.normalized on tiny valid area sums and produced zero normals; its black slit does not demonstrate a production hole. No source shading repair is introduced by this archive. Breast-pocket finding remains open.

Original statuses and frozen manifests are retained unchanged, including earlier pending labels. STATUS.json provides the latest evidence-qualified interpretation. Root wrapper receipts certify phase exit and Editor closure, not native exit/settings restoration. PNGs stay in TEMP; IMAGE_REFERENCES.json contains hashes and paths, with no inferred visual approval. QA2, saves, preferences and compiled libraries are excluded.

ARCHIVE_SHA256.json covers every archived file except itself. COPY_MANIFEST.json maps copied sources to exact archive hashes. FROZEN_V5_VERIFICATION.json proves the original frozen package remained unchanged.
''')
files={p.relative_to(out).as_posix():sha(p) for p in out.rglob('*') if p.is_file()};(out/'ARCHIVE_SHA256.json').write_text(json.dumps(files,indent=2));assert all(sha(out/p)==h for p,h in files.items());assert not any(p.suffix.lower() in ['.png','.jpg','.pickle','.sav','.dll','.pdb','.pyc'] for p in out.rglob('*') if p.is_file());assert all(sha(frozen.parent/p)==h for p,h in frozen_entries.items());summary={'archive':out.as_posix(),'filesWithSha256':len(files),'copiedFiles':len(mapping),'bytes':sum((out/p).stat().st_size for p in files),'imageReferencesOnly':len(images),'frozenV5VerifiedFiles':len(frozen_rows),'rootWrappers':len(wrappers),'topLevel':sorted(p.name for p in out.iterdir()),'status':status['status'],'assetsCheckpointWrites':False};(s/'hero_v5_archive_receipt.json').write_text(json.dumps(summary,indent=2));print(json.dumps(summary,indent=2))
