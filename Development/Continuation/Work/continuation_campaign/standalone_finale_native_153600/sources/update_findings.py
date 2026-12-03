"""Append-only dated evidence reconciliation; never edit original/frozen findings."""
from pathlib import Path
import copy, datetime, hashlib, json, subprocess
from preflight import REPO, HERE, inspect

def sha(path): return hashlib.sha256(path.read_bytes()).hexdigest()
def read(path): return json.loads(path.read_bytes())

def main():
    original=HERE.parent/'findings_28_current_20261203_115537_summary.json'
    original_sha=sha(original); d=read(original); old_date=d['createdUtc']
    now=datetime.datetime.now(datetime.timezone.utc)
    base=REPO/'Development/Continuation/Work/continuation_campaign'
    installer_path=base/'delivery_145455/verify_installer_v2/live_receipt_152256.json'
    hero_path=base/'hero_v7_targeted_152757/root_visual_review.json'
    viktoria_path=base/'character_review_151534/root_review.json'
    installer=read(installer_path); hero=read(hero_path); character=read(viktoria_path)
    assert installer['status']=='INSTALL_PAYLOAD_AND_OWNER_SHORTCUTS_PASS'
    assert installer['checked_files']==205 and not installer['mismatches'] and not installer['errors']
    assert installer['uninstall_registry_restored'] and installer['shortcuts_restored_exactly'] and len(installer['shortcutScope'])==8
    assert hero['status']=='SCOPED_NECK_VISUAL_PASS' and len(hero['viewsOpened'])==8
    assert hero['nativeExitCode']==0 and hero['preferencesAndSavesRestoredExactly'] and hero['consoleErrors']==0
    assert character['viktoriaV11e']['installed'] is False
    assert character['viktoriaV11e']['lowerHemTriangles']=='scoped visual PASS'
    assert sha(REPO/'Assets/Models/Hero/Hero90s_Unity.glb')=='6a8a6d6224c7a40183d7558cefc9cd1a1f66dadc75c766806a1602e68295e514'
    audit=inspect()
    d['createdUtc']=now.isoformat(); d['priorSummary']={'path':str(original),'sha256':original_sha,'createdUtc':old_date}
    d['repoHead']=subprocess.check_output(['git','rev-parse','HEAD'],cwd=REPO,text=True).strip()
    d['historicalEvidencePolicy']='Unchanged original entries and manifest comparisons carry their earlier evidence date. This update rereads only newly relevant receipts and exact stable assembly/current Hero source; no unaffected suite was repeated.'
    d['deliveryRegressionOutsideOriginal28']={
        'status':'ROOT_DELIVERY_PASS_AND_SAFE_HELPER_LIVE_PASS',
        'historicalCause':'Old helper restored registry but left game/uninstall shortcuts pointing to TEMP.',
        'currentDelivery':'Permanent Development installation verified against 205 shipping files; stable game/uninstall target and working directory, installed callback route25 states passed. Root source review records delivery correction.',
        'safeHelperLive':{'run':'152256_3edadeea','nativeExitCode':0,'checkedFiles':205,'mismatches':[],
                         'eightScopedShortcutPathsRestoredExactly':True,'twoUninstallRegistryBranchesRestored':True,
                         'sourceAndInstallerUnchanged':True,'ownedTreeExited':True,'gameLaunchedByInstallerHelper':False},
        'source':str(installer_path),'currentAssemblySha256':audit['assembly_sha256'],
        'payloadCharacters':'Installed EXE HeroV5/ViktoriaV7b; current Unity-project HeroV7 is not in this delivered payload.'}
    d['currentMajorRisks'][2]['risk']='Unity project HeroV7/source28 installed; lower-neck scoped Editor PASS, whole hero/cuff/pocket/standalone open. Installed EXE remains HeroV5. Viktoria Assets V7b/Time0; transient V11e LOD2 hem/collar scoped PASS, no upgrade installed, dark/mottled skin open. Full weapon FOV/wall matrix open.'
    rows={r['id']:r for r in d['findings']}
    rows['GP-001']['preparedNextGate']='standalone_finale_native_v1: exact stable assembly and genuine124825 preflight PASS; 19 CPU negative guards; live native foreground, continuous passage, final-save/Continue/relaunch NOT RUN. Root-only candidate, not acceptance.'
    rows['FPS-01']['confirmed']='Prior HeroV5/shotgun runtime scoped Editor checks remain historical evidence. Project now HeroV7 with only lower-neck targeted visual PASS; shipped player remains HeroV5. Existing standalone Playing frames show ordinary FOV only.'
    rows['MOD-04']['confirmed']='Character LODs exist. V11e transient LOD2 hem/collar/idle three-view scoped PASS supersedes the older V11d LOD2 rejection only for those candidate surfaces. Installed Viktoria remains V7b; profiler/LOD transitions remain open.'
    rows['MOD-06']['confirmed']='Assets Viktoria remain V7b/Time0. Transient V11e LOD2 three fresh views received root scoped hem/collar PASS, native exit0 and exact restoration; dark/mottled skin remains open. Candidate is not installed or accepted as a whole model.'
    rows['MOD-09']['confirmed']='Historical hand/belt metrics unchanged. Unity project HeroV7/source28 lower-neck normals fix installed, actual four color plus four masks root-viewed; registry PASS, console0, native0, exact restore. Whole hero/cuff/pocket and new standalone not accepted; shipped EXE remains HeroV5.'
    rows['MOD-09']['remaining']='All 11 hands: opaque culling, exact current GPU budget and deformation. Latest installed source HeroV7 requires rebuilt standalone; neck scope does not close original viewmodel budget finding.'
    d['confirmedFixedScopes'].extend([
        {'scope':'Stable owner delivery and safe installer recheck','evidence':str(installer_path),'status':'SCOPED_PASS','notProofOf':'Native campaign, performance or current source characters'},
        {'scope':'HeroV7 installed lower-neck surface','evidence':str(hero_path),'status':'SCOPED_EDITOR_VISUAL_PASS','notProofOf':'Whole hero, cuff/pocket, standalone'},
        {'scope':'Viktoria V11e transient LOD2 hem/collar','evidence':str(viktoria_path),'status':'SCOPED_TRANSIENT_VISUAL_PASS','notProofOf':'Installed asset, whole skin, standalone'}])
    d['newEvidence']=[{'path':str(p),'sha256':sha(p),'role':role} for p,role in
        [(installer_path,'live installer raw receipt'),(hero_path,'root visual acceptance separate from raw capture status'),
         (viktoria_path,'root transient review; historical HeroV6 subentry superseded only by new HeroV7 evidence'),
         (REPO/'Development/Continuation/CURRENT_CHECKPOINT.md','current source checkpoint; root observations')]]
    d['exactReleaseNextGate']=audit
    d['writes']='Only a new dated staging JSON. Original/frozen summaries, canonical findings, Assets, owner state and receipts unchanged.'
    assert len(d['findings'])==28 and len({r['id'] for r in d['findings']})==28
    assert all(r['wholeFindingClosureClaimed'] is False for r in d['findings'])
    output=HERE.parent/('findings_28_current_'+now.strftime('%Y%m%d_%H%M%S')+'_summary.json')
    with output.open('x',encoding='utf-8') as stream: json.dump(d,stream,ensure_ascii=False,indent=2)
    assert sha(original)==original_sha
    print(json.dumps({'status':'UPDATED_DATED_ONLY','path':str(output),'count':28,'originalUnchanged':True,'wholeClosuresClaimed':0,'sha256':sha(output)}))

if __name__=='__main__': main()
