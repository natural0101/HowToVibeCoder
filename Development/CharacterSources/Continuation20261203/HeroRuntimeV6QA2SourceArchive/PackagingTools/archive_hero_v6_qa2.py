"""Append-only repo archive. No Assets, checkpoint, index, builds or Unity changes."""
from pathlib import Path
import json,hashlib,shutil,datetime,subprocess
O=Path(__file__).parent;R=Path(r'C:/Users/se-20/.gemini/antigravity/scratch/HowToVibeCoder_Unity')
A=R/'Development/CharacterSources/Continuation20261203/HeroRuntimeV6QA2SourceArchive'
assert not A.exists(),'Append-only archive already exists';A.mkdir()
# Establish byte-preserving Git attributes before copying/hash manifests.
(A/'.gitattributes').write_bytes(b'# Preserve exact archive source bytes and receipts.\n* -text\n')
sha=lambda p:hashlib.sha256(p.read_bytes()).hexdigest()
allowed={'.blend','.glb','.json','.cs','.py','.ps1','.txt','.md','.meta','.asset','.rsp'}
mapping=[];excluded=[]
def copy(p,rel):
 q=A/rel;assert q.resolve().is_relative_to(A.resolve()) and not q.exists();q.parent.mkdir(parents=True,exist_ok=True)
 h=sha(p);shutil.copy2(p,q);assert sha(q)==h==sha(p)
 mapping.append({'source':p.as_posix(),'path':q.relative_to(A).as_posix(),'sha256':h,'bytes':p.stat().st_size})
frozen=O/'hero_runtime_v6/PACKAGE_SHA256.json';entries=json.loads(frozen.read_text())
for path,h in entries.items():assert sha(frozen.parent/path)==h,path
for directory,label in [(O/'hero_runtime_v6','HeroV6'),(O/'hero_runtime_v5_qa2','QA2')]:
 for p in sorted(directory.rglob('*')):
  if not p.is_file():continue
  if '__pycache__' in p.parts or 'generated' in p.parts or p.suffix.lower() not in allowed:
   excluded.append({'source':p.as_posix(),'reason':'Compiled library/cache/generated intermediate excluded; source and receipts preserved'});continue
  copy(p,Path(label)/p.relative_to(directory))
for p in sorted((O/'hero_garment_v17').glob('*27*.py')):copy(p,Path('Source27Tools')/p.name)
for name in ['root_neck_review.py','run_root_neck_review.py','verify_roundtrip_r9.py']:
 copy(O/'hero_garment_v17'/name,Path('Source27Tools')/name)
for name in ['prepare_hero_runtime_v6.py','freeze_hero_runtime_v6.py','archive_hero_v6_qa2.py','run_cpu.ps1']:
 copy(O/name,Path('PackagingTools')/name)
review=json.loads((O/'hero_runtime_v6/Source/root_scoped_review.json').read_text())
for view in review['views']:assert sha(Path(view['path']))==view['sha256']
(A/'IMAGE_REFERENCES.json').write_text(json.dumps({'imagesCopied':False,'sourceReview':review},indent=2))
installed=[]
for row in json.loads((O/'hero_runtime_v5/candidate_manifest.json').read_text())['payload']:
 actual=sha(R/row['target']);assert actual==row['sha256'];installed.append({'path':row['target'],'sha256':actual,'matchesV5':True})
