"""Prepare root-only bounded input run. Installs exact prior authored bytes only on explicit flag."""
from pathlib import Path
import argparse,datetime,hashlib,json,os,re
p=argparse.ArgumentParser();p.add_argument('--out',type=Path);p.add_argument('--previous-report',type=Path,required=True);p.add_argument('--seconds',type=float,default=70);p.add_argument('--install-checkpoint',action='store_true');a=p.parse_args()
from parent_guard import validate_f2_parent
root=Path("C:/Users/se-20/.gemini/antigravity/scratch/HowToVibeCoder_Unity")
guards=json.loads((Path(__file__).parent/"source_guards.json").read_text(encoding="utf-8"))
for relative,digest in guards["source_sha256"].items():
 if hashlib.sha256((root/relative).read_bytes()).hexdigest()!=digest:raise ValueError("Frozen lift/capture source changed: "+relative)
validated_parent=validate_f2_parent(a.previous_report)
base=Path(__file__).parent
stamp=datetime.datetime.now().strftime('%Y%m%d_%H%M%S')
out=(a.out or Path(os.environ['TEMP'])/'teamon-codex-artifacts/vibecoder-continuation-campaign'/stamp).resolve()
out.mkdir(parents=True,exist_ok=False)
source=(base/'BoundedCampaignInputDriver.cs').read_text(encoding='utf-8-sig')
code=re.sub(r'//[^\n]*|/\*.*?\*/','',source,flags=re.S)
forbidden={
 'direct damage':r'\.(?:ApplyDamage|DamageMonitor|DamageDrone|DamageCore|ReceiveDamage|TakeDamage)\s*\(',
 'direct movement':r'\.(?:Move|SimpleMove|SetPositionAndRotation|Translate|Rotate|LookAt|Teleport\w*|RestoreSavedPose)\s*\(',
 'transform assignment':r'\.(?:position|localPosition|rotation|localRotation)\s*=',
 'scene bypass':r'SceneManager\.(?:LoadScene|LoadSceneAsync)\s*\(',
 'progress bypass':r'\.(?:AddCash|TrySpendCash|TryBuyWeapon|TryBuyUpgrade|SetScreen|RestoreState|RestoreProgressJson|BeginEncounter|StartNewShift|ApplyBossVerdict|ChooseVerdict|CompleteFloor|TryBegin|SubmitFrogs|ConfirmMarketFeed|BeginBoss|Interact|Equip|ApplyCounter|TriggerBossSequenceAfterSoldering|SaveNow|LoadNow)\s*\(',
 'gameplay field write':r'\b(?:G|P|W|D2|D3|D4)\.[\w.]+\s*(?:=(?!=)|\+=|-=|\|=|\+\+|--)',
 'time override':r'Time\.(?:timeScale|captureDeltaTime|fixedDeltaTime)\s*=',
 'RNG fixture':r'Random\.InitState\s*\(',
 'collision or AI disabling':r'\.(?:SetActive)\s*\(|\.enabled\s*=',
 'reflection write':r'\.(?:SetValue|SetValueDirect|InvokeMember)\s*\(',
}
violations=[name for name,pattern in forbidden.items() if re.search(pattern,code)]
if violations: raise SystemExit('Forbidden gameplay mutations: '+', '.join(violations))
if len(re.findall(r'button\.onClick\.Invoke\(\)',code))!=1: raise SystemExit('Unexpected callback count')
parent='';installed=False
if a.previous_report:
    report=json.loads(a.previous_report.read_text(encoding='utf-8-sig'))
    if report['status']!='CHECKPOINT_SAVED':raise SystemExit('Only a successful bounded checkpoint may resume')
    checkpoint=Path(report['checkpointPath']);data=checkpoint.read_bytes();parent=hashlib.sha256(data).hexdigest()
    if parent!=report['checkpointSha256']:raise SystemExit('Parent checkpoint checksum mismatch')
    if a.install_checkpoint:
        # Root must snapshot owner state first; launcher restores that snapshot after exit.
        snapshot=base.parents[2]/'qa-session-state.pickle'
        if not snapshot.exists():raise SystemExit('qa-session-state.pickle missing; snapshot owner state before installing checkpoint')
        target=Path(os.environ['USERPROFILE'])/'AppData/LocalLow/EntropicStudio/How to Vibe Coder/htvc_floor1_save.json'
        target.parent.mkdir(parents=True,exist_ok=True);target.write_bytes(data);installed=True
elif a.install_checkpoint:raise SystemExit('--install-checkpoint requires --previous-report')
seconds=max(25,min(100,a.seconds))
launch=out/'launch.cs';launch.write_text(source+'\nreturn FullCampaignInputDriver.LaunchBounded('+json.dumps(out.as_posix())+','+str(seconds)+'f,'+json.dumps(parent)+');\n',encoding='utf-8')
manifest={'status':'PREPARED_NOT_RUN','created_utc':datetime.datetime.now(datetime.timezone.utc).isoformat(),'output':str(out),'launch':str(launch),'source_sha256':hashlib.sha256(source.encode()).hexdigest(),'parent_report':str(a.previous_report.resolve()) if a.previous_report else None,'parent_checkpoint_sha256':parent,'checkpoint_installed':installed,'segment_seconds':seconds,'hard_driver_deadline_seconds':seconds+18,'mutation_audit':'PASS','exception':'Single guarded initial Btn_Play callback only; Continue, Pause and Save use InputSystem mouse/keyboard events','editor_launcher':'live_editor.py only,180s unchanged'}
(out/'manifest.json').write_text(json.dumps(manifest,ensure_ascii=False,indent=2),encoding='utf-8')
print(json.dumps(manifest,ensure_ascii=False,indent=2))
