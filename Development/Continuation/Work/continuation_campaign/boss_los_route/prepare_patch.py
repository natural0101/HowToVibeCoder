from pathlib import Path
import hashlib,json,difflib
BASE=Path(__file__).parent
accepted=BASE.parent/'boss_padding_egress/BoundedCampaignInputDriver.cs'
original=accepted.read_text(encoding='utf-8-sig');s=original
def replace(old,new):
    global s
    assert s.count(old)==1,old[:100]
    s=s.replace(old,new)
replace('        public int combatPaddingEscapeChecks;','''        public int combatPaddingEscapeChecks, combatSightRoutes, combatSightReacquired;
        public float f1BossHpAtFightStart, f1BossHpObserved, f1BossShieldObserved, f1MaxNoDamageSeconds;''')
replace('    float nextPaddingEscapeNote;', '''    float nextPaddingEscapeNote;
    float f1SightLostAt = -1, f1LastDamageAt, f1PreviousHp, f1PreviousShield;
    bool f1DamageTracking;''')
replace('        int cellLimit = int.MaxValue, float deadline = float.PositiveInfinity)',
        '        int cellLimit = int.MaxValue, float deadline = float.PositiveInfinity, bool combatRoute = false)')
old='lastRouteFailure = "Bounded frog route deferred: " + (target ? target.name : pointGoal.ToString()) + "; cells=" + count;'
assert s.count(old)==2;s=s.replace(old,'lastRouteFailure = (combatRoute ? "Bounded combat route deferred: " : "Bounded frog route deferred: ") + (target ? target.name : pointGoal.ToString()) + "; cells=" + count;')
old='EndPlan("FROG_BUDGET")';assert s.count(old)==2;s=s.replace(old,'EndPlan(combatRoute ? "COMBAT_BUDGET" : "FROG_BUDGET")')
replace('            var at = queue.Dequeue(); Vector3 point = at == start ? P.transform.position : World(at);', '''            var at = queue.Dequeue();
            Vector3 point = at == start ? (combatRoute ? new Vector3(P.transform.position.x, level, P.transform.position.z) : P.transform.position) : World(at);''')
