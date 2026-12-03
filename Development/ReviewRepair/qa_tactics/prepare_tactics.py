from pathlib import Path
import shutil,difflib
stage=Path(__file__).parent
base=stage.parent/'qa'
s=(base/'FullCampaignInputDriver.cs').read_text(encoding='utf-8-sig');before=s
def change(old,new):
    global s
    if s.count(old)!=1:raise RuntimeError('Expected unique block '+old[:100])
    s=s.replace(old,new)
change('public int frames, replans, shots, fireFrames, interactions, unexpectedDisplacements, pauseCount, initialPlayCallbacks;',
       'public int frames, replans, shots, fireFrames, interactions, unexpectedDisplacements, pauseCount, initialPlayCallbacks, defensiveShots, coffeeRefills, baitUses;')
change('public List<string> errors = new(), screenshots = new(), banners = new(), cashAwards = new();',
       'public List<string> errors = new(), screenshots = new(), banners = new(), cashAwards = new(), tactics = new();')
change('bool suspended, injectedFire;','bool suspended, injectedFire;\n    bool economyDefense, handlingDefense;\n    VibeCoderNPC[] fieldCoders = Array.Empty<VibeCoderNPC>();\n    float nextThreatScan;')
change('void Fired(WeaponType weapon, Vector3 origin, Vector3 direction) { report.shots++; }',
       'void Fired(WeaponType weapon, Vector3 origin, Vector3 direction) { report.shots++; if (handlingDefense) report.defensiveShots++; }')
change('if (P.Health < 63 && G.CoffeeCharges > 0 && Now > nextCoffee)',
       'if (P.Health < (economyDefense ? 79 : 68) && G.CoffeeCharges > 0 && Now > nextCoffee)')
change('if (fire && W && W.UziAmmo == 0 && !W.IsReloading)',
       'if (fire && W && W.EquippedWeapon == WeaponType.MicroUzi && W.UziAmmo == 0 && !W.IsReloading)')
change('''            if (Vector3.Distance(P.transform.position, destination) < .4f) { movement = Vector3.zero; yield break; }
            report.replans++;''','''            if (Vector3.Distance(P.transform.position, destination) < .4f) { movement = Vector3.zero; yield break; }
            if (NeedsDefense()) yield return DefendNearby();
            report.replans++;''')
change('''                if (Now - routeStart > 3) break;
                yield return WalkPoint(waypoint);''','''                if (Now - routeStart > 3) break;
                if (NeedsDefense()) { yield return DefendNearby(); break; } // Replan after any defensive movement.
                yield return WalkPoint(waypoint);''')
change('''            if (!target) yield break;
            if (Visible(P.transform.position, target, reach, out _, interaction))''','''            if (!target) yield break;
            if (NeedsDefense()) yield return DefendNearby();
            if (Visible(P.transform.position, target, reach, out _, interaction))''')
change('''                if (Now - routeStart > 3) break; // Refresh moving targets and live obstacles.
                yield return WalkPoint(waypoint);''','''                if (Now - routeStart > 3) break; // Refresh moving targets and live obstacles.
                if (NeedsDefense()) { yield return DefendNearby(); break; }
                yield return WalkPoint(waypoint);''')
change('''            { Visible(P.transform.position, target, 3.3f, out look); hasLook = true; yield return null; }''','''            {
                if (NeedsDefense()) { yield return DefendNearby(); break; }
                Visible(P.transform.position, target, 3.3f, out look); hasLook = true; yield return null;
            }''')
change('''            if (Now > end) throw new TimeoutException("Catch live frogs");
            var frog''','''            if (Now > end) throw new TimeoutException("Catch live frogs");
            if (economyDefense) yield return FieldSupplies();
            if (NeedsDefense()) yield return DefendNearby();
            var frog''')
change('''.OrderBy(f => (f.transform.position - P.transform.position).sqrMagnitude).FirstOrDefault();''','''.OrderBy(f => FrogRouteCost(f)).FirstOrDefault();''')
change('''        int before = G.Cash;
        yield return Click("Purchase");''','''        int before = G.Cash;
        RecordTactic("purchase item=" + index + " cash=" + before + " hp=" + P.Health);
        yield return Click("Purchase");''')
