"""Append-only V7 source/diagnosis archive; no rollback/images/caches/state/index."""
from pathlib import Path
import json,hashlib,shutil,datetime,subprocess
O=Path(__file__).parent;R=Path(r'C:/Users/se-20/.gemini/antigravity/scratch/HowToVibeCoder_Unity')
A=R/'Development/CharacterSources/Continuation20261203/HeroRuntimeV7SourceArchive'
assert not A.exists();A.mkdir();(A/'.gitattributes').write_bytes(b'# Preserve exact source/diagnosis/archive receipt bytes.\n* -text\n')
sha=lambda p:hashlib.sha256(p.read_bytes()).hexdigest()
allowed={'.blend','.glb','.json','.cs','.py','.ps1','.txt','.md','.meta','.asset','.rsp'}
mapping=[];excluded=[]
def copy(p,rel):
 q=A/rel;assert q.resolve().is_relative_to(A.resolve()) and not q.exists();q.parent.mkdir(parents=True,exist_ok=True);h=sha(p);shutil.copy2(p,q);assert sha(q)==h==sha(p)
 mapping.append({'source':p.as_posix(),'path':q.relative_to(A).as_posix(),'sha256':h,'bytes':p.stat().st_size})
S=O/'hero_runtime_v7';manifest=S/'PACKAGE_SHA256.json';frozen=json.loads(manifest.read_text())
for path,h in frozen.items():
 p=S/path;assert sha(p)==h,path
 if 'root_rollback' in p.parts or p.suffix.lower() not in allowed:
  excluded.append({'source':p.as_posix(),'reason':'Explicit rollback exclusion or compiled dependency; original staging package retains exact material'});continue
 copy(p,Path('HeroV7')/path)
copy(manifest,Path('HeroV7/PACKAGE_SHA256.json'))
for p in sorted((O/'hero_v6_side_diagnosis').rglob('*')):
 if p.is_file() and p.suffix.lower() in allowed and '__pycache__' not in p.parts:copy(p,Path('ResidualStripeDiagnosis')/p.relative_to(O/'hero_v6_side_diagnosis'))
for name in ['diagnose_v6_side_stripes.py','prepare_hero_runtime_v7.py','freeze_hero_runtime_v7.py','archive_hero_v7_source.py','run_cpu.ps1']:
 copy(O/name,Path('Tools')/name)
for name in ['finish_neck28.py','export_neck28_check.py','compare_export28.py','verify_roundtrip28.py','verify_roundtrip_r9.py','root_neck_review.py','run_root_neck_review.py']:
 copy(O/'hero_garment_v17'/name,Path('Source28Tools')/name)
