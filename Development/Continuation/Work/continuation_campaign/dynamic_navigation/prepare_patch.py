"""Staging-only bounded ordinary-input navigation correction; no game-state writes."""
from pathlib import Path
import hashlib,json,difflib

BASE=Path(__file__).parent
SOURCE=BASE.parent/'BoundedCampaignInputDriver.cs'
original=SOURCE.read_text(encoding='utf-8-sig');text=original
changes=[]
def replace(old,new):
    global text
    assert text.count(old)==1,(old[:90],text.count(old))
    text=text.replace(old,new,1);changes.append({'old':old,'new':new})

replace('bool suspended, injectedFire, checkpointing;','bool suspended, injectedFire, checkpointing;\n    bool walkNeedsReplan;')
replace('IEnumerator RecoverRouteBlockage(Vector3 toward, int attempt)',
        'IEnumerator RecoverRouteBlockage(Vector3 toward, int attempt, bool preferSideStep = false)')
replace('var destination=candidates.OrderBy(p=>(p-toward).sqrMagnitude).First();', '''var forward=toward-start;forward.y=0;forward.Normalize();
        var right=Vector3.Cross(Vector3.up,forward);
        // A stalled forward step must not select the same forward corridor again.
        // Alternate the preferred side; physical capsule/floor/hazard checks still decide safety.
        var destination=candidates.OrderBy(p=>
        {
            if(!preferSideStep)return (p-toward).sqrMagnitude;
            var delta=p-start;delta.y=0;var direction=delta.normalized;
            float forwardness=Vector3.Dot(direction,forward);
            return Mathf.Abs(forwardness)*2f+Mathf.Max(0,forwardness)*2f
                +Vector3.Dot(direction,right)*(attempt%2==0?.2f:-.2f)
                +Mathf.Abs(delta.magnitude-.75f)*.5f+(p-toward).sqrMagnitude*.1f;
        }).First();''')
replace('IEnumerator WalkPoint(Vector3 destination, float timeout = 15)\n    {\n        float end = Now + timeout, lastProgress = Now; Vector3 anchor = P.transform.position;', '''void RecordRouteStall(Vector3 destination)
    {
        var cc=P.GetComponent<CharacterController>();float r=cc.radius+.015f;
        var from=P.transform.position;var delta=destination-from;delta.y=0;
        var blockers=Physics.CapsuleCastAll(from+Vector3.up*(r+.08f),from+Vector3.up*(cc.height-r),
            r,delta.normalized,delta.magnitude,~0,QueryTriggerInteraction.Ignore)
            .Where(h=>!Own(h.collider)).Select(h=>h.collider.name+"@"+h.distance.ToString("F2",CultureInfo.InvariantCulture)).Take(6);
        var nearby=All<VibeCoderNPC>().Where(n=>n && Vector3.Distance(n.transform.position,from)<1.8f)
            .Select(n=>n.name+"@"+Vector3.Distance(n.transform.position,from).ToString("F2",CultureInfo.InvariantCulture)).Take(6);
        RecordTactic("route stalled from="+from+" toward="+destination+" cc="+cc.collisionFlags
            +" enabled="+P.enabled+"/"+cc.enabled+" cast=["+string.Join(",",blockers)+"] nearbyNPC=["+string.Join(",",nearby)+"]");
        if(report.routeRecoveries<2)Shot("route-stall-"+report.routeRecoveries);
    }
    IEnumerator WalkPoint(Vector3 destination, float timeout = 15, bool allowReplan = false)
    {
        walkNeedsReplan=false;
        float end = Now + timeout, lastProgress = Now; Vector3 anchor = P.transform.position;''')
replace('if (Now - lastProgress > 2.2f) throw new InvalidOperationException("Physical route obstructed at " + P.transform.position + " toward " + destination);', '''if (allowReplan && (Now-lastProgress>.8f || !Edge(P.transform.position,destination)))
            {
                movement=Vector3.zero;fire=false;
                RecordRouteStall(destination);
                yield return RecoverRouteBlockage(destination,report.routeRecoveries,true);
                walkNeedsReplan=true;
                yield break; // Caller abandons the stale route and plans around the current world.
            }
            if (Now - lastProgress > 2.2f) throw new InvalidOperationException("Physical route obstructed at " + P.transform.position + " toward " + destination);''')
old='                yield return WalkPoint(waypoint);'
assert text.count(old)==2
text=text.replace(old,'                yield return WalkPoint(waypoint,15,true);\n                if(walkNeedsReplan)break;')
changes.append({'old':old,'new':'                yield return WalkPoint(waypoint,15,true);\n                if(walkNeedsReplan)break;','count':2})
# Native Continue applies the restored pose after the new scene's first frames.
# It is separately validated against the immutable checkpoint, not a harness teleport.
replace('if (scene == previousScene && previousPosition != Vector3.zero && Vector3.Distance(previousPosition, P.transform.position) > 6 && G.CurrentScreen == GameScreen.Playing)',
        'if ((!report.resumed || report.resumeStateMatched) && scene == previousScene && previousPosition != Vector3.zero && Vector3.Distance(previousPosition, P.transform.position) > 6 && G.CurrentScreen == GameScreen.Playing)')
(BASE/'BoundedCampaignInputDriver.cs').write_text(text,encoding='utf-8')
(BASE/'navigation.diff').write_text(''.join(difflib.unified_diff(original.splitlines(True),text.splitlines(True),fromfile='continuation_campaign/BoundedCampaignInputDriver.cs',tofile='dynamic_navigation/BoundedCampaignInputDriver.cs')),encoding='utf-8')
segment=(BASE.parent/'prepare_segment.py').read_text(encoding='utf-8')
assert segment.count("snapshot=base.parents[1]/'qa-session-state.pickle'")==1
segment=segment.replace("snapshot=base.parents[1]/'qa-session-state.pickle'","snapshot=base.parents[2]/'qa-session-state.pickle'")
(BASE/'prepare_segment.py').write_text(segment,encoding='utf-8')
receipt={'status':'STAGED_NOT_LIVE_VERIFIED','source':str(SOURCE),'source_sha256':hashlib.sha256(SOURCE.read_bytes()).hexdigest(),
 'staged_sha256':hashlib.sha256((BASE/'BoundedCampaignInputDriver.cs').read_bytes()).hexdigest(),
 'changes':changes,'owning_runtime_modified':False,'original_harness_modified':False,
 'limits_preserved':'segment25-100s +18s hard deadline; root Editor180s; same bounded navigation retries'}
(BASE/'patch_manifest.json').write_text(json.dumps(receipt,ensure_ascii=False,indent=2),encoding='utf-8')
print(json.dumps({k:v for k,v in receipt.items() if k!='changes'},indent=2))