replace('                if (!Edge(point, pos)) continue;', '                if (!(combatRoute ? CombatEdge(point, pos) : Edge(point, pos))) continue;')
replace('if (target && Visible(destination, target, 40f, out _, false)) score += .5f;', 'if (target && Visible(destination, target, 40f, out _, false)) score += 10f;')
replace('    IEnumerator Fight(int floor, float timeout = 300)', '''    bool F1GroundSight(Component target, out Vector3 focus)
    {
        focus = target ? BoundsOf(target).center : Vector3.zero;
        return target && CombatGroundFoot(out var foot) && Visible(foot, target, 22f, out focus, false);
    }
    void ObserveF1Damage()
    {
        var boss = ElevatorBossController.Instance;
        if (!boss || !boss.IsInCombat) return;
        if (!f1DamageTracking)
        {
            f1DamageTracking = true; f1LastDamageAt = Now;
            report.f1BossHpAtFightStart = boss.Hp;
        }
        else if (boss.Hp < f1PreviousHp - .01f || boss.ShieldHp < f1PreviousShield - .01f) f1LastDamageAt = Now;
        f1PreviousHp = boss.Hp; f1PreviousShield = boss.ShieldHp;
        report.f1BossHpObserved = boss.Hp; report.f1BossShieldObserved = boss.ShieldHp;
        report.f1MaxNoDamageSeconds = Mathf.Max(report.f1MaxNoDamageSeconds, Now - f1LastDamageAt);
        if (Now - f1LastDamageAt > 25f)
            throw new TimeoutException("F1 combat made no observed boss/shield damage for25s; no successful combat progress claimed");
    }
    IEnumerator ReacquireF1Sight(Component target)
    {
        float deadline = Now + 18f;
        fire = false; movement = Vector3.zero; combatStepValid = false;
        RecordTactic("F1 sight lost; bounded physical route to " + target.name);
        for (int attempt = 0; attempt < 3 && Now < deadline; attempt++)
        {
            if (!target || !ElevatorBossController.Instance.IsInCombat) yield break;
            ObserveF1Damage();
            if (F1GroundSight(target, out look))
            {
                hasLook = true; report.combatSightReacquired++; f1SightLostAt = -1;
                RecordTactic("F1 grounded sight reacquired from=" + P.transform.position); yield break;
            }
            if (VisibleBossThreat()) { RecordTactic("F1 sight route yielded to visible nearby threat"); yield break; }
            report.replans++; report.combatSightRoutes++;
            movement = Vector3.zero; fire = false;
            yield return Plan(target, 22f, false, null, 6000, Mathf.Min(deadline, Now + 4f), true);
            if (planned == null) { yield return Wait(.15f); continue; }
            // Copy the path; later plans must not overwrite an in-flight route.
            var route = planned.ToArray(); bool replan = false;
            foreach (var waypoint in route)
            {
                float stepDeadline = Mathf.Min(deadline, Now + 1.5f), progressAt = Now;
                var anchor = P.transform.position;
                while (Now < stepDeadline)
                {
                    if (!target || !ElevatorBossController.Instance.IsInCombat) { movement = Vector3.zero; yield break; }
                    ObserveF1Damage();
                    if (F1GroundSight(target, out look))
                    {
                        movement = Vector3.zero; hasLook = true; report.combatSightReacquired++; f1SightLostAt = -1;
                        RecordTactic("F1 grounded sight reacquired from=" + P.transform.position); yield break;
                    }
                    if (VisibleBossThreat()) { movement = Vector3.zero; yield break; }
                    if (!CombatGroundFoot(out var foot)) { replan = true; break; }
                    var destination = new Vector3(waypoint.x, foot.y, waypoint.z);
                    var delta = destination - foot; delta.y = 0;
                    if (delta.magnitude < .23f) break;
                    var traveled = P.transform.position - anchor; traveled.y = 0;
                    if (traveled.magnitude > .12f) { anchor = P.transform.position; progressAt = Now; }
                    if (Now - progressAt > .65f || !SafeCombatStep(foot, destination))
                    {
                        report.combatStepRecoveries++; RecordRouteStall(destination); replan = true; break;
                    }
                    // Aim remains on target; input movement alone follows the verified route.
                    bool visible = Visible(P.transform.position, target, 40f, out look, false); hasLook = true;
                    fire = visible && Vector3.Angle(P.PlayerCamera.transform.forward, look - P.PlayerCamera.transform.position) < 8f;
                    if (fire) report.fireFrames++;
                    movement = delta; yield return null;
                }
                if (Now >= stepDeadline) replan = true;
                if (replan || Now >= deadline) break;
            }
            movement = Vector3.zero; fire = false;
        }
        throw new TimeoutException("F1 grounded firing sight not reacquired within3routes/18s; last=" + lastRouteFailure);
    }
    IEnumerator Fight(int floor, float timeout = 300)''')
replace('        combatStepValid = false; combatNoStepSince = -1; combatProgressAnchor = P.transform.position; combatProgressAt = Now;', '''        combatStepValid = false; combatNoStepSince = -1; combatProgressAnchor = P.transform.position; combatProgressAt = Now;
        if (floor == 1) { f1SightLostAt = -1; f1DamageTracking = false; ObserveF1Damage(); }''')
replace('''                bool visible = Visible(P.transform.position, target, 40f, out look, false); hasLook = true;
                F1CombatStep(ElevatorBossController.Instance, target);''', '''                ObserveF1Damage();
                bool visible = Visible(P.transform.position, target, 40f, out look, false); hasLook = true;
                if (F1GroundSight(target, out _)) f1SightLostAt = -1;
                else
                {
                    if (f1SightLostAt < 0) f1SightLostAt = Now;
                    if (Now - f1SightLostAt > .6f)
                    {
                        yield return ReacquireF1Sight(target);
                        combatStepValid = false; combatProgressAnchor = P.transform.position; combatProgressAt = Now;
                        continue;
                    }
                }
                F1CombatStep(ElevatorBossController.Instance, target);''')
candidate=BASE/'BoundedCampaignInputDriver.cs';candidate.write_text(s,encoding='utf-8')
(BASE/'navigation.diff').write_text(''.join(difflib.unified_diff(original.splitlines(True),s.splitlines(True),fromfile='frozen/boss_padding_egress',tofile='candidate/boss_los_route')),encoding='utf-8')
(BASE/'patch_manifest.json').write_text(json.dumps({'status':'STAGED_NOT_LIVE','accepted_path':str(accepted),'accepted_sha256':hashlib.sha256(accepted.read_bytes()).hexdigest(),'candidate_sha256':hashlib.sha256(candidate.read_bytes()).hexdigest(),'scope':'F1 bounded grounded LOS route; combat-only Plan edge mode;25s real damage watchdog'},indent=2),encoding='utf-8')
print('Staged LOS route candidate; predecessor unchanged.')