old='''        yield return Use(VeronikaBoothController.Instance, () => G.MetVeronika);
        while (!G.HasWeapon(WeaponType.CaptureNet))
        { yield return CatchBatch(3); yield return Use(S1(StationKind.BugTerminal)); if (G.Cash >= 15) yield return BuyWeapon(0); }
        yield return Equip(WeaponType.CaptureNet);
        int required = GameStateManager.WeaponCatalog[2].Price + GameStateManager.WeaponCatalog[3].Price + GameStateManager.ElevatorKeycardDef.Price;
        while (G.Cash < required)
        { yield return CatchBatch(3); yield return Use(S1(StationKind.BugTerminal)); }
        yield return BuyWeapon(2); yield return BuyWeapon(3); yield return BuyWeapon(GameStateManager.WeaponCatalog.Length);
        if (!G.NorthUnlocked) throw new InvalidOperationException("Earned loadout did not open northern gate");'''
new='''        economyDefense = true;
        yield return Use(VeronikaBoothController.Instance, () => G.MetVeronika);
        yield return RefillFieldCoffee();
        while (!G.HasWeapon(WeaponType.CaptureNet))
        {
            yield return CatchBatch(3); yield return Use(S1(StationKind.BugTerminal));
            if (G.Cash >= G.GetEffectivePrice(GameStateManager.WeaponCatalog[0])) yield return BuyWeapon(0);
        }
        // The real bait desk opens with the net and draws ordinary hostile staff away from reception.
        yield return Use(S1(StationKind.MacBookBaitDesk));
        report.baitUses++; RecordTactic("activated MacBook desk; bait stock=" + G.BaitStock);
        while (!G.NorthUnlocked || !G.HasWeapon(WeaponType.MicroUzi))
        {
            yield return FieldSupplies();
            if (!G.HasSolderingIron && G.Cash >= G.GetEffectivePrice(GameStateManager.WeaponCatalog[2]))
            { yield return BuyWeapon(2); yield return Equip(WeaponType.SolderingIron); }
            if (!G.HasWeapon(WeaponType.MicroUzi) && G.Cash >= G.GetEffectivePrice(GameStateManager.WeaponCatalog[3]))
                yield return BuyWeapon(3);
            if (G.HasSolderingIron && G.HasWeapon(WeaponType.MicroUzi) && !G.HasElevatorKeycard && G.Cash >= GameStateManager.ElevatorKeycardDef.Price)
                yield return BuyWeapon(GameStateManager.WeaponCatalog.Length);
            if (G.NorthUnlocked && G.HasWeapon(WeaponType.MicroUzi)) break;
            yield return CatchBatch(3); yield return Use(S1(StationKind.BugTerminal));
        }
        yield return RefillFieldCoffee();
        economyDefense = false;
        if (!G.NorthUnlocked) throw new InvalidOperationException("Earned loadout did not open northern gate");'''
