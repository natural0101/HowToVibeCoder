#if ENABLE_INPUT_SYSTEM
using System;
using System.Collections;
using System.IO;
using System.Net;
using System.Net.Sockets;
using HowToVibeCoder.Coop;
using HowToVibeCoder.Core;
using HowToVibeCoder.Entities;
using HowToVibeCoder.Player;
using HowToVibeCoder.Progression;
using HowToVibeCoder.UI;
using UnityEngine;

namespace HowToVibeCoder.QA
{
    public sealed partial class StandaloneCampaignAudit
    {
        private IEnumerator ReviewTeamVitals(Func<IInteractable, IEnumerator> press)
        {
            // The one player alternates roles. Its other endpoint is a
            // loopback peer, not another Steam session or a second game.
            EntryCheck(GameProfile.ReviewRequested && GameProfile.IsCampaignAudit && _onlyEntry, "opt-in");
            yield return TravelForScore(1);
            EntryCheck(GameProfile.ReviewRequested && GameProfile.IsCampaignAudit && _onlyEntry && !GameSaveSystem.PersonalSlotProtected &&
                SteamCoopTransport.Instance && !SteamCoopTransport.Instance.IsSteamAvailable && AudioListener.volume == 0, "loopback opt-in");
            _report.auditModeNote = "LAN player in each role, local UDP peers; no Steam or remote connection.";
            EntryCheck(CoopWorldSync.RunLocalLoopbackVerification(out string report), report);
            _report.entryChecks.Add(report);
            var server = new IPEndPoint(IPAddress.Loopback, LanCoopSession.GameplayPort);
            LanCoopSession Room() => Require(LanCoopSession.Instance, "room");
            GameStateManager Game() => Require(GameStateManager.Instance, "game");
            void Send(UdpClient local, IPEndPoint to, CoopPacketDto message)
            {
                EntryCheck(to != null && IPAddress.IsLoopback(to.Address) && IPAddress.IsLoopback(((IPEndPoint)local.Client.LocalEndPoint).Address), "non-local peer");
                byte[] payload = System.Text.Encoding.UTF8.GetBytes(JsonUtility.ToJson(message));
                local.Send(payload, payload.Length, to);
            }
            IPEndPoint remote = null;
            CoopPacketDto Receive(UdpClient local)
            {
                IPEndPoint from = null;
                var raw = local.Receive(ref from);
                EntryCheck(IPAddress.IsLoopback(from.Address), "not localhost");
                remote = from;
                return JsonUtility.FromJson<CoopPacketDto>(System.Text.Encoding.UTF8.GetString(raw));
            }
            IEnumerator Frames(int count)
            {
                for (int i = 0; i < count; i++) yield return null;
            }
            CoopPacketDto ack = default, first = default, deposit = default, blackout = default, repaired = default, half = default, serviced = default, exit = default, last = default, arrival = default;
            WorldSnapshotDto Snapshot(CoopPacketDto packet)
            {
                EntryCheck(packet.kind == "world" && !string.IsNullOrEmpty(packet.payload), "missing world");
                return JsonUtility.FromJson<WorldSnapshotDto>(packet.payload);
            }
            CoopPacketDto peer = new CoopPacketDto { kind = "hello", floor = 1, playerId = Room().LocalPlayerId + 1, displayName = "QA", px = 5f, py = .05f, pz = 6f, sequence = 1 };
            IEnumerator Travel(CoopRole role, UdpClient socket, IPEndPoint target, CoopPacketDto agent, int identity)
            {
                double started = Time.realtimeSinceStartupAsDouble;
                double lastFrame = started, max = 0;
                int count = 0, poses = 0;
                agent.kind = "pose"; agent.floor = 2;
                float high = float.MinValue, low = float.MaxValue;
                var cabin = Require(UnityEngine.Object.FindFirstObjectByType<CampaignLiftTransition>(), "cabin");
                while (CampaignLiftTransition.IsActive)
                {
                    if (count++ % 6 == 0)
                    {
                        agent.sequence++;
                        Send(socket, target, agent);
                        while (socket.Available > 0)
                        {
                            var packet = Receive(socket);
                            if (packet.kind == "pose" && packet.floor == 2 && packet.playerId == identity) poses++;
                        }
                    }
                    yield return null;
                    double now = Time.realtimeSinceStartupAsDouble;
                    EntryCheck(now - started < CampaignLiftTransition.ReviewTimeout, "ride timeout");
                    if (cabin && GameStateManager.Instance && Game().CurrentFloor == 2)
                    {
                        high = Mathf.Max(high, cabin.transform.position.y); low = Mathf.Min(low, cabin.transform.position.y);
                    }
                    max = Math.Max(max, now - lastFrame); lastFrame = now;
                }
                EntryCheck(poses > 20 && high - low > 4.5f && Game().CurrentFloor == 2 && Room().Role == role &&
                    Room().LocalPlayerId == identity && Room().ConnectedPlayerCount == 2, "failed ride " + role + " " + poses);
                agent.sequence += 500; Send(socket, target, agent);
                yield return Frames(9);
                EntryCheck(Room().TryGetRemoteAvatar(agent.playerId, out var avatar) && avatar.gameObject.activeInHierarchy, "missing avatar");
                _report.entryChecks.Add(FormattableString.Invariant($"{role} F2: poses {poses} frames {count} travel {lastFrame - started:F2}s max {max * 1000:F1}ms rise {high - low:F2}m"));
                RecordFloorVisit(2);
            }
            using (var socket = new UdpClient(new IPEndPoint(IPAddress.Loopback, 0)))
            {
                Room().StartHost();
                EntryCheck(Room().Role == CoopRole.Host, "no local host");
                int id = Room().LocalPlayerId;
                IEnumerator AwaitWorld(Action<CoopPacketDto> accept, Func<WorldSnapshotDto, bool> matches)
                {
                    double deadline = Time.realtimeSinceStartupAsDouble + 3;
                    while (Time.realtimeSinceStartupAsDouble < deadline)
                    {
                        while (socket.Available > 0)
                        {
                            var packet = Receive(socket);
                            EntryCheck(remote.Equals(server) && packet.playerId == id, "unexpected server");
                            if (packet.kind == "hello") ack = packet;
                            if (packet.kind == "world" && matches(Snapshot(packet))) { accept(packet); yield break; }
                        }
                        yield return null;
                    }
                    throw new TimeoutException("requested world not observed");
                }
                try
                {
                    var game = Game();
                    var worker = Require(VibeCoderManager.Instance.SpawnNextCoder(), "worker");
                    worker.SeatAtWorkstation(new Vector3(-3, 0, 8), Quaternion.identity, distracted: true);
                    game.Cash = 901;
                    game.RestoreWifiBait(true, 35, game.ActiveBaitPosition, WifiBaitOrigin.Desk, 0);
                    Send(socket, server, peer);
                    yield return AwaitWorld(p => first = p, s => s.wifiActive && s.cash == 901 && s.coders.Exists(c => c.netId == worker.NetId && c.distracted));
                    EntryCheck(ack.boolArg && Room().ConnectedPlayerCount == 2, "hello");
                    var note = new CoopPacketDto { kind = "remind", playerId = peer.playerId, floor = 1, intArg = worker.NetId };
                    Send(socket, server, note); yield return Frames(5);
                    EntryCheck(game.Cash == 901 && worker.IsSlacking, "remote reminder");
                    peer.kind = "pose"; peer.px = -3; peer.sequence++;
                    Send(socket, server, peer); yield return Frames(13);
                    Send(socket, server, note); Send(socket, server, note);
                    yield return AwaitWorld(p => deposit = p, s => s.cash == 916 && s.coders.Exists(c => c.netId == worker.NetId && !c.distracted));
                    EntryCheck(!worker.IsSlacking && game.Cash == 916, "repeat credit");
                    AimPlayerAt(PlayerFPSController.Instance, new(-3, .05f, 2), new(-3, 1.3f, 6));
                    yield return WaitSeconds(.31f);
                    yield return CaptureFrame("room_host.png", GameScreen.Playing);
                    game.SeatedCodersCount = 1;
                    game.TechDebt = 100; game.ProdStability = 0;
                    yield return WaitSeconds(1.62f);
                    yield return AwaitWorld(p => blackout = p, s => s.seated == 1 && s.cash == 916);
                    EntryCheck(game.InOutage, "host debt");
                    yield return CaptureFrame("room_host_trip.png", GameScreen.Playing);
                    peer.sequence++; Send(socket, server, peer);
                    var rack = GameObject.Find("WestLineRack").GetComponent<InteractableStation>();
                    var center = rack.GetComponent<BoxCollider>().bounds.center;
                    var point = rack.transform.position + rack.transform.forward * 2.15f;
                    var repair = new CoopPacketDto
                    {
                        kind = "p1_repair",
                        floor = 1,
                        playerId = peer.playerId,
                        sequence = Snapshot(blackout).sequence,
                        intArg = (int)StationKind.ServerRack,
                        px = center.x,
                        py = center.y,
                        pz = center.z
                    };
                    Send(socket, server, repair); yield return Frames(6);
                    EntryCheck(game.InOutage, "remote repair accepted");
                    peer.px = point.x; peer.py = .08f; peer.pz = point.z;
                    for (int i = 0; i < 6; ++i) { peer.sequence++; Send(socket, server, peer); yield return Frames(5); }
                    yield return AwaitWorld(p => blackout = p, s => s.vitals.present && s.vitals.techDebt == 100);
                    repair.sequence = Snapshot(blackout).sequence;
                    Send(socket, server, repair); Send(socket, server, repair);
                    yield return AwaitWorld(p => repaired = p, s => s.vitals.techDebt >= 55 && s.vitals.techDebt < 56);
                    EntryCheck(game.TechDebt >= 55 && !game.InOutage, "missed fix");
                    var clean = repair; clean.kind = "rack_service";
                    Send(socket, server, clean); yield return Frames(5);
                    EntryCheck(game.TechDebt >= 55, "pre-fix service");
                    clean.sequence = Snapshot(repaired).sequence;
                    Send(socket, server, clean); Send(socket, server, clean);
                    yield return AwaitWorld(p => serviced = p, s => s.vitals.techDebt >= 25 && s.vitals.techDebt < 26);
                    EntryCheck(game.TechDebt >= 25, "double clean");
                    _report.entryChecks.Add("Host accepted one adjacent repair and service. Refused remote, duplicate and stale.");
                    peer.sequence++; Send(socket, server, peer);
                    StageEncounter(1, 1);
                    var boss = ElevatorBossController.Instance;
                    var state = boss.CaptureState();
                    state.Phase = 2; state.Hp = state.MaxHp * .49f; state.ShieldHp = 0;
                    boss.RestoreState(state);
                    yield return AwaitWorld(p => exit = p, s => s.bossPhase == 2 && Mathf.Abs(s.bossHp - state.Hp) < .1f);
                    _report.entryChecks.Add(FormattableString.Invariant($"Host phase{boss.Phase} hp {boss.Hp}/{boss.MaxHp} s={boss.ShieldHp}/{boss.MaxShieldHp} window={boss.CabinEscapeWindowOpen} cue={boss.ShowCabinEscapeCue}"));
                    EntryCheck(boss.CabinEscapeWindowOpen, "host exit");
                    yield return CaptureFrame("room_host_exit.png", GameScreen.Playing);
                    StageEncounter(1, 3);
                    yield return AwaitWorld(p => last = p, s => s.bossPhase == 3 && s.bossShield > 0);
                    EntryCheck(boss.CabinEscapeWindowOpen, "host final window");
                    boss.ShieldHp = boss.MaxShieldHp * .5f;
                    yield return AwaitWorld(p => half = p, s => Mathf.Abs(s.bossShield - s.vitals.maxShieldHp * .5f) < .1f);
                    yield return Frames(4);
                    float track = GameObject.Find("ShieldLive").GetComponent<RectTransform>().sizeDelta.x;
                    EntryCheck(Mathf.Abs(track - 410f) < .01f, "host half bar");
                    _report.entryChecks.Add($"Host half {boss.ShieldHp}/{boss.MaxShieldHp}, bar {track}/820");
                    yield return CaptureFrame("room_host_half.png", GameScreen.Playing);
                    state = boss.CaptureState(); state.State = ElevatorBossState.Defeated; state.Hp = state.ShieldHp = 0;
                    boss.RestoreState(state);
                    game.BossDefeated = game.IsFloor2Unlocked = true;
                    game.Verdict = AgentVerdict.Contained;
                    game.SetScreen(GameScreen.Playing);
                    EntryCheck(CampaignLiftTransition.TryBegin(2), "host boarding");
                    yield return Travel(CoopRole.Host, socket, server, peer, id);
                    yield return AwaitWorld(p => arrival = p, s => s.arrivedFrom == 1 && s.sceneName == "Floor2_HR");
                    yield return CaptureFrame("room_host_ride.png", GameScreen.Playing);
                }
                finally { Room().ShutdownSession(); }
            }
            int old = Game().gameObject.scene.handle;
            Game().StartNewShift(true);
            yield return WaitForEntryScene(old);
            EntryCheck(Room().Role == CoopRole.Offline && !GameSaveSystem.PersonalSlotProtected, "room survived restart");
            var user = Game();
            user.MetVeronika = true; user.IssueStarterNet(); user.AdvanceOnboarding(OnboardingStep.Done);
            EntryCheck(GameSaveSystem.SaveNow() && GameSaveSystem.SaveNow(), "QA checkpoint");
            string checkpoint = Path.Combine(GameProfile.DataPath, "htvc_floor1_save.json");
            var bytes = File.ReadAllBytes(checkpoint);
            var backup = File.ReadAllBytes(checkpoint + ".bak");
            using (var socket = new UdpClient(server))
            {
                try
                {
                    Room().JoinHost("127.0.0.1");
                    yield return Frames(3);
                    EntryCheck(socket.Available > 0 && Receive(socket).kind == "hello", "guest hello");
                    var target = remote;
                    int id = Room().LocalPlayerId;
                    var legacy = first;
                    legacy.payload = legacy.payload.Replace("\"vitals\":", "\"legacy_unused\":");
                    Send(socket, target, ack); Send(socket, target, legacy);
                    yield return Frames(7);
                    EntryCheck(Room().Role == CoopRole.Guest && !GameSaveSystem.CanTravelToFloor(2, out _) && user.FreeWifiBaitActive && user.Cash == 901, "guest initial");
                    EntryCheck(!CoopWorldSync.MirrorsVitals && !user.InOutage && user.TechDebt > 0, "legacy host");
                    var bad = Snapshot(deposit); bad.vitals.prodStability = 100.1f;
                    bad.cash = 4444;
                    var broken = deposit; broken.payload = JsonUtility.ToJson(bad);
                    Send(socket, target, broken); yield return Frames(3);
                    EntryCheck(user.Cash == 901 && !CoopWorldSync.MirrorsVitals, "invalid stability accepted");
                    var coder = Require(Array.Find(UnityEngine.Object.FindObjectsByType<VibeCoderNPC>(FindObjectsSortMode.None),
                        c => c.State == CoderAIState.SeatedAtDesk && c.IsSlacking), "guest replica");
                    var foot = new Vector3(-3, .05f, 2);
                    AimPlayerAt(PlayerFPSController.Instance, foot, new(-3, 1.3f, 6));
                    coder.Interact(user.gameObject);
                    yield return Frames(4);
                    bool found = false;
                    while (socket.Available > 0)
                    {
                        var packet = Receive(socket);
                        if (packet.kind == "remind" && packet.intArg == coder.NetId) found = true;
                    }
                    EntryCheck(found && user.Cash == 901 && coder.IsSlacking, "unauthorised guest credit");
                    Send(socket, target, deposit); yield return Frames(5);
                    EntryCheck(!coder.IsSlacking && user.Cash == 916, "guest missing confirmed credit");
                    EntryCheck(CoopWorldSync.MirrorsVitals && user.TechDebt == Snapshot(deposit).vitals.techDebt, "guest debt drift");
                    var inventory = WeaponProgressionState.EnsureInstance();
                    var disk = ConsumableId.BackupFloppy1998;
                    EntryCheck(inventory.AddConsumable(disk, 1), "backup fixture");
                    var kept = inventory.GetConsumableCount(disk);
                    EntryCheck(!inventory.UseConsumable(disk) && inventory.GetConsumableCount(disk) == kept &&
                        user.TechDebt == Snapshot(deposit).vitals.techDebt, "guest spent disk");
                    Send(socket, target, blackout); yield return WaitSeconds(1.66f);
                    EntryCheck(user.InOutage && user.TechDebt == 100f && user.ProdStability == 0f, "guest P1");
                    EntryCheck(user.SeatedCodersCount == 1 && user.Cash == 916, "missing seated");
                    _report.entryChecks.Add(FormattableString.Invariant($"Host P1 debt=100; guest after world debt={user.TechDebt:F2} outage={user.InOutage}"));
                    yield return CaptureFrame("room_guest_trip.png", GameScreen.Playing);
                    var rack = GameObject.Find("WestLineRack").GetComponent<InteractableStation>();
                    var feet = rack.transform.position + rack.transform.forward * 2.15f; feet.y = .08f;
                    AimPlayerAt(PlayerFPSController.Instance, feet, rack.transform.position + Vector3.up * 1.17f);
                    yield return Frames(10);
                    yield return press(rack); yield return Frames(4);
                    bool Sent(string kind, CoopPacketDto before)
                    {
                        bool found = false;
                        while (socket.Available > 0)
                        {
                            var packet = Receive(socket);
                            if (packet.kind == kind && packet.sequence == Snapshot(before).sequence && packet.intArg == (int)StationKind.ServerRack) found = true;
                        }
                        return found;
                    }
                    EntryCheck(Sent("p1_repair", blackout) && user.InOutage, "guest P1 request");
                    Send(socket, target, repaired); yield return Frames(6);
                    EntryCheck(user.TechDebt == Snapshot(repaired).vitals.techDebt && !user.InOutage, "guest fix");
                    yield return press(rack); yield return Frames(4);
                    EntryCheck(Sent("rack_service", repaired) && user.TechDebt >= 55, "guest service request");
                    Send(socket, target, serviced); yield return Frames(5);
                    Send(socket, target, blackout); yield return Frames(6);
                    EntryCheck(user.TechDebt == Snapshot(serviced).vitals.techDebt && user.ProdStability == Snapshot(serviced).vitals.prodStability && !user.InOutage, "stale outage");
                    yield return WaitSeconds(1.19f);
                    EntryCheck(!GameUIManager.Instance.BannerPending("Столы больше не приносят денег. Выплаты за поимку упали вдвое.\nНужен хотфикс на серверной стойке или в баг-трекере."), "stale banner");
                    yield return CaptureFrame("room_guest_service.png", GameScreen.Playing);
                    _report.entryChecks.Add("Guest received legacy snapshot. Bad stability, stale P1 refused. Two E requests acknowledged, debt 100 to 55 to 25.");
                    AimPlayerAt(PlayerFPSController.Instance, new(.73f, .08f, -18.48f), new(0, 1.51f, -10));
                    var boss = ElevatorBossController.Instance;
                    bad = Snapshot(exit); bad.vitals.maxHp = 1; bad.cash = 7777;
                    broken = exit; broken.payload = JsonUtility.ToJson(bad); Send(socket, target, broken); yield return Frames(4);
                    EntryCheck(user.Cash != 7777 && !boss.IsInCombat, "invalid boss accepted");
                    bad = Snapshot(exit); bad.vitals.techDebt = -1; bad.cash = 7777;
                    broken.payload = JsonUtility.ToJson(bad); Send(socket, target, broken); yield return Frames(3);
                    EntryCheck(user.Cash != 7777 && !boss.IsInCombat, "negative debt accepted");
                    Send(socket, target, exit); yield return Frames(6);
                    var open = Snapshot(exit);
                    _report.entryChecks.Add(FormattableString.Invariant($"Guest received host phase{open.bossPhase} hp {open.bossHp} as {boss.Phase} {boss.State} {boss.Hp}/{boss.MaxHp} s={boss.ShieldHp}/{boss.MaxShieldHp} window={boss.CabinEscapeWindowOpen} cue={boss.ShowCabinEscapeCue}"));
                    EntryCheck(boss.MaxHp == open.vitals.maxHp && boss.MaxShieldHp == open.vitals.maxShieldHp &&
                        Mathf.Abs(boss.Hp / boss.MaxHp - .49f) < .00001f && boss.CabinEscapeWindowOpen && !user.InOutage, "exit mismatch");
                    EntryCheck(boss.Phase == 2 && Mathf.Abs(open.bossHp - boss.Hp) < .1f && boss.IsInCombat && boss.ShieldHp == 0 && !boss.ShowCabinEscapeCue, "guest host-only prompt");
                    yield return CaptureFrame("room_guest_exit.png", GameScreen.Playing);
                    bad = Snapshot(last); bad.vitals.maxShieldHp = 320; bad.cash = 7777;
                    broken = last; broken.payload = JsonUtility.ToJson(bad); Send(socket, target, broken); yield return Frames(4);
                    EntryCheck(user.Cash != 7777 && boss.Phase == 2 && boss.ShieldHp == 0, "invalid shield accepted");
                    Send(socket, target, last); yield return Frames(6);
                    _report.entryChecks.Add(FormattableString.Invariant($"Guest phase{boss.Phase} {boss.State} {boss.Hp}/{boss.MaxHp} s={boss.ShieldHp}/{boss.MaxShieldHp} window={boss.CabinEscapeWindowOpen}"));
                    EntryCheck(boss.Phase == 3 && boss.CabinEscapeWindowOpen && boss.ShieldHp > 0 && boss.ShieldHp == boss.MaxShieldHp && boss.MaxShieldHp == Snapshot(last).vitals.maxShieldHp, "guest shield");
                    yield return CaptureFrame("room_guest_shield.png", GameScreen.Playing);
                    Send(socket, target, half); yield return Frames(6);
                    float track = GameObject.Find("ShieldLive").GetComponent<RectTransform>().sizeDelta.x;
                    EntryCheck(Mathf.Abs(track - 410f) < .01f, "guest half bar");
                    _report.entryChecks.Add($"Guest half {boss.ShieldHp}/{boss.MaxShieldHp}, bar {track}/820");
                    yield return CaptureFrame("room_guest_half.png", GameScreen.Playing);
                    Send(socket, target, arrival); yield return Frames(4);
                    EntryCheck(CampaignLiftTransition.IsActive, "guest lift");
                    yield return Travel(CoopRole.Guest, socket, target, ack, id);
                    var update = Snapshot(arrival); update.sequence++; update.cash = 1579;
                    arrival.payload = JsonUtility.ToJson(update);
                    Send(socket, target, arrival);
                    yield return Frames(7);
                    EntryCheck(Game().Cash == 1579 && CoopWorldSync.MirrorsVitals && Game().TechDebt == update.vitals.techDebt && GameSaveSystem.PersonalSlotProtected, "guest crossed");
                    EntryCheck(System.Linq.Enumerable.SequenceEqual(bytes, File.ReadAllBytes(checkpoint)) &&
                        System.Linq.Enumerable.SequenceEqual(backup, File.ReadAllBytes(checkpoint + ".bak")), "QA checkpoint changed");
                    yield return CaptureFrame("room_guest_ride.png", GameScreen.Playing);
                    _report.entryChecks.Add("World Wi-Fi, host-owned desk +15, phases 2 and 3, guest checkpoint unchanged");
                    _report.entryChecks.Add("Rejected invalid health, shield, debt and stability before wallet mutation. Kept guest backup disk.");
                }
                finally { Room().ShutdownSession(); }
            }
        }
    }
}
#endif
