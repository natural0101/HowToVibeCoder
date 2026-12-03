from pathlib import Path
import hashlib,json,difflib
BASE=Path(__file__).parent
accepted=BASE.parent/'f2_intake_resume/BoundedCampaignInputDriver.cs'
original=accepted.read_text(encoding='utf-8-sig');s=original
def replace(old,new):
    global s
    assert s.count(old)==1,old[:100]
    s=s.replace(old,new)
replace('        public int deferredFrogs;','''        public int deferredFrogs;
        public int combatStepSelections, combatStepRecoveries, combatBlockedFrames;
        public double maxCombatQueryMs;''')
replace('    bool walkNeedsReplan, frogNavigationReached;','''    bool walkNeedsReplan, frogNavigationReached;
    bool bossDefensiveFire, combatStepValid;
    Vector3 combatStepGoal, combatProgressAnchor;
    float combatProgressAt, combatNoStepSince = -1, nextCombatNote;
    int combatStrafeSign = 1, lastBossTargetId;''')
replace('if (handlingDefense) report.defensiveShots++;', 'if (handlingDefense || bossDefensiveFire) report.defensiveShots++;')
start=s.index('    IEnumerator Fight(')
s=s[:start]+'''    bool CombatGroundFoot(out Vector3 foot)
    {
        // Read actual floor support, including while normal Space input has the player airborne.
        foot = P.transform.position;
        var support = Physics.RaycastAll(foot + Vector3.up * .02f, Vector3.down, 3f, ~0, QueryTriggerInteraction.Ignore)
            .Where(h => !Own(h.collider) && h.normal.y > .7f && !h.collider.GetComponentInParent<ElevatorBossController>()
                && !h.collider.GetComponentInParent<VibeCoderNPC>()).OrderBy(h => h.distance).FirstOrDefault();
        if (!support.collider) return false;
        foot.y = support.point.y + .08f;
        return true;
    }
    bool SafeCombatStep(Vector3 from, Vector3 destination)
    {
        // Capsule sweeps plus grounded samples: no ignored boss/NPC colliders or invented free cells.
        if (!Edge(from, destination) || !Edge(P.transform.position, P.transform.position + destination - from)) return false;
        for (int i = 1; i <= 3; i++) if (!Clear(Vector3.Lerp(from, destination, i / 3f))) return false;
        return true;
    }
    VibeCoderNPC VisibleBossThreat()
    {
        // Unlike economy defense, this never leaves the boss to visit coffee/bait stations.
        return FieldCoders().Where(n => n && n.isActiveAndEnabled && n.State == CoderAIState.Combat && n.Health > 0)
            .Where(n => Vector3.Distance(n.transform.position, P.transform.position) < (n.IsEnforcer ? 14f : 6f)
                && Visible(P.transform.position, n, 22f, out _, false))
            .OrderBy(n => (n.transform.position - P.transform.position).sqrMagnitude).FirstOrDefault();
    }
    void F1CombatStep(ElevatorBossController boss, Component target)
    {
        double started = CpuMs;
        try
        {
            if (!CombatGroundFoot(out var foot))
            {
                movement = Vector3.zero; combatStepValid = false; report.combatBlockedFrames++;
                if (combatNoStepSince < 0) { combatNoStepSince = Now; RecordTactic("combat floor support unavailable at " + P.transform.position); }
                if (Now - combatNoStepSince > 2.5f) throw new InvalidOperationException("No physical F1 floor support for 2.5s");
                return;
            }
            var traveled = P.transform.position - combatProgressAnchor; traveled.y = 0;
            if (traveled.magnitude > .12f) { combatProgressAnchor = P.transform.position; combatProgressAt = Now; }
            else if (combatStepValid && Now - combatProgressAt > .7f)
            {
                report.combatStepRecoveries++; combatStrafeSign = -combatStrafeSign; combatStepValid = false;
                combatProgressAt = Now; RecordRouteStall(combatStepGoal);
            }
            var remaining = combatStepGoal - foot; remaining.y = 0;
            if (combatStepValid && (remaining.magnitude < .25f || !SafeCombatStep(foot, combatStepGoal))) combatStepValid = false;
            if (!combatStepValid)
            {
                var away = foot - boss.transform.position; away.y = 0;
                float distance = away.magnitude; away = distance > .01f ? away / distance : -P.transform.forward;
                var tangent = Vector3.Cross(Vector3.up, away) * combatStrafeSign;
                // Retreat from contact, then circle at ranged distance; never seek a point through the boss.
                var preferred = (tangent + away * Mathf.Clamp((9f - distance) * .5f, -.4f, 2f)).normalized;
                float bestScore = float.NegativeInfinity;
                foreach (float length in new[] { 1.05f, .60f })
                {
                    for (int i = 0; i < 16; i++)
                    {
                        float angle = i * 22.5f * Mathf.Deg2Rad;
                        var direction = new Vector3(Mathf.Cos(angle), 0, Mathf.Sin(angle));
                        var destination = foot + direction * length;
                        if (!SafeCombatStep(foot, destination)) continue;
                        var fromBoss = destination - boss.transform.position; fromBoss.y = 0;
                        float nextDistance = fromBoss.magnitude;
                        float score = Vector3.Dot(direction, preferred) * 3f
                            - Mathf.Abs(nextDistance - 9f) * .22f + length * .15f;
                        if (nextDistance < 6f) score += (nextDistance - distance) * 5f;
                        if (target && Visible(destination, target, 40f, out _, false)) score += .5f;
                        foreach (var threat in FieldCoders())
                        {
                            if (!threat || !threat.isActiveAndEnabled || threat.State != CoderAIState.Combat || threat.Health <= 0) continue;
                            float separation = Vector3.Distance(destination, threat.transform.position);
                            if (separation < 4f) score -= (4f - separation) * 2f;
                        }
                        if (score <= bestScore) continue;
                        bestScore = score; combatStepGoal = destination; combatStepValid = true;
                    }
                    if (combatStepValid) break; // Shorter step only if every longer sweep is blocked.
                }
                if (combatStepValid)
                {
                    report.combatStepSelections++;
                    if (Now >= nextCombatNote)
                    {
                        nextCombatNote = Now + 2f;
                        RecordTactic("combat physical step from=" + foot + " to=" + combatStepGoal + " bossDistance=" + distance.ToString("F2", CultureInfo.InvariantCulture));
                    }
                }
            }
            if (!combatStepValid)
            {
                movement = Vector3.zero; report.combatBlockedFrames++;
                if (combatNoStepSince < 0)
                {
                    combatNoStepSince = Now; combatStrafeSign = -combatStrafeSign;
                    RecordRouteStall(foot + (foot - boss.transform.position).normalized);
                }
                if (Now - combatNoStepSince > 2.5f) throw new InvalidOperationException("No safe physical F1 combat step for 2.5s at " + P.transform.position);
                return;
            }
            combatNoStepSince = -1;
            movement = combatStepGoal - foot; movement.y = 0;
        }
        finally { report.maxCombatQueryMs = Math.Max(report.maxCombatQueryMs, CpuMs - started); }
    }
''' + s[start:]
replace('        yield return Equip(WeaponType.MicroUzi); combat = true; float end = Now + timeout;', '''        yield return Equip(WeaponType.MicroUzi); combat = true; float end = Now + timeout;
        combatStepValid = false; combatNoStepSince = -1; combatProgressAnchor = P.transform.position; combatProgressAt = Now;''')
