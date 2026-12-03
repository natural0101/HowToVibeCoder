"""Append-only, text-only stable delivery acceptance archive; never installs."""
from datetime import datetime, timezone
import hashlib
import json
import os
from pathlib import Path
import subprocess
import winreg
import win32com.client

REPO = Path(r'C:/Users/se-20/.gemini/antigravity/scratch/HowToVibeCoder_Unity')
WORK = Path(r'D:/Codex/2026-11-30/x20/work')
STAGE = Path(__file__).parent
BASE = Path(os.environ['TEMP'])/'teamon-codex-artifacts'
DEST = REPO/'Development/Continuation/Work/continuation_campaign/delivery_145455'
DELIVERY = BASE/'vibecoder-delivery-20261203_145455'
MENU = BASE/'vibecoder-standalone-menu-suite/20261203_145644_44a288fb'
TEMP_INSTALL = BASE/'vibecoder-install-20261203_145231'
HELPER = WORK/'review_repair/menu_unification/verify_installer_v2'
SETUP = Path(r'D:/Codex/2026-12-03/how-to-vibe-coder-continuation/outputs/HowToVibeCoder_Development_Setup.exe')
EXPECTED = 'a761b11f27363f108c047eddebaee68797acaabd014f564b58da0d96b2bfd582'
def sha(path):
    h=hashlib.sha256()
    with path.open('rb') as f:
        for data in iter(lambda:f.read(1024*1024),b''):h.update(data)
    return h.hexdigest()
def read(path):return json.loads(path.read_text(encoding='utf-8-sig'))
delivery=read(DELIVERY/'receipt.json'); temp=read(WORK/'review_repair/menu_unification/installer_receipt.json')
driver=read(MENU/'driver-receipt.json'); menu=read(MENU/'menu-review.json'); helper=read(HELPER/'checks.json')
assert sha(SETUP)==EXPECTED==delivery['installerSha256']==temp['installer_sha256']
assert delivery['status']=='DELIVERY_PAYLOAD_AND_SHORTCUT_PASS_RUNTIME_PENDING' and delivery['checkedFiles']==205 and not delivery['mismatches']
assert temp['status']=='INSTALL_PAYLOAD_PASS' and temp['checked_files']==205 and not temp['mismatches'] and temp['uninstall_registry_restored']
assert driver['status']==menu['status']=='CALLBACK_CAPTURE_PASS_VISUAL_REVIEW_PENDING'
assert driver['nativeExitCode']==0 and len(menu['rows'])==25 and not menu['error']
assert not driver['errors'] and not driver['crashMarkers'] and not driver['exceptionMarkers']
for key in ['payloadUnchanged','ownedProcessExited','prefsRestored','editorPrefsRestored','savesAndCharacterRestored']:assert driver[key] is True
target=Path(delivery['target']);assert Path(driver['exe']).resolve()==(target/'HowToVibeCoder.exe').resolve()
assembly=sha(target/'HowToVibeCoder_Data/Managed/Assembly-CSharp.dll')
assert assembly==delivery['assemblySha256']==driver['payloadBefore']['HowToVibeCoder_Data/Managed/Assembly-CSharp.dll']['sha256']
shell=win32com.client.Dispatch('WScript.Shell')
group=Path(shell.SpecialFolders('Programs'))/'How to Vibe Coder'
shortcuts=[]
for name,binary in [('How to Vibe Coder.lnk','HowToVibeCoder.exe'),('Удалить How to Vibe Coder.lnk','unins000.exe')]:
    path=group/name;assert path.is_file()
    link=shell.CreateShortcut(str(path));expected=target/binary
    assert Path(link.TargetPath).resolve()==expected.resolve()
    assert Path(link.WorkingDirectory).resolve()==target.resolve()
    shortcuts.append({'name':name,'targetMatchesStable':True,'workingDirectoryMatchesStable':True,'targetFileExists':expected.is_file()})
key=r'Software\Microsoft\Windows\CurrentVersion\Uninstall\{7B4E2D91-98C4-4F19-A6E2-1998C0DE0001}_is1'
with winreg.OpenKey(winreg.HKEY_CURRENT_USER,key) as handle:
    location=winreg.QueryValueEx(handle,'InstallLocation')[0]
assert Path(location).resolve()==target.resolve()
assert helper['status']=='OFFLINE_SHORTCUT_RESTORE_CHECKS_PASS' and helper['count']==14
assert helper['helperSha256']==sha(HELPER/'verify_installer_v2.py')
summary={'status':'STABLE_DELIVERY_PAYLOAD_SHORTCUTS_AND_INSTALLED_CALLBACK_PASS',
 'createdUtc':datetime.now(timezone.utc).isoformat(),'installerSha256':EXPECTED,'assemblySha256':assembly,
 'stableTarget':str(target),'shippingFilesMatchedByRoot':205,'sourcePayloadUnchangedInInstalledRun':True,
 'installedRun':MENU.name,'installedRunRows':25,'installedRunNativeExitCode':0,'ownerStateRestoredExactly':True,
 'shortcutsReadBackNow':shortcuts,'uninstallInstallLocationMatchesStable':True,
 'rootVisualReview':'Root personally viewed fresh installed MainMenu and Pause; prior same-payload1080/720 menu visual acceptance remains separately recorded.',
 'historicalStatusesPreserved':'Raw delivery receipt says runtime pending; raw runtime receipt says visual pending. This separate acceptance combines them without rewriting originals.',
 'deliveryRegression':'Old test installer restored registry but left links to TEMP. Root established permanent development install and new shortcuts; readback now confirms stable game/uninstall targets.',
 'newHelper':{'state':'STAGING_OFFLINE_CHECKED_NOT_LIVE_RUN','offlineChecks':14,'scope':'Exact8game StartMenu/Desktop link paths plus2HKCU uninstall branches. No foreign shortcuts, no recursive deletion.','sha256':helper['helperSha256']},
 'openScope':['Native device input, settings-value mutation and full campaign remain separate.','25-state installed run is1080p;720p accepted against same source player payload before installation.','No broad character/environment/performance or Steam/GitHub release acceptance.'],
 'archiveExclusions':['PNG','shortcut binaries/backups','registry/private recovery snapshots','EXE/DLL/PDB/RSP','offline fixture files'],
 'rootOneOffInstallerHelper':'Included as provenance only. It refuses an existing stable target and is not the test helper to rerun.'}