review=json.loads((S/'Source/root_scoped_review.json').read_text())
for row in review['views']:assert sha(Path(row['path']))==row['sha256']
(A/'IMAGE_REFERENCES.json').write_text(json.dumps({'imagesCopied':False,'rootSourceReview':review},indent=2))
status={'status':'SOURCE28_ROOT_CPU_SCOPED_PASS_V7_FROZEN_UNITY_PENDING','preservedUtc':datetime.datetime.now(datetime.timezone.utc).isoformat(),'sourceAcceptedViews':['front','minus45_right'],'sourceSHA':review['sourceSHA256'],'frozenV7ModelSHA':json.loads((S/'candidate_manifest.json').read_text())['payload'][0]['sha256'],'frozenV7VerifiedFiles':len(frozen),'sourceOnlyArchive':True,'unityAccepted':False,'standaloneAccepted':False,'assetsOrBuildOrCheckpointOrIndexWritten':False,'rollbackExcluded':True,'screenshotsExcluded':True,'stateSnapshotsExcluded':True,'unresolved':['Imported Unity side-neck acceptance pending','Exact standalone acceptance pending','Pocket/cuff findings unchanged'],'scope':'Normal-only source28 broad lateral height taper; targeted original/gray front/posed phase supplied. No seven-phase blanket.'}
(A/'STATUS.json').write_text(json.dumps(status,indent=2))
(A/'FROZEN_V7_VERIFICATION.json').write_text(json.dumps({'originalManifest':manifest.as_posix(),'manifestSHA':sha(manifest),'allListedStagingFilesUnchanged':True,'files':frozen,'archiveIsSubsetRollbackAndCompiledDependenciesExcluded':True},indent=2))
(A/'EXCLUDED.json').write_text(json.dumps(excluded,indent=2));(A/'COPY_MANIFEST.json').write_text(json.dumps(mapping,indent=2))
(A/'README.md').write_text('''# Hero source28 / V7 editable source preservation

Root freshly viewed CPU front and minus45_right source28 images: thin side stripes removed, shape/collar preserved; scoped source PASS. Imported Unity and exact standalone acceptance remain pending at archival time. Read STATUS.json for scope. Historical source labels are preserved byte-for-byte, not rewritten into acceptance claims.

Editable packed source28 blend, neutral V7 GLB/profile, source normal-field proof, export/roundtrip/ROI checks, guarded installer sources, targeted root phase and all residual-stripe diagnostic sources are preserved. Other32modules/49bones/grip/runtime C#/geometry/UV/weights/materials remain exactV6. Source28 changes lateral normals only with broad height/angular taper. PriorV6/source27 archives remain unchanged.

The diagnosis ties fresh actual V6 pixel stripes to nonlinear normal interpolation through irregular lower-head triangles. Pixel correspondence, image hashes, raw numeric correlation, proposed field and actual exported field check are included. Before max interpolation error7.875°, source28 actual exported ROI max0.302°. Root images are references only; no PNG is copied. Numeric evidence does not replace imported visual acceptance.

Original frozen V7 staging package was verified against all45hashes. This source archive explicitly excludes rollback payload, managed compiler DLLs, generated intermediates, caches, user preference/save/state snapshots and screenshots. Original PACKAGE_SHA256 still lists excluded material; this is a preservation subset, not a directly runnable install bundle. Use original staging package for guarded installation/rollback. Source scripts retain original staging dependencies. No Git index, commit, Assets, build or continuation checkpoint was changed by archival work.

The targeted runtime phase refreshes only canonical hero registry entries then captures original/gray front and minus45_right (4color+4actual masks), preserving frame/material/viewport/mask/cleanup guards. Root owns all installation/Unity/build actions. Pocket/cuff findings remain open.

.gitattributes -text was written before hashes/manifests. ARCHIVE_SHA256 covers every archive file except itself. COPY_MANIFEST maps each byte-exact copied source. Root controls Git staging/commit/push.
''')
hashes={p.relative_to(A).as_posix():sha(p) for p in A.rglob('*') if p.is_file()};(A/'ARCHIVE_SHA256.json').write_text(json.dumps(hashes,indent=2))
assert all(sha(A/p)==h for p,h in hashes.items())
files=[p for p in A.rglob('*') if p.is_file()];assert not any('root_rollback' in p.parts or '__pycache__' in p.parts or p.suffix.lower() in {'.png','.jpg','.jpeg','.dll','.pdb','.pyc','.sav','.pickle'} for p in files)
paths=[p.relative_to(R).as_posix() for p in files]
attrs=subprocess.run(['git','check-attr','--stdin','text'],input='\n'.join(paths)+'\n',cwd=R,capture_output=True,text=True,check=True);assert len(attrs.stdout.splitlines())==len(files) and all(line.endswith(': text: unset') for line in attrs.stdout.splitlines())
ignore=subprocess.run(['git','check-ignore','--stdin'],input='\n'.join(paths)+'\n',cwd=R,capture_output=True,text=True);assert ignore.returncode==1 and not ignore.stdout
for p in files:
 rel=p.relative_to(R).as_posix();raw=subprocess.check_output(['git','hash-object','--no-filters',str(p)],cwd=R,text=True).strip();clean=subprocess.check_output(['git','hash-object','--path='+rel,str(p)],cwd=R,text=True).strip();assert raw==clean,rel
for path,h in frozen.items():assert sha(S/path)==h,path
report={'archive':A.as_posix(),'files':len(files),'copyCount':len(mapping),'frozenV7VerifiedFiles':len(frozen),'gitTextUnsetFiles':len(files),'gitFilterPreservesAllBytes':True,'ignoredFiles':0,'rollbackOrPngOrCacheOrStateCopied':False,'indexWritten':False,'sourceScopesAcceptedUnityPending':True}
(O/'hero_v7_archive_receipt.json').write_text(json.dumps(report,indent=2));print(json.dumps(report,indent=2))
