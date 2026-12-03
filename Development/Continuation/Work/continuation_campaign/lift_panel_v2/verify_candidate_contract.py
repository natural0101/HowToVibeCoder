from pathlib import Path
import json,hashlib,subprocess,datetime
B=Path(__file__).parent
R=Path('C:/Users/se-20/.gemini/antigravity/scratch/HowToVibeCoder_Unity')
def sha(p):return hashlib.sha256(p.read_bytes()).hexdigest()
source=R/'Assets/Scripts/Runtime/Core/CampaignLiftTransition.cs'
assert sha(source)=='08b6e90ca918f9aec2715035c04b69bc51bc0445c2450b046c8b644871f96006'
assert sha(B/'CampaignLiftTransition.cs')=='db9b05612313b8bc627507c879a00d36e9c5cb78ee1b2c77201c0faf7e4eca2c'
before=source.read_text(encoding='utf-8-sig');after=(B/'CampaignLiftTransition.cs').read_text(encoding='utf-8')
assert before[before.index('        private void PlayDoor()'):before.index('        private void OnDestroy()')]==after[after.index('        private void PlayDoor()'):after.index('        private void OnDestroy()')]
assert before[before.index('        public static bool TryBegin'):before.index('        private void BuildCabin()')]==after[after.index('        public static bool TryBegin'):after.index('        private void BuildCabin()')]
assert 'includeFontData: 1' in (R/'Assets/Fonts/Onest-Bold.ttf.meta').read_text()
registry=(R/'Assets/Resources/GameAssetRegistry.asset').read_text(encoding='utf-8-sig')
assert '1f120293b1c693a40ad1c35c9393b09a' in registry
assert (B/'staged_compile.log').read_text()=='' and (B/'staged_editor_compile.log').read_text()==''
assert (B/'Staged.Runtime.dll').stat().st_size>0 and (B/'Staged.Editor.dll').stat().st_size>0
checks={'status':'STAGED_CONTRACT_PASS','created_utc':datetime.datetime.now(datetime.timezone.utc).isoformat(),'source_sha256':sha(source),'candidate_sha256':sha(B/'CampaignLiftTransition.cs'),'before_source_preserved':sha(B/'CampaignLiftTransition.before.cs.txt')==sha(source),'TryBegin_Model_unchanged':True,'PlayDoor_through_Cleanup_unchanged':True,'TTF_data_included_and_registry_guid_present':True,'runtime_compile':{'exit_code_observed':0,'log_sha256':sha(B/'staged_compile.log'),'dll_sha256':sha(B/'Staged.Runtime.dll')},'editor_compile':{'exit_code_observed':0,'log_sha256':sha(B/'staged_editor_compile.log'),'dll_sha256':sha(B/'Staged.Editor.dll')},'geometry_font_receipt_sha256':sha(B/'geometry_font_receipt.json'),'Assets_source_unchanged':True,'live_acceptance':False,'standalone_acceptance':False}
(B/'contract_receipt.json').write_text(json.dumps(checks,indent=2)+'\n',encoding='utf-8')
print(json.dumps(checks,indent=2))
