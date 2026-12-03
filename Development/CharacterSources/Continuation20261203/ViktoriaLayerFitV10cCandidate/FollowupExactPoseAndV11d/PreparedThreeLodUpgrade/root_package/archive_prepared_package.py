from pathlib import Path
import json,hashlib,shutil
s=Path(__file__).parent;src=s.parent/'viktoria_hem_collar_review';base=s.parents[1]/'models/candidates';repo=Path('C:/Users/se-20/.gemini/antigravity/scratch/HowToVibeCoder_Unity');archive=repo/'Development/CharacterSources/Continuation20261203/ViktoriaLayerFitV10cCandidate/FollowupExactPoseAndV11d/PreparedThreeLodUpgrade';archive.mkdir(exist_ok=False);sha=lambda p:hashlib.sha256(p.read_bytes()).hexdigest()
def copy(source,target):target.parent.mkdir(parents=True,exist_ok=True);shutil.copy2(source,target);assert sha(source)==sha(target)
for p in (base/'viktoria_inner_shirt_fit_v11d_lods_20261203').iterdir():
 if p.is_file() and p.suffix in ['.blend','.glb','.json']:copy(p,archive/'candidate'/p.name)
for p in s.iterdir():
 if p.is_file() and p.suffix in ['.py','.cs','.json','.md'] and not p.name.startswith('preflight_'):copy(p,archive/'root_package'/p.name)
for p in src.iterdir():
 if p.is_file() and p.suffix in ['.py','.cs','.json'] and ('v11d_far' in p.name or 'v11d_lod' in p.name):copy(p,archive/'checks_and_preview'/p.name)
receipt={'status':'THREE_LOD_UPGRADE_PREPARED_FAR_LIVE_REVIEW_AND_STRICT_PREFLIGHT_PENDING','installed':False,'rootOwnsUnityAndInstallation':True,'skinChanged':False,'twoPreexistingFarSleeveExtremeInversionsRemainOpen':True,'imagesNotArchived':True};(archive/'STATUS.json').write_text(json.dumps(receipt,indent=2));files={p.relative_to(archive).as_posix():sha(p) for p in archive.rglob('*') if p.is_file()};(archive/'HASHES.json').write_text(json.dumps(files,indent=2));assert all(sha(archive/p)==h for p,h in files.items());print(json.dumps({'files':len(files),'bytes':sum((archive/p).stat().st_size for p in files),'archive':archive.as_posix()}))
