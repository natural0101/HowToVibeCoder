import os, json, hashlib, subprocess, time, shutil
from pathlib import Path
import psutil
import win32com.client

setup=Path('D:/Codex/2026-12-03/how-to-vibe-coder-continuation/outputs/HowToVibeCoder_Development_Setup.exe')
source=Path('C:/Users/se-20/.gemini/antigravity/scratch/HowToVibeCoder_Unity/Builds/Win64')
target=Path(os.environ['LOCALAPPDATA'])/'Programs/HowToVibeCoderDevelopment'
out=Path(os.environ['TEMP'])/'teamon-codex-artifacts'/('vibecoder-delivery-'+time.strftime('%Y%m%d_%H%M%S'))
assert not target.exists(), 'Refuse overwriting an existing installation'
assert not any((p.info['name'] or '').lower() in ('unity.exe','howtovibecoder.exe') for p in psutil.process_iter(['name']))
out.mkdir(parents=True)
sha=lambda p: hashlib.sha256(p.read_bytes()).hexdigest()
assert sha(setup)=='a761b11f27363f108c047eddebaee68797acaabd014f564b58da0d96b2bfd582'
shell=win32com.client.Dispatch('WScript.Shell')
group=Path(shell.SpecialFolders('Programs'))/'How to Vibe Coder'
for p in group.glob('*.lnk'):
    shutil.copy2(p,out/p.name)
report={'status':'RUNNING','installerSha256':sha(setup),'target':str(target)}
try:
    result=subprocess.run([str(setup),'/VERYSILENT','/SUPPRESSMSGBOXES','/NORESTART','/SP-','/TASKS=','/CURRENTUSER','/DIR='+str(target),'/LOG='+str(out/'install.log')],timeout=180)
    assert result.returncode==0, result.returncode
    mismatches=[]; count=0
    for p in source.rglob('*'):
        if not p.is_file() or p.suffix=='.pdb' or any('BurstDebugInformation_DoNotShip' in s or 'BackUpThisFolder_ButDontShipItWithYourGame' in s for s in p.parts): continue
        q=target/p.relative_to(source); count+=1
        if not q.is_file() or sha(q)!=sha(p): mismatches.append(str(p.relative_to(source)))
    assert not mismatches, mismatches
    link=group/'How to Vibe Coder.lnk'
    assert link.is_file(), 'Installer did not create launch shortcut'
    actual=Path(shell.CreateShortcut(str(link)).TargetPath)
    assert actual.resolve()==(target/'HowToVibeCoder.exe').resolve(), str(actual)
    report.update(status='DELIVERY_PAYLOAD_AND_SHORTCUT_PASS_RUNTIME_PENDING',checkedFiles=count,mismatches=mismatches,shortcut=str(link),shortcutTarget=str(actual),assemblySha256=sha(target/'HowToVibeCoder_Data/Managed/Assembly-CSharp.dll'))
finally:
    (out/'receipt.json').write_text(json.dumps(report,indent=2),encoding='utf-8')
    print(json.dumps({'receipt':str(out/'receipt.json'),**report}),flush=True)
