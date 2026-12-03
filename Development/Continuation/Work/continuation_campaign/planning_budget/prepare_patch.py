from pathlib import Path
import hashlib,json,difflib
BASE=Path(__file__).parent
accepted=BASE.parent/'dynamic_navigation/BoundedCampaignInputDriver.cs'
original=accepted.read_text(encoding='utf-8-sig');s=original
def replace(old,new):
    global s
    assert s.count(old)==1,old[:100]
    s=s.replace(old,new)
replace('    public static FullCampaignInputDriver Instance;', '''    [Serializable] public sealed class PlanRecord
    {
        public string target, outcome = "RUNNING";
        public int cells, slices, neighborChecks;
        public double started, wallMs, cpuMs, maxSliceMs;
    }
    public static FullCampaignInputDriver Instance;''')
replace('        public List<int> floorTransitions = new();','''        public List<PlanRecord> plans = new();
        public double maxPlanWorkPerFrameMs;
        public int deferredFrogs;
        public List<int> floorTransitions = new();''')
replace('    bool walkNeedsReplan;','''    bool walkNeedsReplan, frogNavigationReached;
    readonly Dictionary<int, float> frogRetryAfter = new();
    PlanRecord activePlan;
    double planWorkThisFrameMs;
    const double PlanSliceBudgetMs = 4;
    const int PlanSliceNodeLimit = 120, PlanSliceNeighborLimit = 900;
    static double CpuMs => System.Diagnostics.Stopwatch.GetTimestamp() * (1000.0 / System.Diagnostics.Stopwatch.Frequency);''')
replace('                stack.Clear();stack.Push(Checkpoint());stageDeadline=Now+16f;', '''                EndPlan("CHECKPOINT_INTERRUPTED");
                stack.Clear();stack.Push(Checkpoint());stageDeadline=Now+16f;''')
replace('            // Advance nested IEnumerator routines without Editor-only pumping or time overrides.', '''            planWorkThisFrameMs = 0;
            // Advance nested IEnumerator routines without Editor-only pumping or time overrides.''')
replace('        if (closed) return; closed = true; report.status = status; report.failure = reason;', '''        if (closed) return; closed = true; report.status = status; report.failure = reason;
        EndPlan("RUN_ENDED_" + status);''')