change(old,new)
marker='''    IEnumerator BuyWeapon(int index)'''
methods='''    void RecordTactic(string text)
    {
        if (report.tactics.Count < 300) report.tactics.Add((Now - begin).ToString("F2", CultureInfo.InvariantCulture) + ": " + text);
    }
    VibeCoderNPC[] FieldCoders()
    {
        if (Now >= nextThreatScan) { fieldCoders = All<VibeCoderNPC>(); nextThreatScan = Now + .25f; }
        return fieldCoders;
    }
    VibeCoderNPC NearbyThreat()
    {
        if (!economyDefense || !WorldInputAllowed || G.CurrentFloor != 1) return null;
        return FieldCoders().Where(n => n && n.isActiveAndEnabled && n.State == CoderAIState.Combat && n.Health > 0 &&
                Vector3.Distance(n.transform.position, P.transform.position) < 14 && Visible(P.transform.position, n, 16, out _, false))
            .OrderBy(n => (n.transform.position - P.transform.position).sqrMagnitude).FirstOrDefault();
    }
    bool NeedsDefense() => !handlingDefense && NearbyThreat();
    float FrogRouteCost(BugFrogNPC frog)
    {
        float score = (frog.transform.position - P.transform.position).sqrMagnitude;
        if (!economyDefense) return score;
        foreach (var npc in FieldCoders())
        {
            if (!npc || !npc.isActiveAndEnabled || npc.State != CoderAIState.Combat) continue;
            float distance = Vector3.Distance(npc.transform.position, frog.transform.position);
            if (distance < 7) score += (7 - distance) * 30;
        }
        return score;
    }
    IEnumerator RefillFieldCoffee()
    {
        fire = false; movement = Vector3.zero;
        yield return Use(S1(StationKind.CoffeeMachine));
        yield return Until(() => G.CoffeeCharges == G.MaxCoffeeCharges, 3, "Coffee station did not refill real charges");
        report.coffeeRefills++; RecordTactic("coffee station refill hp=" + P.Health + " charges=" + G.CoffeeCharges);
    }
    IEnumerator FieldSupplies()
    {
        // Visit while there is still reserve HP, rather than starting a long coffee trip on the final hit.
        if (P.Health < 86 || G.CoffeeCharges < 2) yield return RefillFieldCoffee();
        if (G.HasWeapon(WeaponType.CaptureNet) && (!G.FreeWifiBaitActive || G.FreeWifiBaitTimer < 8))
        {
            if (G.BaitStock > 0)
            {
                int before = G.BaitStock;
                yield return Press(Key.G);
                yield return Until(() => G.BaitStock < before && G.FreeWifiBaitActive, 2, "Real G bait deployment");
                report.baitUses++; RecordTactic("deployed real G bait; stock=" + G.BaitStock);
            }
            else
            {
                yield return Use(S1(StationKind.MacBookBaitDesk));
                yield return Until(() => G.BaitStock >= 2 && G.FreeWifiBaitActive, 2, "MacBook bait refill");
                report.baitUses++; RecordTactic("MacBook bait resupply");
            }
        }
    }
    IEnumerator DefendNearby()
    {
        handlingDefense = true;
        bool priorCombat = combat; float end = Now + 45;
        try
        {
            // Legitimate G control can de-escalate ordinary staff; enforcers remain a combat problem.
            var first = NearbyThreat();
            if (first && !first.IsEnforcer && !first.IsGuru && !G.FreeWifiBaitActive && G.BaitStock > 0)
            {
                int stock = G.BaitStock; yield return Press(Key.G); yield return Wait(.18f);
                if (G.BaitStock < stock) { report.baitUses++; RecordTactic("bait interrupted incoming staff attack"); }
            }
            while (Now < end)
            {
                var target = NearbyThreat(); if (!target) yield break;
                float distance = Vector3.Distance(P.transform.position, target.transform.position);
                var weapon = G.HasWeapon(WeaponType.MicroUzi) && (target.IsEnforcer || target.IsGuru || distance > 7)
                    ? WeaponType.MicroUzi : G.HasSolderingIron ? WeaponType.SolderingIron : WeaponType.Belt;
                if (W.EquippedWeapon != weapon) yield return Equip(weapon);
                RecordTactic("defend against " + target.name + " with " + weapon + " hp=" + P.Health);
                float reach = weapon == WeaponType.MicroUzi ? 16f : 3.15f;
                if (!Visible(P.transform.position, target, reach, out _, false)) yield return Navigate(target, reach - .2f, false);
                float targetEnd = Mathf.Min(end, Now + 12), nextAttack = 0;
                while (Now < targetEnd && target && target.isActiveAndEnabled && target.State == CoderAIState.Combat && target.Health > 0)
                {
                    if (!Visible(P.transform.position, target, reach, out look, false)) { fire = false; break; }
                    hasLook = true;
                    var to = target.transform.position - P.transform.position; to.y = 0;
                    var side = Vector3.Cross(Vector3.up, to.normalized) * Mathf.Sin(Now * 2.4f);
                    // Physical strafing through keyboard input, only when the capsule has room and floor support.
                    var candidate = P.transform.position + side * .65f;
                    movement = side.sqrMagnitude > .05f && Edge(P.transform.position, candidate) && Clear(candidate) ? side : Vector3.zero;
                    bool aimed = Vector3.Angle(P.PlayerCamera.transform.forward, look - P.PlayerCamera.transform.position) < 8;
                    if (weapon == WeaponType.MicroUzi) fire = aimed;
                    else { fire = aimed && Now >= nextAttack; if (fire) nextAttack = Now + .55f; }
                    if (fire) report.fireFrames++;
                    yield return null;
                }
                fire = false; movement = Vector3.zero; yield return null;
            }
            throw new TimeoutException("Staff defense did not clear a physical route within 45 seconds");
        }
        finally { handlingDefense = false; fire = false; combat = priorCombat; movement = Vector3.zero; }
    }
'''
change(marker,methods+marker)
(stage/'FullCampaignInputDriver.cs').write_text(s,encoding='utf-8')
(stage/'FullCampaignInputDriver.diff').write_text(''.join(difflib.unified_diff(before.splitlines(True),s.splitlines(True),fromfile='qa/current/FullCampaignInputDriver.cs',tofile='qa_tactics/FullCampaignInputDriver.cs')),encoding='utf-8')
for name in ['prepare_input_run.py','analyze_input_run.py']:
    shutil.copyfile(base/name,stage/name)
compile_dir=stage/'compile';compile_dir.mkdir(exist_ok=True)
shutil.copyfile(base/'compile/compile_staged.py',compile_dir/'compile_staged.py')
shutil.copyfile(stage/'FullCampaignInputDriver.cs',compile_dir/'FullCampaignInputDriver.cs')
print('Staged tactical external driver. No live/runtime/scene writes.')
