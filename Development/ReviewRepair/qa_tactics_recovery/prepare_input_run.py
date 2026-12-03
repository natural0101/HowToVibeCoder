"""Prepare external Pipeline scripts. Does not launch Unity or a Player."""
from pathlib import Path
import argparse
import datetime
import hashlib
import json
import re

base = Path(__file__).resolve().parent
parser = argparse.ArgumentParser()
parser.add_argument('--output', type=Path)
parser.add_argument('--legacy-flow', action='store_true')
args = parser.parse_args()
out = (args.output or base / ('run_' + datetime.datetime.now().strftime('%Y%m%d_%H%M%S'))).resolve()
out.mkdir(parents=True, exist_ok=True)
source = (base / 'FullCampaignInputDriver.cs').read_text(encoding='utf-8-sig')
code = re.sub(r'//[^\n]*|/\*.*?\*/', '', source, flags=re.S)
forbidden = {
    'direct damage': r'\.(?:ApplyDamage|DamageMonitor|DamageDrone|DamageCore|ReceiveDamage|TakeDamage)\s*\(',
    'direct movement': r'\.(?:Move|SimpleMove|SetPositionAndRotation|Translate|Rotate|LookAt|Teleport\w*|RestoreSavedPose)\s*\(',
    'transform assignment': r'\.(?:position|localPosition|rotation|localRotation)\s*=',
    'scene bypass': r'SceneManager\.(?:LoadScene|LoadSceneAsync)\s*\(',
    'progress bypass': r'\.(?:AddCash|TrySpendCash|TryBuyWeapon|TryBuyUpgrade|SetScreen|RestoreState|RestoreProgressJson|BeginEncounter|StartNewShift|ApplyBossVerdict|ChooseVerdict|CompleteFloor|TryBegin|SubmitFrogs|ConfirmMarketFeed|BeginBoss|Interact|Equip|ApplyCounter|TriggerBossSequenceAfterSoldering)\s*\(',
    'gameplay field write': r'\b(?:G|P|W|D2|D3|D4)\.[\w.]+\s*(?:=(?!=)|\+=|-=|\|=|\+\+|--)',
    'time override': r'Time\.(?:timeScale|captureDeltaTime|fixedDeltaTime)\s*=',
    'RNG fixture': r'Random\.InitState\s*\(',
    'collision or AI disabling': r'\.(?:SetActive)\s*\(|\.enabled\s*=',
    'reflection write': r'\.(?:SetValue|SetValueDirect|InvokeMember)\s*\(',
}
violations = [name for name, pattern in forbidden.items() if re.search(pattern, code)]
if violations:
    raise SystemExit('Forbidden gameplay mutations: ' + ', '.join(violations))
if len(re.findall(r'button\.onClick\.Invoke\(\)', code)) != 1:
    raise SystemExit('Expected exactly one guarded initial Btn_Play callback exception')
launch = source + '\nreturn FullCampaignInputDriver.Launch(' + json.dumps(out.as_posix()) + ', ' + ('false' if args.legacy_flow else 'true') + ');\n'
(base / 'launch-full-run.cs').write_text(launch, encoding='utf-8')
(base / 'status.cs').write_text('''var go = UnityEngine.GameObject.Find("FullCampaignInputQA");
if (!go) return "No input driver";
var component = go.GetComponent("FullCampaignInputDriver");
return UnityEngine.JsonUtility.ToJson(component.GetType().GetField("report").GetValue(component), true);
''', encoding='utf-8')
(base / 'stop.cs').write_text('''var go = UnityEngine.GameObject.Find("FullCampaignInputQA");
if (go) go.SendMessage("StopRun", UnityEngine.SendMessageOptions.RequireReceiver);
return "Stop requested; inspect the report for the final status.";
''', encoding='utf-8')
manifest = {
    'prepared_utc': datetime.datetime.now(datetime.timezone.utc).isoformat(),
    'source_sha256': hashlib.sha256(source.encode()).hexdigest(),
    'source': str(base / 'FullCampaignInputDriver.cs'), 'output': str(out),
    'depth_flow': not args.legacy_flow, 'static_mutation_audit': 'PASS',
    'launch_script': str(base / 'launch-full-run.cs'),
    'status_script': str(base / 'status.cs'), 'stop_script': str(base / 'stop.cs'),
    'gameplay_callback_exception': 'Only initial Btn_Play.onClick.Invoke; all subsequent UI clicks use MouseState.',
    'runtime_execution': 'NOT_RUN',
}
(out / 'driver-manifest.json').write_text(json.dumps(manifest, indent=2), encoding='utf-8')
print(json.dumps(manifest, indent=2))
