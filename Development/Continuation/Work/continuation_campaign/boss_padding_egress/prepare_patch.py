from pathlib import Path
import hashlib,json,difflib
BASE=Path(__file__).parent
accepted=BASE.parent/'boss_reposition/BoundedCampaignInputDriver.cs'
original=accepted.read_text(encoding='utf-8-sig');s=original
def replace(old,new):
    global s
    assert s.count(old)==1,old[:100]
    s=s.replace(old,new)
replace('        public double maxCombatQueryMs;','''        public double maxCombatQueryMs;
        public int combatPaddingEscapeChecks;''')
replace('    int combatStrafeSign = 1, lastBossTargetId;', '''    int combatStrafeSign = 1, lastBossTargetId;
    float nextPaddingEscapeNote;''')
replace('    bool SafeCombatStep(Vector3 from, Vector3 destination)', '''    bool CombatEdge(Vector3 from, Vector3 to)
    {
        var cc = P.GetComponent<CharacterController>();
        float physicalRadius = cc.radius, paddedRadius = physicalRadius + .015f;
        var delta = to - from; delta.y = 0;
        float length = delta.magnitude;
        if (length < .001f) return true;
        var direction = delta / length;
        Vector3 Lower(Vector3 p, float radius) => p + Vector3.up * (radius + .08f);
        Vector3 Upper(Vector3 p, float radius) => p + Vector3.up * (cc.height - radius);
        var hits = Physics.CapsuleCastAll(Lower(from, paddedRadius), Upper(from, paddedRadius), paddedRadius,
            direction, length, ~0, QueryTriggerInteraction.Ignore).Where(h => !Own(h.collider)).ToArray();
        if (hits.Length == 0) return true;

        // A start-overlap caused only by the QA safety margin is not a wall in every direction.
        // Do not excuse a later hit, a real-body overlap, or any physical-radius sweep hit.
        var initial = Physics.OverlapCapsule(Lower(from, paddedRadius), Upper(from, paddedRadius), paddedRadius,
            ~0, QueryTriggerInteraction.Ignore).Where(c => !Own(c)).ToArray();
        if (initial.Length == 0 || hits.Any(h => h.distance > .001f || !initial.Contains(h.collider))) return false;
        if (Physics.OverlapCapsule(Lower(from, physicalRadius), Upper(from, physicalRadius), physicalRadius,
            ~0, QueryTriggerInteraction.Ignore).Any(c => !Own(c))) return false;
        if (Physics.CapsuleCastAll(Lower(from, physicalRadius), Upper(from, physicalRadius), physicalRadius,
            direction, length, ~0, QueryTriggerInteraction.Ignore).Any(h => !Own(h.collider))) return false;
        if (Physics.OverlapCapsule(Lower(to, paddedRadius), Upper(to, paddedRadius), paddedRadius,
            ~0, QueryTriggerInteraction.Ignore).Any(c => !Own(c))) return false;

        // Sweep from the clear endpoint back. Only the same initial padding contact is allowed,
        // confined to the final4.5cm; this rejects tangential contact and crossing a thin wall.
        var reverse = Physics.CapsuleCastAll(Lower(to, paddedRadius), Upper(to, paddedRadius), paddedRadius,
            -direction, length, ~0, QueryTriggerInteraction.Ignore).Where(h => !Own(h.collider)).ToArray();
        if (reverse.Any(h => !initial.Contains(h.collider) || h.distance < Mathf.Max(0, length - .045f))) return false;
        report.combatPaddingEscapeChecks++;
        if (Now >= nextPaddingEscapeNote)
        {
            nextPaddingEscapeNote = Now + 2f;
            RecordTactic("combat padding escape candidate from=" + from + " to=" + to + " initial=["
                + string.Join(",", initial.Select(c => c.name)) + "]; physical sweep clear; reverse clear until start margin");
        }
        return true;
    }
    bool SafeCombatStep(Vector3 from, Vector3 destination)''')
replace('''        // Capsule sweeps plus grounded samples: no ignored boss/NPC colliders or invented free cells.
        if (!Edge(from, destination) || !Edge(P.transform.position, P.transform.position + destination - from)) return false;''', '''        // Ground and actual-height sweeps, including narrowly verified escape from QA padding only.
        if (!CombatEdge(from, destination) || !CombatEdge(P.transform.position, P.transform.position + destination - from)) return false;''')
candidate=BASE/'BoundedCampaignInputDriver.cs';candidate.write_text(s,encoding='utf-8')
(BASE/'navigation.diff').write_text(''.join(difflib.unified_diff(original.splitlines(True),s.splitlines(True),fromfile='frozen/boss_reposition',tofile='candidate/boss_padding_egress')),encoding='utf-8')
(BASE/'patch_manifest.json').write_text(json.dumps({'status':'STAGED_NOT_LIVE','accepted_path':str(accepted),'accepted_sha256':hashlib.sha256(accepted.read_bytes()).hexdigest(),'candidate_sha256':hashlib.sha256(candidate.read_bytes()).hexdigest(),'scope':'Only F1 CombatEdge QA-padding egress; no global Edge relaxation'},indent=2),encoding='utf-8')
print('Staged QA-padding egress candidate; predecessor unchanged.')
