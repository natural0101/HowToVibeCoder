from pathlib import Path
import sys,os,json,subprocess,hashlib,time
sys.path.insert(0,str(Path(__file__).resolve().parents[2]))
from smoke_standalone import registry_snapshot,restore_registry,encode_registry
setup=Path(r'D:/Codex/2026-12-03/how-to-vibe-coder-continuation/outputs/HowToVibeCoder_Development_Setup.exe')
source=Path(r'C:/Users/se-20/.gemini/antigravity/scratch/HowToVibeCoder_Unity/Builds/Win64')
out=Path(os.environ['TEMP'])/'teamon-codex-artifacts'/('vibecoder-install-'+time.strftime('%Y%m%d_%H%M%S'));out.mkdir(parents=True)
target=out/'InstalledGame'
keys=[r'Software\Microsoft\Windows\CurrentVersion\Uninstall\{7B4E2D91-98C4-4F19-A6E2-1998C0DE0001}_is1',r'Software\WOW6432Node\Microsoft\Windows\CurrentVersion\Uninstall\{7B4E2D91-98C4-4F19-A6E2-1998C0DE0001}_is1']
states={k:registry_snapshot(k) for k in keys}
(out/'registry-before.json').write_text(json.dumps({k:encode_registry(v) for k,v in states.items()}))
report={'installer_sha256':hashlib.sha256(setup.read_bytes()).hexdigest(),'installed_path':str(target),'status':'FAIL'}
try:
 result=subprocess.run([str(setup),'/VERYSILENT','/SUPPRESSMSGBOXES','/NORESTART','/SP-','/NOICONS','/TASKS=', '/CURRENTUSER','/DIR='+str(target),'/LOG='+str(out/'install.log')],timeout=180)
 assert result.returncode==0,result.returncode
 mismatches=[];checked=0
 for src in source.rglob('*'):
  if not src.is_file() or src.suffix=='.pdb' or any('BurstDebugInformation_DoNotShip' in s or 'BackUpThisFolder_ButDontShipItWithYourGame' in s for s in src.parts):continue
  dst=target/src.relative_to(source);checked+=1
  if not dst.is_file() or hashlib.sha256(src.read_bytes()).digest()!=hashlib.sha256(dst.read_bytes()).digest():mismatches.append(str(src.relative_to(source)))
 report.update(checked_files=checked,mismatches=mismatches)
 assert not mismatches,mismatches
 report['status']='INSTALL_PAYLOAD_PASS'
finally:
 for k,v in states.items():restore_registry(v,k)
 report['uninstall_registry_restored']=all(registry_snapshot(k)==v for k,v in states.items())
 (out/'receipt.json').write_text(json.dumps(report,indent=2));Path('work/review_repair/menu_unification/installer_receipt.json').write_text(json.dumps(report,indent=2));print(json.dumps(report))