status={'status':'V6_FROZEN_STAGING_ONLY_SOURCE_RENDER_SCOPED_PASS_QA2_CPU_PASS','preservedUtc':datetime.datetime.now(datetime.timezone.utc).isoformat(),'archiveOnly':True,'assetsWritten':False,'checkpointWritten':False,'indexWritten':False,'unityLaunched':False,'installedHero':'V5 unchanged','installedPayloadObserved':installed,'sourceViewsRootAccepted':['front','minus45_right'],'sourceModelSHA':review['sourceSHA256'],'frozenPackageVerifiedFiles':len(entries),'QA2CpuProof':{'actualImportedVertices':12015,'oldZeroNormals':1443,'correctedZeroNormals':0,'invalidInputsRejected':4,'allSevenSnippetsCompile':True},'unresolved':['V6 not installed/imported; no Unity or exact standalone acceptance','Pocket and cuff findings unchanged','Full game/campaign acceptance not inferred'],'archiveUse':'Source preservation, not a directly runnable release bundle: original frozen manifest includes excluded compiler ref DLL. See EXCLUDED and FROZEN_V6_VERIFICATION; use original staging package or regenerate compiler dependencies before execution.'}
(A/'STATUS.json').write_text(json.dumps(status,indent=2))
(A/'FROZEN_V6_VERIFICATION.json').write_text(json.dumps({'manifestSource':frozen.as_posix(),'manifestSha256':sha(frozen),'allListedStagingFilesUnchanged':True,'files':entries,'archiveIsSourcePreservationSubset':True},indent=2))
(A/'EXCLUDED.json').write_text(json.dumps(excluded,indent=2));(A/'COPY_MANIFEST.json').write_text(json.dumps(mapping,indent=2))
(A/'README.md').write_text('''# Hero V6 / QA2 source archive

Append-only preservation of the frozen V6 source27 neutral model, profile, guarded installer and exact V5 rollback, numerical continuity/export/roundtrip checks, packaging scripts and QA2 sources/proofs. Existing archives and installed V5 are untouched.

Root viewed fresh CPU front and minus45_right renders: lower-neck longitudinal stripes removed, shape/collar preserved. IMAGE_REFERENCES.json stores original TEMP paths and SHA256; PNGs are not copied. This is scoped source-render acceptance only. V6 remains uninstalled, with Unity/standalone acceptance pending. Pocket/cuff findings remain open.

V6 only changes lower head/neck normals and the profile model hash. Other 32 modules, all 49 bones, grip, weights, UVs, materials, texture bytes and production C# remain exact V5. A hidden planar cap uses its own normal fan; topology remains unchanged.

QA2 repairs diagnostic Vector3.normalized zeroing valid tiny area sums. Exact shipped CoreModule with the actual 12015-vertex imported dump produced 1443 zero normals before, zero after; invalid inputs rejected. All seven snippets CPU compile. No QA2 live visual acceptance is claimed. Original historical status labels are preserved byte-for-byte; STATUS.json gives current scope.

Original staging package is verified against all frozen hashes. This archive excludes managed compiler DLLs, generated intermediates and caches; original PACKAGE_SHA256 remains unchanged and thus lists excluded compiler material. This is source preservation, not a directly executable package. Source tools retain original staging paths and dependencies. Raw source26b/V5 and read-only imported dump are in the prior HeroRuntimeV5QA1PartialArchive. No screenshots, saves, preference/state snapshots, credentials or built game artifacts are included.

.gitattributes was created before SHA/manifests. ARCHIVE_SHA256.json covers all archive files except itself; COPY_MANIFEST maps each copied byte-exact source. Root owns Git staging/commit and all later installation/build work.
''')
files={p.relative_to(A).as_posix():sha(p) for p in A.rglob('*') if p.is_file()}
(A/'ARCHIVE_SHA256.json').write_text(json.dumps(files,indent=2))
assert all(sha(A/p)==h for p,h in files.items())
assert not any(p.suffix.lower() in {'.png','.jpg','.jpeg','.dll','.pdb','.pyc','.sav','.pickle'} for p in A.rglob('*') if p.is_file())
paths=[p.relative_to(R).as_posix() for p in A.rglob('*') if p.is_file()]
attrs=subprocess.run(['git','check-attr','--stdin','text'],input='\n'.join(paths)+'\n',cwd=R,capture_output=True,text=True,check=True)
assert len(attrs.stdout.splitlines())==len(paths) and all(line.endswith(': text: unset') for line in attrs.stdout.splitlines()),attrs.stdout
# Verify clean Git filtering leaves each archived byte stream unchanged.
for p in A.rglob('*'):
 if not p.is_file():continue
 rel=p.relative_to(R).as_posix();raw=subprocess.check_output(['git','hash-object','--no-filters',str(p)],cwd=R,text=True).strip();clean=subprocess.check_output(['git','hash-object','--path='+rel,str(p)],cwd=R,text=True).strip();assert raw==clean,rel
for path,h in entries.items():assert sha(frozen.parent/path)==h,path
receipt={'archive':A.as_posix(),'filesWithSha256':len(files),'copiedFiles':len(mapping),'imageReferences':len(review['views']),'gitTextUnsetFiles':len(paths),'gitFilterPreservesAllBytes':True,'frozenV6VerifiedFiles':len(entries),'assetsOrCheckpointOrIndexWritten':False,'status':status['status']}
(O/'hero_v6_archive_receipt.json').write_text(json.dumps(receipt,indent=2));print(json.dumps(receipt,indent=2))
