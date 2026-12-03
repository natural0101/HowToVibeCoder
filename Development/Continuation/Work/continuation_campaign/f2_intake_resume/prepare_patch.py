from pathlib import Path
import hashlib,json,difflib
BASE=Path(__file__).parent
accepted=BASE.parent/'planning_budget/BoundedCampaignInputDriver.cs'
original=accepted.read_text(encoding='utf-8-sig')
old='        if((D2.CompletedNodes&1)==0) { yield return CatchBatch(Mathf.Max(0,3-D2.FrogsDelivered-G.PocketFrogCount)); yield return Use(S2("Intake")); }'
new='''        if((D2.CompletedNodes&1)==0)
        {
            // CatchBatch expects the total pocket count, including frogs restored by Continue.
            yield return CatchBatch(Mathf.Max(0,3-D2.FrogsDelivered));
            yield return Use(S2("Intake"), () => (D2.CompletedNodes & 1) != 0);
        }'''
assert original.count(old)==1
source=original.replace(old,new)
candidate=BASE/'BoundedCampaignInputDriver.cs';candidate.write_text(source,encoding='utf-8')
(BASE/'navigation.diff').write_text(''.join(difflib.unified_diff(original.splitlines(True),source.splitlines(True),fromfile='accepted/planning_budget',tofile='candidate/f2_intake_resume')),encoding='utf-8')
(BASE/'patch_manifest.json').write_text(json.dumps({'status':'STAGED_NOT_LIVE','accepted_path':str(accepted),'accepted_sha256':hashlib.sha256(accepted.read_bytes()).hexdigest(),'candidate_sha256':hashlib.sha256(candidate.read_bytes()).hexdigest(),'scope':'Only ObjectivesFloor2 Intake block; no gameplay files'},indent=2),encoding='utf-8')
print('Staged one-block F2 intake correction; accepted source unchanged.')