replace('''                var drone = All<BossHunterDrone>().OrderBy(d => (d.transform.position - P.transform.position).sqrMagnitude).FirstOrDefault();
                target = drone ? (Component)drone : b; center = new Vector3(0, 0, -6.3f);''', '''                var threat = VisibleBossThreat();
                var drone = All<BossHunterDrone>().Where(d => d && d.isActiveAndEnabled && Visible(P.transform.position, d, 40f, out _, false))
                    .OrderBy(d => (d.transform.position - P.transform.position).sqrMagnitude).FirstOrDefault();
                target = threat ? (Component)threat : drone ? (Component)drone : b;
                bossDefensiveFire = threat; center = b.transform.position;
                if (target.GetInstanceID() != lastBossTargetId)
                {
                    lastBossTargetId = target.GetInstanceID();
                    RecordTactic("F1 combat target=" + target.name + " raidDefense=" + bossDefensiveFire + " hp=" + P.Health);
                }''')
replace('''            look = BoundsOf(target).center; hasLook = true;
            if (!Visible(P.transform.position, target, 43, out _, false))''', '''            if (floor == 1)
            {
                bool visible = Visible(P.transform.position, target, 40f, out look, false); hasLook = true;
                F1CombatStep(ElevatorBossController.Instance, target);
                // Movement selection never takes over look/fire. Keep shooting the visible target while retreating.
                fire = visible && Vector3.Angle(P.PlayerCamera.transform.forward, look - P.PlayerCamera.transform.position) < 8f;
                if (fire) report.fireFrames++;
                yield return null; continue;
            }
            look = BoundsOf(target).center; hasLook = true;
            if (!Visible(P.transform.position, target, 43, out _, false))''')
replace('        fire = combat = false; movement = Vector3.zero; yield return Wait(1.5f);', '        fire = combat = bossDefensiveFire = false; combatStepValid = false; movement = Vector3.zero; yield return Wait(1.5f);')
candidate=BASE/'BoundedCampaignInputDriver.cs';candidate.write_text(s,encoding='utf-8')
(BASE/'navigation.diff').write_text(''.join(difflib.unified_diff(original.splitlines(True),s.splitlines(True),fromfile='accepted/f2_intake_resume',tofile='candidate/boss_reposition')),encoding='utf-8')
(BASE/'patch_manifest.json').write_text(json.dumps({'status':'STAGED_NOT_LIVE','accepted_path':str(accepted),'accepted_sha256':hashlib.sha256(accepted.read_bytes()).hexdigest(),'candidate_sha256':hashlib.sha256(candidate.read_bytes()).hexdigest(),'scope':'F1 combat harness only; retains F2 intake correction'},indent=2),encoding='utf-8')
print('Staged tactical input candidate; accepted source unchanged.')
