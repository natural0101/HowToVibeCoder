"""Audit source/provenance only; never launches/installs/mutates game or owner state."""
from pathlib import Path
import json,hashlib,datetime
from parent_gates import PURPOSES,validate,P
B=Path(__file__).parent;R=Path('C:/Users/se-20/.gemini/antigravity/scratch/HowToVibeCoder_Unity')
def sha(p):return hashlib.sha256(p.read_bytes()).hexdigest()
parents=[validate(k) for k in PURPOSES]
rejections=[]
for purpose in PURPOSES:
 for other,(stamp,_) in PURPOSES.items():
  if purpose==other:continue
  try:validate(purpose,P/f'20261203_{stamp}/campaign-input-report.json')
  except ValueError:rejections.append({'purpose':purpose,'wrong_parent':stamp})
  else:raise AssertionError('Wrong parent accepted')
paths=['Assets/Scripts/Runtime/Floor2/Floor2InteractableStation.cs','Assets/Scripts/Runtime/Floor3/Floor3Station.cs','Assets/Scripts/Runtime/Floor4/Floor4Station.cs','Assets/Scripts/Runtime/Floor4/Floor4Director.cs','Assets/Scripts/Runtime/Core/GameSaveSystem.cs','Assets/Scripts/Runtime/Narrative/LunEmergencyExitPresentation.cs','Assets/Scripts/Runtime/Narrative/LunNarrative.cs','Assets/Scripts/Runtime/UI/GameUIManager.cs','Assets/Scripts/Runtime/Core/CampaignLiftTransition.cs','Assets/Scripts/Editor/WindowsBuildPipeline.cs','Assets/Scenes/Floor4_Security.unity','ProjectSettings/ProjectSettings.asset','Library/PackageCache/com.unity.pipeline@c0af79690db1/Runtime/Unity.Pipeline.asmdef']
sources={p:sha(R/p) for p in paths}
for p in paths[:3]:
 s=(R/p).read_text(encoding='utf-8-sig');start=s.index('case '+('Floor2StationKind' if 'Floor2' in p else 'Floor3StationKind' if 'Floor3' in p else 'Floor4StationKind')+'.Coffee:');end=s.index('break;',start);assert 'BossActive' in s[start:end]
director=(R/paths[3]).read_text(encoding='utf-8-sig');complete=director[director.index('public void CompleteFloor()'):director.index('public void HandleKnockout()')]
assert complete.index('Finished = true')<complete.index('GameSaveSystem.SaveNow()')<complete.index('g.SetScreen(GameScreen.Victory)')
assert '!Boss.Defeated || Verdict == 0' in complete
save=(R/paths[4]).read_text(encoding='utf-8-sig');assert 'gsm.CurrentFloor == 4 && CampaignProgress.Active?.FloorFinished == true ? GameScreen.Victory' in save
build=(R/paths[9]).read_text(encoding='utf-8-sig');assert 'options = BuildOptions.CleanBuildCache | BuildOptions.DetailedBuildReport' in build
latest=R/'Development/Continuation/Work/menu_unification/latest_build_receipt.json';latest_data=json.loads(latest.read_text(encoding='utf-8-sig'))
managed=R/'Builds/Win64/HowToVibeCoder_Data/Managed';assembly=managed/'Assembly-CSharp.dll'
build_state={'latest_receipt_source_head':latest_data['source_head'],'receipt_assembly_sha256':latest_data['assembly_sha256'],'current_assembly_sha256':sha(assembly) if assembly.exists() else None,'pipeline_runtime_present':(managed/'Unity.Pipeline.dll').exists(),'fresh_source_bound_build_required':True,'latest_receipt_is_not_proof_for_panel_v2_or_current_characters':True}
receipts=['healing_f2_101002','healing_f3_114318','healing_f4_122357','postboss_f4_123955','postboss_f4_124825','final_resume_122102','lift_panel_134233']
evidence=[]
for name in receipts:
 base=R/'Development/Continuation/Work/continuation_campaign/receipts'/name
 p=base/'SCOPED_ACCEPTANCE.json'
 if not p.exists():p=next(base.glob('SCOPED*.json'))
 data=json.loads(p.read_text(encoding='utf-8-sig'));evidence.append({'path':str(p),'sha256':sha(p),'status':data.get('status')})
receipt={'status':'READ_ONLY_GP001_GP003_STANDALONE_ROUTE_AUDIT','created_utc':datetime.datetime.now(datetime.timezone.utc).isoformat(),'source_sha256':sources,'eligible_parents':parents,'wrong_parent_rejections':rejections,'existing_editor_evidence':evidence,'build_state':build_state,'final_finished_checkpoint_available_for_gated_restart':False,'reason_final_parent_rejected':'121658 is already inside opened exit and122102 reaches Victory on resume without a new passage;124825 is the valid pre-verdict/pre-exit parent.','remaining_GP001':['Continuous native verdict/exit/passage through Victory from124825','Final game-authored Finished=true save readback','Native Victory MainMenu then Continue and fresh-process final-save reload','Exact source-bound release EXE and installed payload acceptance'],'remaining_GP003':['Exact source-bound release native E/H/E/E on F2,F3,F4','Noncombat station re-enablement with actually missing HP/charges; F4 Editor evidence exists, F2/F3 postboss unproven','Fresh screenshot and save-readback evidence without gameplay fixtures'],'existing_harness_gaps':['Legacy audit_release_checkpoint.py accepts watcher manifest, not these campaign report parents','Legacy generic W/S/save route does not test healing or final passage/menu loop','Hardcoded old UI coordinates must be revalidated against current fresh pixels','Legacy state backup omits character.json; current qa_session_state includes it','Legacy active-Editor scan excludes newer TEMP continuation reports','Exact release has no Pipeline runtime server; Editor observer cannot be treated as shipped executable verification','Historical foreground failures are not resolved by private-desktop Play callbacks'],'no_Unity_or_player_launched':True,'no_Assets_or_owner_state_written':True,'new_save_created':False,'findings_closed':False}
(B/'AUDIT.json').write_text(json.dumps(receipt,ensure_ascii=True,indent=2)+'\n',encoding='utf-8')
print(json.dumps({'status':receipt['status'],'valid_parents':len(parents),'wrong_parents_rejected':len(rejections),'build_state':build_state,'findings_closed':False},indent=2))
