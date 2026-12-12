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
                    await Exercise(loop);
                }
                Check(errors == 0, "No runtime errors during either ride");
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