assert not DEST.exists(),'Append-only archive already exists'
DEST.mkdir(parents=True)
copies=[(Path(__file__),'archive_delivery_145455.py'),(STAGE/'install_verified_development.py','root_install_verified_development.py'),
 (WORK/'review_repair/menu_unification/verify_installer.py','historical_verify_installer_v1.py'),
 (REPO/'BuildTools/HowToVibeCoder_Unity.iss','HowToVibeCoder_Unity.iss'),
 (DELIVERY/'receipt.json','receipts/stable_delivery.json'),(DELIVERY/'install.log','receipts/stable_install.log'),
 (WORK/'review_repair/menu_unification/installer_receipt.json','receipts/temp_install.json'),(TEMP_INSTALL/'install.log','receipts/temp_install.log'),
 (MENU/'driver-receipt.json','receipts/installed_1080_driver.json'),(MENU/'menu-review.json','receipts/installed_1080_menu.json'),(MENU/'Player.log','receipts/installed_Player.log')]
copies.extend((HELPER/name,'verify_installer_v2/'+name) for name in ['verify_installer_v2.py','check_helper.py','checks.json','README.md'])
origins={}
for source,relative in copies:
    path=DEST/relative;path.parent.mkdir(parents=True,exist_ok=True);path.write_bytes(source.read_bytes());origins[path]=str(source)
path=DEST/'ACCEPTANCE.json';path.write_text(json.dumps(summary,ensure_ascii=False,indent=2),encoding='utf-8');origins[path]='Generated from verified receipts/current readbacks and root visual review'
scope='''# Stable development delivery acceptance

Root installed the exact freshly packaged player into LocalAppData/Programs/HowToVibeCoderDevelopment. Both temporary and stable installation checks matched205shipping files. The stable installed EXE then passed25menu callback/render states, native exit0, no errors and exact preferences/saves/character restoration. Root viewed fresh installed MainMenu and Pause.

The worker independently reread the current game and Russian uninstall StartMenu targets and working directories: all point into the stable installation; uninstall InstallLocation also matches. Shortcut bytes and private registry state are deliberately absent from this archive.

The previous temporary-install verifier restored only uninstall registry, leaving broken delivery shortcuts. Its source is historical provenance, not a recommended rerun. The root installer helper is also a one-off provenance script and refuses an existing stable directory. The new verify_installer_v2 source has14offline tests and exact8link/two-registry scope; it has not been run live. Its backup/restore preserves the supplied baseline, so it cannot repair a pre-existing bad baseline automatically.

Raw receipts retain their original intermediate PENDING labels; ACCEPTANCE.json separately combines installed runtime and rootvisual evidence. Native input, campaign completion, characters/environment and performance remain separate gates. No Steam/GitHub release was published.
'''
path=DEST/'KNOWN_SCOPE.md';path.write_text(scope,encoding='utf-8');origins[path]='Generated known scope'
path=DEST/'.gitattributes';path.write_bytes(b'* -text\n**/* -text\n');origins[path]='Generated byte-preservation rules'
files=[]
for path in sorted(DEST.rglob('*')):
    if not path.is_file():continue
    assert path.suffix.lower() not in ['.png','.lnk','.pickle','.exe','.dll','.pdb','.rsp']
    data=path.read_bytes();relative=path.relative_to(REPO).as_posix()
    assert subprocess.check_output(['git','hash-object','--no-filters','--stdin'],input=data,cwd=REPO)==subprocess.check_output(['git','hash-object','--path='+relative,'--stdin'],input=data,cwd=REPO)
    files.append({'path':relative,'sha256':sha(path),'bytes':len(data),'source':origins[path]})
manifest={'status':'COMMIT_READY_NOT_STAGED','files':files,'git_exact_bytes':True,
 'include_manifest_itself':(DEST/'commit_ready_manifest.json').relative_to(REPO).as_posix(),'scope':summary['status'],'privateStateOrMediaArchived':False}
path=DEST/'commit_ready_manifest.json';path.write_text(json.dumps(manifest,indent=2),encoding='utf-8')
data=path.read_bytes();relative=path.relative_to(REPO).as_posix()
assert subprocess.check_output(['git','hash-object','--no-filters','--stdin'],input=data,cwd=REPO)==subprocess.check_output(['git','hash-object','--path='+relative,'--stdin'],input=data,cwd=REPO)
subprocess.run(['git','-c','core.whitespace=cr-at-eol','diff','--check'],cwd=REPO,check=True,timeout=30)
print(json.dumps({'status':summary['status'],'filesPlusManifest':len(files)+1,'manifest':str(path),'shortcutReadback':shortcuts,'helperTests':14}))