start=s.index('    IEnumerator Plan(');end=s.index('    IEnumerator RecoverRouteBlockage',start)
s=s[:start]+'''    void RecordPlanSlice(double started)
    {
        if (activePlan == null) return;
        double ms = CpuMs - started;
        activePlan.cpuMs += ms; activePlan.slices++;
        activePlan.maxSliceMs = Math.Max(activePlan.maxSliceMs, ms);
        planWorkThisFrameMs += ms;
        report.maxPlanWorkPerFrameMs = Math.Max(report.maxPlanWorkPerFrameMs, planWorkThisFrameMs);
    }
    void EndPlan(string outcome)
    {
        planning = false;
        if (activePlan == null) return;
        activePlan.outcome = outcome; activePlan.wallMs = (Now - begin - activePlan.started) * 1000;
        activePlan = null;
    }
    IEnumerator Plan(Component target, float reach, bool interaction, Vector3? pointGoal = null,
        int cellLimit = int.MaxValue, float deadline = float.PositiveInfinity)
    {
        if (planWorkThisFrameMs >= PlanSliceBudgetMs) yield return null;
        planning = true; planned = null;
        activePlan = new PlanRecord { target = target ? target.name : pointGoal.ToString(), started = Now - begin };
        report.plans.Add(activePlan);
        double sliceStarted = CpuMs; int sliceNodes = 0, sliceNeighbors = 0;
        routeLasers = All<F4LaserHazard>(); routeFarmHazards = All<Floor3Hazard>();
        const float cell = .45f; float level = P.transform.position.y > 2.5f ? 3.25f : .05f;
        Vector2Int Grid(Vector3 p) => new Vector2Int(Mathf.RoundToInt(p.x / cell), Mathf.RoundToInt(p.z / cell));
        Vector3 World(Vector2Int p) => new Vector3(p.x * cell, level, p.y * cell);
        var start = Grid(P.transform.position); var queue = new Queue<Vector2Int>(); queue.Enqueue(start);
        var parents = new Dictionary<Vector2Int, Vector2Int> { [start] = start }; var blocked = new HashSet<Vector2Int>();
        var directions = new[] { Vector2Int.up, Vector2Int.down, Vector2Int.left, Vector2Int.right, new Vector2Int(1,1), new Vector2Int(-1,1), new Vector2Int(1,-1), new Vector2Int(-1,-1) };
        int count = 0;
        while (queue.Count > 0)
        {
            if (!pointGoal.HasValue && !target) { RecordPlanSlice(sliceStarted); EndPlan("TARGET_GONE"); yield break; }
            if (count >= cellLimit || Now >= deadline)
            {
                lastRouteFailure = "Bounded frog route deferred: " + (target ? target.name : pointGoal.ToString()) + "; cells=" + count;
                RecordPlanSlice(sliceStarted); EndPlan("FROG_BUDGET"); RecordTactic(lastRouteFailure); yield break;
            }
            var at = queue.Dequeue(); Vector3 point = at == start ? P.transform.position : World(at);
            activePlan.cells = ++count; sliceNodes++;
            if (pointGoal.HasValue ? Vector3.Distance(point, pointGoal.Value) < .35f : Visible(point, target, reach, out _, interaction))
            {
                planned = new List<Vector3>();
                while (at != start) { planned.Add(World(at)); at = parents[at]; }
                planned.Reverse(); RecordPlanSlice(sliceStarted); EndPlan("FOUND"); yield break;
            }
            foreach (var d in directions)
            {
                // Budget inside the neighbor loop too: individual Physics calls remain indivisible.
                if (sliceNodes >= PlanSliceNodeLimit || sliceNeighbors >= PlanSliceNeighborLimit || planWorkThisFrameMs + CpuMs - sliceStarted >= PlanSliceBudgetMs)
                {
                    RecordPlanSlice(sliceStarted); yield return null;
                    sliceStarted = CpuMs; sliceNodes = sliceNeighbors = 0;
                    if (!pointGoal.HasValue && !target) { RecordPlanSlice(sliceStarted); EndPlan("TARGET_GONE"); yield break; }
                    if (Now >= deadline)
                    {
                        lastRouteFailure = "Bounded frog route deferred: " + (target ? target.name : pointGoal.ToString()) + "; cells=" + count;
                        RecordPlanSlice(sliceStarted); EndPlan("FROG_BUDGET"); RecordTactic(lastRouteFailure); yield break;
                    }
                }
                sliceNeighbors++; activePlan.neighborChecks++;
                var next = at + d;
                if (Mathf.Abs(next.x * cell) > 37 || Mathf.Abs(next.y * cell) > 37 || parents.ContainsKey(next) || blocked.Contains(next)) continue;
                Vector3 pos = World(next);
                if (G.CurrentFloor == 1 && pos.x > -6.8f && pos.x < -3.2f && pos.z > .6f && pos.z < 4.8f) { blocked.Add(next); continue; }
                if (!Clear(pos)) { blocked.Add(next); continue; }
                if (!Edge(point, pos)) continue;
                parents[next] = at; queue.Enqueue(next);
            }
        }
        lastRouteFailure = "No physical route to " + (target ? target.name : pointGoal.ToString()) + "; cells=" + count + "; from=" + P.transform.position;
        RecordPlanSlice(sliceStarted); EndPlan("NO_ROUTE"); RecordTactic(lastRouteFailure);
    }
''' + s[end:]
replace('    IEnumerator Navigate(Component target, float reach = 3.1f, bool interaction = true)\n    {\n        for (int attempt = 0; attempt < 8; attempt++)', '''    IEnumerator Navigate(Component target, float reach = 3.1f, bool interaction = true, bool optionalFrog = false)
    {
        frogNavigationReached = false;
        float frogDeadline = optionalFrog ? Now + 5f : float.PositiveInfinity;
        for (int attempt = 0; attempt < (optionalFrog ? 2 : 8); attempt++)''')
