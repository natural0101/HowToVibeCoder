"""CPU manifest provenance tests; never installs or copies saved-game bytes."""
from pathlib import Path
import json,datetime,hashlib
import run_campaign_phase as phase

BASE=Path(__file__).parent;OUT=BASE/'checks'/('parent_'+datetime.datetime.now().strftime('%Y%m%d_%H%M%S_%f'));OUT.mkdir(parents=True,exist_ok=False)
PROOF=Path('C:/Users/se-20/AppData/Local/Temp/teamon-codex-artifacts/vibecoder-continuation-campaign')
old=json.loads((PROOF/'20261203_102734/manifest.json').read_text(encoding='utf-8-sig'))
parent_path=PROOF/'20261203_102734/campaign-input-report.json';parent=json.loads(parent_path.read_text(encoding='utf-8-sig'))
assert parent['checkpointSha256']=='647eec8615f251a851be4361f9da2318d90b60a11ca63b42ff1a603c850db57b'
source=(phase.STAGING/'continuation_campaign/grounded_navigation/BoundedCampaignInputDriver.cs').read_text(encoding='utf-8-sig')
manifest={**old,'output':str(OUT),'launch':str(OUT/'launch.cs'),'parent_report':str(parent_path),'parent_checkpoint_sha256':parent['checkpointSha256'],'checkpoint_installed':False}
launch=source+'\nreturn FullCampaignInputDriver.LaunchBounded('+json.dumps(OUT.as_posix())+','+str(float(manifest['segment_seconds']))+'f,'+json.dumps(parent['checkpointSha256'])+');\n'
(OUT/'launch.cs').write_text(launch,encoding='utf-8')
manifest_path=OUT/'manifest.json'
def write(m):manifest_path.write_text(json.dumps(m),encoding='utf-8')
def rejected(m):
    write(m)
    try:phase.validate_prepared_manifest(manifest_path)
    except RuntimeError:return True
    raise AssertionError('Invalid manifest accepted')
write(manifest);m,verification=phase.validate_prepared_manifest(manifest_path);assert verification['parent_verified']
checks=['genuine102734 parent accepted','existing100620 parent accepted']
phase.validate_prepared_manifest(PROOF/'20261203_102734/manifest.json')
assert rejected({**manifest,'parent_checkpoint_sha256':'0'*64});checks.append('mismatched parent hash refused')
failed=OUT/'failed-parent.json';failed.write_text(json.dumps({**parent,'status':'FAIL'}),encoding='utf-8')
assert rejected({**manifest,'parent_report':str(failed)});checks.append('failed parent report refused')
assert rejected({**manifest,'mutation_audit':'FAIL'});checks.append('failed mutation audit refused')
assert rejected({**manifest,'hard_driver_deadline_seconds':999});checks.append('changed driver deadline refused')
write(manifest);(OUT/'launch.cs').write_text(launch+'return false;\n',encoding='utf-8')
try:phase.validate_prepared_manifest(manifest_path);raise AssertionError('Modified launch accepted')
except RuntimeError:checks.append('modified launch tail refused')
(OUT/'launch.cs').write_text(launch,encoding='utf-8');write(manifest)
receipt={'status':'PASS_CPU_ONLY','checks':checks,'parent_checkpoint_sha256':parent['checkpointSha256'],'helper_sha256':hashlib.sha256((BASE/'run_campaign_phase.py').read_bytes()).hexdigest(),'live_generic_parent_acceptance':False,'save_bytes_installed_or_copied':False,'Unity_launched':False,'prepared_test_manifest':str(manifest_path)}
(BASE/'campaign_parent_checks_receipt.json').write_text(json.dumps(receipt,indent=2),encoding='utf-8');print(json.dumps(receipt,indent=2))
