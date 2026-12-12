#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading.Tasks;
using HowToVibeCoder.Coop;
using HowToVibeCoder.Core;
using HowToVibeCoder.Entities;
using HowToVibeCoder.Floor3;
using HowToVibeCoder.Floor4;
using HowToVibeCoder.Player;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace HowToVibeCoder.Editor
{
    // One editor, one loopback peer. Replay the host's actual world packets in a new guest shift.
    public static class LanLiftRegressionValidator
    {
        private static GameStateManager Game => GameStateManager.Instance;
        private static LanCoopSession Room => LanCoopSession.Instance;
        private static readonly IPEndPoint Endpoint = new IPEndPoint(IPAddress.Loopback, LanCoopSession.GameplayPort);
        private static int checks;
        private static void Check(bool success, string label)
        {
            if (!success) throw new InvalidOperationException(label);
            checks++;
            Debug.Log("[LanLift] " + label);
        }

        private static void Send(UdpClient peer, IPEndPoint to, CoopPacketDto packet)
        {
            var bytes = Encoding.UTF8.GetBytes(JsonUtility.ToJson(packet));
            peer.Send(bytes, bytes.Length, to);
        }

        private static CoopPacketDto Receive(UdpClient peer, string kind, int floor, out IPEndPoint from)
        {
            from = null;
            while (peer.Available > 0)
            {
                var packet = JsonUtility.FromJson<CoopPacketDto>(Encoding.UTF8.GetString(peer.Receive(ref from)));
                if (packet.kind == kind && packet.floor == floor) return packet;
            }
            throw new InvalidOperationException($"Missing {kind} for F{floor} on loopback");
        }

        private static async Task FinishRide(ReviewPlaySession loop, CoopRole role, int id,
            UdpClient peer, IPEndPoint target, CoopPacketDto partner)
        {
            partner.kind = "pose";
            partner.floor = 2;
            int poses = 0;
            int frames = 0;
            float low = float.MaxValue, high = float.MinValue;
            var lift = UnityEngine.Object.FindFirstObjectByType<CampaignLiftTransition>();
            while (CampaignLiftTransition.IsActive && frames < CampaignLiftTransition.ReviewTimeout / Time.captureDeltaTime)
            {
                if (frames++ % 10 == 0)
                {
                    partner.sequence++;
                    Send(peer, target, partner);
                    while (peer.Available > 0)
                    {
                        IPEndPoint from = null;
                        var packet = JsonUtility.FromJson<CoopPacketDto>(Encoding.UTF8.GetString(peer.Receive(ref from)));
                        if (packet.kind == "pose" && packet.floor == 2 && packet.playerId == id) poses++;
                    }
                }
                await loop.Frames(1);
                if (lift && Game && Game.CurrentFloor == 2)
                {
                    low = Mathf.Min(low, lift.transform.position.y);
                    high = Mathf.Max(high, lift.transform.position.y);
                }
            }
            Check(poses > 20, role + " sends live poses throughout the long ride");
            Check(high - low > 4.5f && frames * Time.captureDeltaTime >= CampaignLiftTransition.RideSeconds - .4f,
                role + " physically ascends for the full travel interval");
            Check(!CampaignLiftTransition.IsActive && Game.CurrentFloor == 2 && Game.CurrentScreen == GameScreen.Playing,
                role + " lift reaches F2");
            Check(Room && Room.LocalPlayerId == id && Room.Role == role &&
                Room.gameObject.scene == Game.gameObject.scene && Room.ConnectedPlayerCount == 2,
                role + " keeps identity and both room slots on the new floor");
        }

        private static async Task Exercise(ReviewPlaySession loop)
        {
            Game.StartNewShift(true);
            await loop.Frames(5);
            CoopPacketDto hello, first, second;
            using (var peer = new UdpClient(new IPEndPoint(IPAddress.Loopback, 0)))
            {
                Room.StartHost();
                int hostId = Room.LocalPlayerId;
                Check(Room.Role == CoopRole.Host, "Host opens the local room");
                var partner = new CoopPacketDto { kind = "hello", floor = 1, playerId = hostId + 1,
                    sequence = 1, displayName = "Guest", px = -3f, pz = 6f };
                var worker = VibeCoderManager.Instance.SpawnNextCoder();
                worker.SeatAtWorkstation(new Vector3(-3f, 0, 8f), Quaternion.identity, distracted: true);
                partner.px = 5f;
                Send(peer, Endpoint, partner);
                await loop.Frames(6);
                hello = Receive(peer, "hello", 1, out _);
                first = Receive(peer, "world", 1, out _);
                Check(hello.boolArg && first.playerId == hostId && Room.ConnectedPlayerCount == 2, "Host sends a real F1 snapshot");

                var message = new CoopPacketDto { kind = "remind", playerId = partner.playerId,
                    floor = 1, intArg = worker.NetId };
                int cash = Game.Cash;
                Send(peer, Endpoint, message);
                await loop.Frames(4);
                Check(worker.IsSlacking && Game.Cash == cash, "Distant peer cannot claim a desk reward");
                partner.px = -3f;
                partner.kind = "pose";
                partner.sequence++;
                Send(peer, Endpoint, partner);
                await loop.Frames(12);
                Send(peer, Endpoint, message);
                Send(peer, Endpoint, message);
                await loop.Frames(4);
                Check(!worker.IsSlacking && Game.Cash == cash + 15, "Nearby peer earns the shared reward exactly once");

                // Fixture: only the signed departure is supplied. The entire lift runs normally.
                Game.BossDefeated = Game.IsFloor2Unlocked = true;
                Game.Verdict = AgentVerdict.Contained;
                Check(CampaignLiftTransition.TryBegin(2), "Signed host can board");
                await FinishRide(loop, CoopRole.Host, hostId, peer, Endpoint, partner);
                partner.kind = "pose"; partner.floor = 2; partner.sequence += 300;
                Send(peer, Endpoint, partner);
                await loop.Frames(6);
                Check(Room.TryGetRemoteAvatar(partner.playerId, out var avatar) && avatar.gameObject.activeInHierarchy,
                    "Guest avatar returns after a matching-floor pose");
                second = Receive(peer, "world", 2, out _);
                var snapshot = JsonUtility.FromJson<WorldSnapshotDto>(second.payload);
                Check(second.playerId == hostId && snapshot.arrivedFrom == 1 && snapshot.sceneName == "Floor2_HR",
                    "Same host and socket announce the actual signed transition");
                Room.ShutdownSession();
            }

            Game.StartNewShift(true);
            await loop.Frames(10);
            Check(Game.CurrentFloor == 1 && Room.Role == CoopRole.Offline, "Ordinary restart does not retain the old room");
            string save = SaveLoadRegressionValidator.CheckpointPath;
            byte[] primary = File.ReadAllBytes(save), backup = File.ReadAllBytes(save + ".bak");
            using (var host = new UdpClient(Endpoint))
            {
                Room.JoinHost("127.0.0.1");
                int guestId = Room.LocalPlayerId;
                Receive(host, "hello", 1, out var guest);
                Send(host, guest, hello);
                Send(host, guest, first);
                await loop.Frames(5);
                Check(Room.Role == CoopRole.Guest && !GameSaveSystem.CanTravelToFloor(2, out _), "Guest cannot start a separate ride");
                var replica = UnityEngine.Object.FindObjectsByType<VibeCoderNPC>(FindObjectsSortMode.None)
                    .Single(n => n.State == CoderAIState.SeatedAtDesk);
                int initialCash = Game.Cash;
                Check(replica.IsSlacking && replica.CanInteract(), "Guest sees the host's distracted worker");
                replica.Interact(Game.gameObject);
                await loop.Frames(2);
                var reminder = Receive(host, "remind", 1, out _);
                Check(reminder.intArg == replica.NetId && replica.IsSlacking && Game.Cash == initialCash,
                    "Guest requests a reminder but cannot issue cash locally");
                var invalid = second;
                var stale = JsonUtility.FromJson<WorldSnapshotDto>(second.payload);
                stale.arrivedFrom = 0;
                invalid.payload = JsonUtility.ToJson(stale);
                Send(host, guest, invalid);
                await loop.Frames(3);
                Check(!CampaignLiftTransition.IsActive && Game.CurrentFloor == 1, "Unrelated scene packet does not move a guest");
                Send(host, guest, second);
                await loop.Frames(4);
                Check(CampaignLiftTransition.IsActive, "Validated arrival starts the guest's ride");
                await FinishRide(loop, CoopRole.Guest, guestId, host, guest, hello);
                hello.floor = 2; hello.kind = "pose"; hello.sequence += 300;
                Send(host, guest, hello);
                var update = JsonUtility.FromJson<WorldSnapshotDto>(second.payload);
                update.cash = 1579; update.sequence++;
                second.payload = JsonUtility.ToJson(update);
                Send(host, guest, second);
                await loop.Frames(4);
                Check(Game.Cash == 1579 && Room.TryGetRemoteAvatar(hello.playerId, out var avatar) &&
                    avatar.gameObject.activeInHierarchy, "World and avatar updates resume over the guest's original socket");
                Check(primary.SequenceEqual(File.ReadAllBytes(save)) && backup.SequenceEqual(File.ReadAllBytes(save + ".bak")),
                    "Guest ride leaves the personal save and its backup byte-identical");
                Room.ShutdownSession();
            }
        }

        private static void Capture(string name)
        {
            if (string.IsNullOrEmpty(Environment.GetEnvironmentVariable("VIBE_QA_CAPTURE_DIR"))) return;
            var camera = PlayerFPSController.Instance.PlayerCamera.transform;
            PlaythroughValidator.CaptureFrame(name, camera.position, camera.position + camera.forward, true);
        }

        private static Floor4Station TaskStation(Floor4StationKind kind, int index = 0) =>
            UnityEngine.Object.FindObjectsByType<Floor4Station>(FindObjectsSortMode.None)
                .Single(s => s.Kind == kind && s.Index == index);

        private static CoopPacketDto LatestWorld(UdpClient peer)
        {
            CoopPacketDto last = default;
            while (peer.Available > 0)
            {
                IPEndPoint source = null;
                var packet = JsonUtility.FromJson<CoopPacketDto>(Encoding.UTF8.GetString(peer.Receive(ref source)));
                if (packet.kind == "world") last = packet;
            }
            return last;
        }

        private static async Task<CoopPacketDto> ShareTasks(ReviewPlaySession loop, UdpClient peer, CoopPacketDto partner)
        {
            var director = Floor4Director.Instance;
            partner.kind = "pose";
            async Task Use(Floor4StationKind kind, int index = 0)
            {
                var station = TaskStation(kind, index);
                var center = station.GetComponent<BoxCollider>().bounds.center;
                var action = new CoopPacketDto { kind = "security_task", playerId = partner.playerId,
                    floor = 4, intArg = (int)kind, px = center.x, py = center.y, pz = center.z };
                if (kind == Floor4StationKind.BiometricKey)
                {
                    Send(peer, Endpoint, action);
                    await loop.Frames(3);
                    Check(director.KeyMask == 0, "A distant request cannot consume the team key");
                }
                var feet = station.transform.position + station.transform.forward * 1.65f;
                partner.px = feet.x; partner.py = feet.y; partner.pz = feet.z;
                partner.sequence++;
                Send(peer, Endpoint, partner);
                await loop.Frames(11);
                int before = Game.Cash;
                Send(peer, Endpoint, action);
                await loop.Frames(3);
                int after = Game.Cash;
                Send(peer, Endpoint, action);
                await loop.Frames(3);
                Check(!station.gameObject.activeSelf || (kind switch
                {
                    Floor4StationKind.AuditTerminal => (director.AuditMask & (1 << index)) != 0,
                    Floor4StationKind.Polygraph => director.IdentityVerified,
                    Floor4StationKind.LaserNode => (director.LaserMask & (1 << index)) != 0,
                    Floor4StationKind.EvidenceReplay => director.LeaksSealed,
                    _ => false
                }), "Nearby guest advances " + kind);
                Check(Game.Cash == after && after > before, "Repeated packet has no second payout: " + kind);
                // A real client continuously drains poses and updates, not just at the end of the tour.
                var update = LatestWorld(peer);
                Check(update.kind == "world" && update.cash == after, $"Host publishes {kind} balance: {update.cash} vs {after}");
            }

            TaskStation(Floor4StationKind.Briefing).Interact(Game.gameObject);
            await Use(Floor4StationKind.BiometricKey, 0);
            TaskStation(Floor4StationKind.BiometricKey, 1).Interact(Game.gameObject);
            await Use(Floor4StationKind.Polygraph);
            TaskStation(Floor4StationKind.AuditTerminal, 0).Interact(Game.gameObject);
            TaskStation(Floor4StationKind.AuditTerminal, 1).Interact(Game.gameObject);
            await Use(Floor4StationKind.AuditTerminal, 2);
            await Use(Floor4StationKind.EvidenceReplay);
            TaskStation(Floor4StationKind.LaserNode, 0).Interact(Game.gameObject);
            TaskStation(Floor4StationKind.LaserNode, 1).Interact(Game.gameObject);
            await Use(Floor4StationKind.LaserNode, 2);
            Check(director.ReadyForBoss && director.KeyMask == 3 && director.AuditMask == 7, "Combined team work opens the archive");
            await loop.Frames(5);
            return LatestWorld(peer);
        }

        private static async Task ExerciseFarm(ReviewPlaySession loop)
        {
            const string scene = "Floor3_Fintech";
            Floor3Station Station(Floor3StationKind kind, int index = 0) =>
                UnityEngine.Object.FindObjectsByType<Floor3Station>(FindObjectsSortMode.None)
                    .Single(s => s.Kind == kind && s.Index == index);

            SceneManager.LoadScene(scene);
            await loop.Frames(8);
            Check(Game.CurrentFloor == 3 && Game.CurrentScreen == GameScreen.Playing, "Fintech floor is live");
            CoopPacketDto hello, prior, partial, ready, defeated, settlement;
            using (var peer = new UdpClient(new IPEndPoint(IPAddress.Loopback, 0)))
            {
                Room.StartHost();
                var partner = new CoopPacketDto { kind = "hello", floor = 3, playerId = Room.LocalPlayerId + 1,
                    sequence = 1, displayName = "Guest", pz = 14f };
                Send(peer, Endpoint, partner);
                await loop.Frames(6);
                hello = Receive(peer, "hello", 3, out _);
                prior = Receive(peer, "world", 3, out _);
                partner.kind = "pose";
                var farm = Floor3Director.Instance;
                long observedRevision = 0;
                async Task Use(Floor3StationKind kind, int index = 0, long? revision = null)
                {
                    var terminal = Station(kind, index);
                    var center = terminal.GetComponent<BoxCollider>().bounds.center;
                    var direction = kind is Floor3StationKind.PowerPanel or Floor3StationKind.ExchangeFeed ? -1 : 1;
                    var feet = terminal.transform.position + Vector3.forward * (direction * 1.65f);
                    partner.px = feet.x; partner.py = feet.y; partner.pz = feet.z;
                    partner.sequence++;
                    Send(peer, Endpoint, partner);
                    await loop.Frames(11);
                    var action = new CoopPacketDto { kind = "farm_task", playerId = partner.playerId,
                        floor = 3, sequence = revision ?? observedRevision, intArg = (int)kind,
                        px = center.x, py = center.y, pz = center.z };
                    Send(peer, Endpoint, action);
                    await loop.Frames(3);
                    int balance = Game.Cash;
                    Send(peer, Endpoint, action);
                    await loop.Frames(4);
                    Check(Game.Cash == balance, "No repeat payment for " + kind);
                    var broadcast = LatestWorld(peer);
                    observedRevision = JsonUtility.FromJson<WorldSnapshotDto>(broadcast.payload).farmTasks.revision;
                }

                Station(Floor3StationKind.Briefing).Interact(Game.gameObject);
                int initial = Game.Cash;
                await Use(Floor3StationKind.GpuFuse);
                Check(farm.FuseMask == 1 && Game.Cash > initial, "Guest recovers first team fuse");
                Station(Floor3StationKind.GpuFuse, 1).Interact(Game.gameObject);
                Station(Floor3StationKind.GpuFuse, 2).Interact(Game.gameObject);
                await Use(Floor3StationKind.PowerPanel);
                Check(farm.PowerOnline && farm.FuseMask == 7, "Guest connects power using all three fuses");
                await Use(Floor3StationKind.CryoValve, 0);
                Check(observedRevision == 1 && farm.CoolingMask == 0, "Wrong first wheel resets pressure once");
                await Use(Floor3StationKind.CryoValve, 1);
                Check(observedRevision == 2 && farm.CoolingMask == 2, "Guest opens return line");
                await loop.Frames(5);
                partial = LatestWorld(peer);
                await Use(Floor3StationKind.CryoValve, 0, 0);
                Check(observedRevision == 2 && farm.CoolingMask == 2, "An old reset cannot undo a new sequence");
                Station(Floor3StationKind.CryoValve, 2).Interact(Game.gameObject);
                Check(farm.CoolingMask == 6, "Host opens the pump");
                await loop.Frames(5);
                observedRevision = JsonUtility.FromJson<WorldSnapshotDto>(LatestWorld(peer).payload).farmTasks.revision;
                await Use(Floor3StationKind.CryoValve, 0);
                Check(farm.CoolingMask == 7 && !farm.ReadyForBoss, "Guest finishes the loop before trading");
                await Use(Floor3StationKind.ExchangeFeed);
                Check(farm.ReadyForBoss, "Team enables the exchange feed");
                await loop.Frames(5);
                ready = LatestWorld(peer);
                farm.Boss.RestoreState(new MinerLeviathanBoss.Snapshot { Defeated = true });
                await loop.Frames(5);
                defeated = LatestWorld(peer);
                Station(Floor3StationKind.SettlementMarket).Interact(Game.gameObject);
                await loop.Frames(5);
                settlement = LatestWorld(peer);
                Check(farm.Verdict == 2 && settlement.cash > defeated.cash, "Host receives the market payout");
                Room.ShutdownSession();
            }
            SceneManager.LoadScene(scene);
            await loop.Frames(8);
            using (var host = new UdpClient(Endpoint))
            {
                Room.JoinHost("127.0.0.1");
                Receive(host, "hello", 3, out var guest);
                Send(host, guest, hello);
                Send(host, guest, prior);
                await loop.Frames(5);
                var farm = Floor3Director.Instance;
                var fuse = Station(Floor3StationKind.GpuFuse);
                int cash = Game.Cash;
                fuse.Interact(Game.gameObject);
                await loop.Frames(3);
                Check(Receive(host, "farm_task", 3, out _).intArg == (int)fuse.Kind &&
                    Game.Cash == cash && farm.FuseMask == 0, "Guest cannot award its own fuse");
                var corrupt = ready;
                var data = JsonUtility.FromJson<WorldSnapshotDto>(ready.payload);
                data.sequence += 100;
                data.farmTasks.cooling = 5;
                corrupt.payload = JsonUtility.ToJson(data);
                Send(host, guest, corrupt);
                await loop.Frames(3);
                Check(!farm.PowerOnline && Game.Cash == cash, "Impossible valve order rejected before applying cash");
                Send(host, guest, partial);
                await loop.Frames(6);
                Check(!fuse.gameObject.activeSelf && farm.PowerOnline && farm.CoolingMask == 2 &&
                    farm.NextCoolingValve == 2, "The same next wheel is shown to the guest");
                Capture("guest_cooling");
                Station(Floor3StationKind.CryoValve, 2).Interact(Game.gameObject);
                await loop.Frames(2);
                var request = Receive(host, "farm_task", 3, out _);
                Check(request.sequence == 2 && farm.CoolingMask == 2, "Guest turns a valve against the observed revision");
                Send(host, guest, ready);
                Send(host, guest, partial);
                await loop.Frames(4);
                Check(farm.ReadyForBoss && Game.Cash == ready.cash &&
                    Mathf.Abs(farm.Elapsed - JsonUtility.FromJson<WorldSnapshotDto>(ready.payload).farmTasks.elapsed) < 1f,
                    "Guest shares the live market clock, balance and unlocked farm despite reordering");
                Capture("guest_farm");
                Send(host, guest, defeated);
                await loop.Frames(4);
                var fixedDesk = Station(Floor3StationKind.SettlementFixed);
                fixedDesk.Interact(Game.gameObject);
                Check(farm.Boss.Defeated && farm.Verdict == 0 && !fixedDesk.GetPromptText().Contains("[E]") &&
                    Game.Cash == defeated.cash, "Guest cannot preempt the settlement after shared victory");
                Send(host, guest, settlement);
                await loop.Frames(4);
                Station(Floor3StationKind.Exit).Interact(Game.gameObject);
                Check(farm.Verdict == 2 && Game.Cash == settlement.cash && !farm.Finished && !CampaignLiftTransition.IsActive,
                    "Guest sees the market result and waits for the host at the lift");
                Capture("guest_settlement");
                Game.SetScreen(GameScreen.Pause);
                await loop.Frames(3);
                string path = SaveLoadRegressionValidator.CheckpointPath;
                byte[] ReadIfPresent(string file) => File.Exists(file) ? File.ReadAllBytes(file) : null;
                var before = ReadIfPresent(path);
                var backup = ReadIfPresent(path + ".bak");
                Room.ShutdownSession();
                await loop.Frames(4);
                Capture("guest_disconnect");
                var save = GameObject.Find("Btn_PauseSave").GetComponent<Button>();
                bool wrote = GameSaveSystem.SaveNow();
                Check(!save.interactable && !wrote && !GameSaveSystem.CanTravelToFloor(4, out _),
                    $"Disconnected replica cannot overwrite solo progress or depart: enabled={save.interactable}, wrote={wrote}");
                Check(Enumerable.SequenceEqual(before ?? Array.Empty<byte>(), ReadIfPresent(path) ?? Array.Empty<byte>()) &&
                    Enumerable.SequenceEqual(backup ?? Array.Empty<byte>(), ReadIfPresent(path + ".bak") ?? Array.Empty<byte>()),
                    "Disconnect leaves the personal checkpoint and backup untouched");
                Game.SetScreen(GameScreen.Playing);
            }
        }

        private static async Task ExerciseFinal(ReviewPlaySession loop)
        {
            const string scene = "Floor4_Security";
            SceneManager.LoadScene(scene);
            await loop.Frames(8);
            Check(Game.CurrentFloor == 4 && Room && Game.CurrentScreen == GameScreen.Playing, "Security floor is live");
            string save = SaveLoadRegressionValidator.CheckpointPath;
            CoopPacketDto hello, prior, progress, supplied, signed, final;
            int earned, balance, caught;
            float seconds;
            using (var peer = new UdpClient(new IPEndPoint(IPAddress.Loopback, 0)))
            {
                Room.StartHost();
                var partner = new CoopPacketDto { kind = "hello", floor = 4, playerId = Room.LocalPlayerId + 1,
                    sequence = 1, displayName = "Guest", pz = 14f };
                Send(peer, Endpoint, partner);
                await loop.Frames(6);
                hello = Receive(peer, "hello", 4, out _);
                prior = Receive(peer, "world", 4, out _);
                progress = await ShareTasks(loop, peer, partner);
                Check(progress.cash == Game.Cash, $"Shared pre-purchase balance: {progress.cash} vs {Game.Cash}");
                var buyer = PlayerFPSController.Instance;
                buyer.Health = 45;
                Check(Floor4Director.Instance.TryBuyTacticalPrepPackage() && buyer.Health == buyer.MaxHealth &&
                    Game.Cash == progress.cash - Floor4Director.TacticalPrepCost, "One host payment restores the buyer");
                await loop.Frames(8);
                supplied = LatestWorld(peer);
                Check(hello.boolArg && GameSaveSystem.SaveNow(), "Host can checkpoint before signing");
                Game.TotalCodersSoldToHr = 5;
                Game.ShinyCodersCaught = 2;
                Game.ShiftTimer = 421.5f;
                Game.AddCash(620);
                var director = Floor4Director.Instance;
                // Encounter fixture only. Signing, saving, the score and transport use the live path.
                director.Boss.RestoreState(new NDAWardenBoss.Snapshot { Defeated = true });
                director.SignVerdict(2);
                await loop.Frames(5);
                signed = LatestWorld(peer);
                director.CompleteFloor();
                await loop.Frames(7);
                Check(Game.CurrentScreen == GameScreen.Victory && director.Finished, "Host reached the signed ending");
                Capture("host_final");
                earned = Game.TotalEarned; balance = Game.Cash; seconds = Game.ShiftTimer; caught = Game.CodersCaughtThisShift;
                final = LatestWorld(peer);
                Check(!string.IsNullOrEmpty(final.payload) &&
                    JsonUtility.FromJson<WorldSnapshotDto>(final.payload).finalReport.verdict == 2,
                    "Host repeats its signed ending in world updates");
                Room.ShutdownSession();
            }
            byte[] primary = File.ReadAllBytes(save), backup = File.ReadAllBytes(save + ".bak");
            SceneManager.LoadScene(scene);
            await loop.Frames(8);
            using (var host = new UdpClient(Endpoint))
            {
                Room.JoinHost("127.0.0.1");
                Receive(host, "hello", 4, out var guest);
                Send(host, guest, hello);
                Send(host, guest, prior);
                await loop.Frames(5);
                Check(Room.Role == CoopRole.Guest && !Floor4Director.Instance.Finished, "Ordinary host packet keeps guest playing");
                var key = TaskStation(Floor4StationKind.BiometricKey, 0);
                int guestBalance = Game.Cash;
                key.Interact(PlayerFPSController.Instance.gameObject);
                await loop.Frames(2);
                var request = Receive(host, "security_task", 4, out _);
                Check(request.intArg == (int)key.Kind && key.CanInteract() &&
                    Floor4Director.Instance.KeyMask == 0 && Game.Cash == guestBalance,
                    "Guest requests the key without claiming or paying locally");
                TaskStation(Floor4StationKind.Briefing).Interact(Game.gameObject);
                await loop.Frames(2);
                Check(Receive(host, "security_task", 4, out _).intArg == (int)Floor4StationKind.Briefing &&
                    !Floor4Director.Instance.Briefed, "Briefing text does not commit guest progress");
                var corrupt = progress;
                var incomplete = JsonUtility.FromJson<WorldSnapshotDto>(progress.payload);
                incomplete.securityTasks.logs = 3;
                incomplete.sequence += 100;
                corrupt.payload = JsonUtility.ToJson(incomplete);
                Send(host, guest, corrupt);
                await loop.Frames(3);
                Check(Game.Cash == guestBalance && !Floor4Director.Instance.LeaksSealed &&
                    key.CanInteract(), "An impossible leak verdict cannot change tasks, cash or sequence");
                Send(host, guest, progress);
                await loop.Frames(4);
                Check(!key.gameObject.activeSelf && Floor4Director.Instance.Briefed && Floor4Director.Instance.ReadyForBoss &&
                    Floor4Director.Instance.EvidenceChoice == 2 && Game.Cash == progress.cash,
                    "Guest consumes team progress and the actual host balance");
                Capture("guest_tasks");
                TaskStation(Floor4StationKind.AuditTerminal, 2).Interact(Game.gameObject);
                await loop.Frames(2);
                Capture("guest_log");
                var recipient = PlayerFPSController.Instance;
                recipient.Health = 52;
                Check(!Floor4Director.Instance.TryBuyTacticalPrepPackage() && recipient.Health == 52 &&
                    Game.Cash == progress.cash, "Guest cannot buy supplies against a temporary local balance");
                Send(host, guest, supplied);
                await loop.Frames(3);
                Check(recipient.Health == recipient.MaxHealth && Game.Cash == progress.cash - Floor4Director.TacticalPrepCost,
                    "The same payment supplies the teammate");
                recipient.Health = 61;
                var resend = supplied;
                var receipt = JsonUtility.FromJson<WorldSnapshotDto>(resend.payload);
                receipt.sequence++;
                resend.payload = JsonUtility.ToJson(receipt);
                Send(host, guest, resend);
                await loop.Frames(3);
                Check(recipient.Health == 61, "A fresh world snapshot cannot grant the same supplies twice");
                Send(host, guest, signed);
                await loop.Frames(4);
                Check(Floor4Director.Instance.Boss.Defeated && Floor4Director.Instance.Verdict == 2 &&
                    !Floor4Director.Instance.Finished && Game.Cash == signed.cash && Game.CurrentScreen == GameScreen.Playing,
                    "Guest sees the signed act and cleared archive before the host leaves");
                var exit = UnityEngine.Object.FindObjectsByType<Floor4Station>(FindObjectsSortMode.None)
                    .First(s => s.Kind == Floor4StationKind.Exit);
                Check(exit.CanInteract() && !exit.GetPromptText().Contains("[E]"), "Guest exit identifies the host instead of offering a second ending");
                exit.Interact(Game.gameObject);
                Game.SetScreen(GameScreen.Pause);
                await loop.Frames(3);
                Capture("guest_pause");
                var saveButton = GameObject.Find("Btn_PauseSave").GetComponent<Button>();
                Check(!GameSaveSystem.SaveNow(), "Guest pause cannot rotate a personal checkpoint");
                Check(!saveButton.interactable, "Pause explains that the host saves the shift");
                int completions = 0;
                var director = Floor4Director.Instance;
                director.OnCompleted += () => completions++;
                var invalid = final;
                var bad = JsonUtility.FromJson<WorldSnapshotDto>(final.payload);
                bad.sequence += 100; bad.finalReport.verdict = -1; bad.cash = 0;
                invalid.payload = JsonUtility.ToJson(bad);
                Send(host, guest, invalid);
                await loop.Frames(3);
                Check(!director.Finished && Game.Cash == signed.cash, "Malformed report cannot replace cash or consume sequence");
                Send(host, guest, final);
                await loop.Frames(3);
                Check(Game.CurrentScreen == GameScreen.Pause, "Host ending does not dismiss guest menus");
                Game.SetScreen(GameScreen.Playing);
                await loop.Frames(5);
                Check(Game.CurrentScreen == GameScreen.Victory && director.Finished && director.Verdict == 2 &&
                    director.Boss.Defeated, "Guest sees the signed ending without replaying the boss");
                Capture("guest_final");
                Check(Game.TotalEarned == earned && Game.Cash == balance && Game.CodersCaughtThisShift == caught &&
                    Game.TotalCodersSoldToHr == 5 && Game.ShinyCodersCaught == 2 && Mathf.Abs(Game.ShiftTimer - seconds) < .01f,
                    "Both receipts agree on time, cash, score inputs and catches");
                Send(host, guest, prior);
                Send(host, guest, final);
                var repeated = JsonUtility.FromJson<WorldSnapshotDto>(final.payload);
                repeated.sequence++;
                final.payload = JsonUtility.ToJson(repeated);
                Send(host, guest, final);
                await loop.Frames(4);
                Check(completions == 1 && Game.Cash == balance && Game.CurrentScreen == GameScreen.Victory,
                    "Out-of-order and repeated snapshots never repay or reopen the result");
                Check(primary.SequenceEqual(File.ReadAllBytes(save)) && backup.SequenceEqual(File.ReadAllBytes(save + ".bak")),
                    "Guest ending preserves both personal checkpoint files");
                Room.ShutdownSession();
                Check(!GameSaveSystem.SaveNow(), "Closing the room cannot turn a shared ending into a personal checkpoint");
                Game.StartNewShift(true);
                await loop.Frames(8);
                Check(Game.CurrentFloor == 1 && GameSaveSystem.SaveNow(), "Next solo shift has its own working save button");
            }
        }

        public static async void Run()
        {
            int code = 1;
            checks = 0;
            int errors = 0;
            void Observe(string message, string stack, LogType type)
            {
                if (type == LogType.Error || type == LogType.Exception || type == LogType.Assert) errors++;
            }
            Application.logMessageReceived += Observe;
            try
            {
                BatchPlayModeLoop.SilenceAudio();
                if (Environment.GetEnvironmentVariable("HTVC_AGENT_REVIEW") != "1" ||
                    !Environment.GetCommandLineArgs().Contains("-lanReviewLoopback"))
                    throw new InvalidOperationException("Requires isolated loopback review");
                using (SaveLoadRegressionValidator.PreserveCheckpointFiles())
                await using (var loop = new ReviewPlaySession())
                {
                    EditorSceneManager.OpenScene(Floor1SceneBuilder.ScenePath);
                    await loop.Enter();
                    await loop.Frames(5);
                    if (!Environment.GetCommandLineArgs().Contains("-lanFinalOnly")) await Exercise(loop);
                    await ExerciseFarm(loop);
                    await ExerciseFinal(loop);
                }
                Check(errors == 0, "No runtime errors during co-op review");
                Debug.Log($"[LanLiftRegression] PASS: {checks} checks");
                code = 0;
            }
            catch (Exception ex) { Debug.LogException(ex); }
            finally
            {
                Application.logMessageReceived -= Observe;
                EditorApplication.Exit(code);
            }
        }
    }
}
#endif