replace('            if (Visible(P.transform.position, target, reach, out _, interaction)) { movement = Vector3.zero; yield break; }\n            report.replans++; movement = Vector3.zero; yield return Plan(target, reach, interaction);\n            if(planned==null){yield return RecoverRouteBlockage(target.transform.position,attempt);continue;}', '''            if (Visible(P.transform.position, target, reach, out _, interaction)) { movement = Vector3.zero; frogNavigationReached = true; yield break; }
            if (Now >= frogDeadline) break;
            report.replans++; movement = Vector3.zero;
            yield return Plan(target, reach, interaction, null, optionalFrog ? 1800 : int.MaxValue,
                optionalFrog ? Mathf.Min(frogDeadline, Now + 1.8f) : float.PositiveInfinity);
            if (!target) yield break;
            if(planned==null)
            {
                if (!optionalFrog || (attempt == 0 && Now < frogDeadline)) yield return RecoverRouteBlockage(target.transform.position,attempt);
                continue;
            }''')
replace('                if (Now - routeStart > 3) break; // Refresh moving targets and live obstacles.', '                if (Now - routeStart > 3 || Now >= frogDeadline) break; // Refresh moving targets and live obstacles.')
replace('        if (target && !Visible(P.transform.position, target, reach, out _, interaction)) throw new InvalidOperationException("Navigation attempts exhausted: " + target.name + "; last=" + lastRouteFailure);', '''        frogNavigationReached = target && Visible(P.transform.position, target, reach, out _, interaction);
        movement = Vector3.zero;
        if (!optionalFrog && target && !frogNavigationReached) throw new InvalidOperationException("Navigation attempts exhausted: " + target.name + "; last=" + lastRouteFailure);''')
replace('''            var frog = All<BugFrogNPC>().Where(f => f.CanInteract() && (!f.RequiresNet || G.HasWeapon(WeaponType.CaptureNet)))
                .OrderBy(f => FrogRouteCost(f)).FirstOrDefault();
            if (!frog) { yield return Wait(1); continue; }
            int before = G.PocketFrogCount; yield return Use(frog, () => G.PocketFrogCount > before);''', '''            var frog = All<BugFrogNPC>().Where(f => f.CanInteract() && (!f.RequiresNet || G.HasWeapon(WeaponType.CaptureNet))
                && (!frogRetryAfter.TryGetValue(f.GetInstanceID(), out var retry) || Now >= retry))
                .OrderBy(f => FrogRouteCost(f)).FirstOrDefault();
            if (!frog) { yield return Wait(.5f); continue; }
            int before = G.PocketFrogCount;
            yield return TryCatchFrog(frog, before);
            if (G.PocketFrogCount <= before && frog)
            {
                frogRetryAfter[frog.GetInstanceID()] = Now + 12f; report.deferredFrogs++;
                RecordTactic("deferred unreachable moving frog for 12s: " + frog.name + "; still need=" + (count - G.PocketFrogCount));
            }''')
replace('    void RecordTactic(string text)', '''    IEnumerator TryCatchFrog(BugFrogNPC frog, int before)
    {
        // Only a replaceable live frog uses the bounded route. Stations/quest targets still use strict Use.
        yield return Navigate(frog, 3.1f, true, true);
        if (!frog || G.PocketFrogCount > before || !frogNavigationReached) yield break;
        float end = Now + 1.2f;
        while (Now < end && frog && G.PocketFrogCount <= before)
        {
            if (NeedsDefense()) { yield return DefendNearby(); yield break; }
            Visible(P.transform.position, frog, 3.3f, out look); hasLook = true;
            if (ReferenceEquals(P.CurrentInteractable, frog))
            {
                report.interactions++; yield return Press(Key.E);
                if (G.PocketFrogCount > before) yield break;
                yield return Wait(.2f);
            }
            else yield return null;
        }
    }
    void RecordTactic(string text)''')
(BASE/'BoundedCampaignInputDriver.cs').write_text(s,encoding='utf-8')
(BASE/'navigation.diff').write_text(''.join(difflib.unified_diff(original.splitlines(True),s.splitlines(True),fromfile='accepted/dynamic_navigation',tofile='candidate/planning_budget')),encoding='utf-8')
(BASE/'patch_manifest.json').write_text(json.dumps({'accepted_path':str(accepted),'accepted_sha256':hashlib.sha256(accepted.read_bytes()).hexdigest(),'candidate_sha256':hashlib.sha256((BASE/'BoundedCampaignInputDriver.cs').read_bytes()).hexdigest(),'candidate_normalized_source_sha256':hashlib.sha256(s.encode()).hexdigest(),'status':'STAGED_NOT_LIVE'},indent=2),encoding='utf-8')
print('Staged candidate; accepted source unchanged.')
