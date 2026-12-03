#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using HowToVibeCoder.Core;
using HowToVibeCoder.Floor2;
using HowToVibeCoder.Floor3;
using HowToVibeCoder.Floor4;
using HowToVibeCoder.Player;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace HowToVibeCoder.Editor
{
    public static class DepartmentDepthRegressionValidator
    {
        [Serializable] sealed class Report { public string utc, status = "RUNNING", failure; public int passed; public List<string> checks = new(), errors = new(); }
        static Report report;
        static BatchPlayModeLoop loop;
        static GameStateManager G => GameStateManager.Instance;
        static GameObject Player => PlayerFPSController.Instance.gameObject;
        static Floor3Director F3 => Floor3Director.Instance;
        static Floor4Director F4 => Floor4Director.Instance;
        static void Frames(int n) { for (int i = 0; i < n; i++) loop.Frame(); }
        static void Check(bool ok, string description) { if (!ok) throw new InvalidOperationException(description); report.passed++; report.checks.Add(description); }
        static void OnLog(string message, string stack, LogType type) { if (type == LogType.Error || type == LogType.Exception || type == LogType.Assert) report.errors.Add(message + "\n" + stack); }
        static Floor3Station S3(Floor3StationKind kind, int index = 0) => Object.FindObjectsByType<Floor3Station>(FindObjectsSortMode.None).First(s => s.Kind == kind && s.Index == index);
        static Floor4Station S4(Floor4StationKind kind, int index = 0) => Object.FindObjectsByType<Floor4Station>(FindObjectsSortMode.None).First(s => s.Kind == kind && s.Index == index);
        static Button B(string name) => Object.FindObjectsByType<Button>(FindObjectsSortMode.None).First(b => b.name == name);
        static void Reload()
        {
            Check(GameSaveSystem.SaveNow(), "Progress saves to disk");
            Check(GameSaveSystem.LoadNow(), "Progress reload accepted"); Frames(6);
        }
        static void BuyUpgrade(Action open, string floor)
        {
            open(); Frames(2);
            Check(G.CurrentScreen == GameScreen.Shop && B("CatalogTab_1").gameObject.activeInHierarchy, floor + " physical terminal opens actual shop UI");
            B("CatalogTab_1").onClick.Invoke(); Frames(1);
            B("UpgradeItem_4").onClick.Invoke(); Frames(1);
            int before = G.Cash, price = G.GetEffectivePrice(GameStateManager.UpgradeCatalog[4]);
            Check(before >= price && !G.HasUpgrade(Sidegrade.DirectorBelt) && B("Purchase").interactable, floor + " earned reward can afford belt upgrade");
            B("Purchase").onClick.Invoke(); Frames(1);
            Check(G.Cash == before - price && G.HasUpgrade(Sidegrade.DirectorBelt), floor + " actual purchase button spends earned cash and equips upgrade");
            B("CloseShop").onClick.Invoke(); Frames(1); Reload();
            Check(G.Cash == before - price && G.HasUpgrade(Sidegrade.DirectorBelt), floor + " purchase survives disk reload");
        }
        static void TestFloor3()
        {
            SceneManager.LoadScene("Floor3_Fintech"); Frames(6);
            F3.RestoreProgressJson("{\"Briefed\":true,\"PowerOnline\":true,\"CoolingMask\":1,\"FuseMask\":7,\"FrogsDelivered\":2}");
            Check(F3.CoolingMask == 2 && F3.PowerOnline && F3.FuseMask == 7 && G.Cash == 0, "Legacy partial F3 preserves one completed loop and normalizes it to new sequence without rewards");
            string migrated = F3.CaptureProgressJson(); F3.RestoreProgressJson(migrated);
            Check(F3.CoolingMask == 2 && F3.NextCoolingValve == 2, "Modern partial F3 save retains exact next valve");
            F3.RestoreProgressJson("{\"Briefed\":true,\"FeedOnline\":true,\"PowerOnline\":true,\"CoolingMask\":7,\"FuseMask\":7,\"Verdict\":2,\"Finished\":true}");
            Check(F3.ReadyForBoss && F3.Finished && F3.Verdict == 2 && G.Cash == 0, "Legacy completed F3 remains completed without double payout");
            SceneManager.LoadScene("Floor3_Fintech"); Frames(6);
            S3(Floor3StationKind.Briefing).Interact(Player);
            S3(Floor3StationKind.ExchangeFeed).Interact(Player);
            S3(Floor3StationKind.CryoValve, 1).Interact(Player);
            Check(!F3.FeedOnline && F3.CoolingMask == 0, "Unpowered F3 rejects feed confirmation and valve sequence");
            for (int i = 0; i < 3; i++) S3(Floor3StationKind.GpuFuse, i).Interact(Player);
            S3(Floor3StationKind.PowerPanel).Interact(Player);
            Check(F3.PowerOnline && G.Cash == 200, "Actual fuses and service panel restore power and pay once");
            S3(Floor3StationKind.CryoValve, 1).Interact(Player);
            Check(F3.CoolingMask == 2, "Valve II begins synchronization");
            S3(Floor3StationKind.CryoValve, 0).Interact(Player);
            Check(F3.CoolingMask == 0 && F3.PowerOnline && G.Cash == 200, "Wrong valve resets only the sequence, retaining power and cash");
            Frames(45); S3(Floor3StationKind.CryoValve, 1).Interact(Player); Reload();
            Check(F3.CoolingMask == 2 && F3.NextCoolingValve == 2, "Actual partial synchronization survives disk reload");
            S3(Floor3StationKind.CryoValve, 2).Interact(Player); S3(Floor3StationKind.CryoValve, 0).Interact(Player);
            S3(Floor3StationKind.ExchangeFeed).Interact(Player);
            Check(F3.ReadyForBoss && G.Cash == 600 && G.PocketFrogCount == 0, "II III I and exchange confirmation unlock boss with zero frogs");
            S3(Floor3StationKind.PowerPanel).Interact(Player); S3(Floor3StationKind.ExchangeFeed).Interact(Player); F3.RegisterCooling(0);
            Check(G.Cash == 600, "Repeated synchronization cannot duplicate rewards");
            BuyUpgrade(() => S3(Floor3StationKind.UpgradeTerminal).Interact(Player), "F3");
            S3(Floor3StationKind.BossStart).Interact(Player); S3(Floor3StationKind.UpgradeTerminal).Interact(Player);
            Check(F3.BossActive && G.CurrentScreen == GameScreen.Playing, "F3 arsenal cannot interrupt a live boss encounter");
        }
        static void TestFloor4()
        {
            SceneManager.LoadScene("Floor4_Security"); Frames(6);
            F4.RestoreProgressJson("{\"Briefed\":true,\"FrogsDelivered\":2,\"KeyMask\":1,\"LaserMask\":3}");
            Check(F4.AuditCount == 2 && F4.KeyMask == 1 && F4.LaserMask == 3 && !F4.LeaksSealed && G.Cash == 0,
                "Legacy partial F4 converts two deliveries into two audited terminals and preserves other objectives");
            F4.RestoreProgressJson("{\"Briefed\":true,\"LeaksSealed\":true,\"IdentityVerified\":true,\"LaserMask\":7,\"Finished\":true,\"Verdict\":1}");
            Check(F4.ReadyForBoss && F4.Finished && F4.EvidenceChoice == 2 && F4.AuditMask == 7 && G.Cash == 0,
                "Legacy completed F4 retains completion and infers solved audit without double payout");
            SceneManager.LoadScene("Floor4_Security"); Frames(6);
            S4(Floor4StationKind.Briefing).Interact(Player); S4(Floor4StationKind.EvidenceReplay).Interact(Player);
            Check(!F4.LeaksSealed, "F4 evidence decision requires all three audit logs");
            S4(Floor4StationKind.AuditTerminal, 0).Interact(Player); S4(Floor4StationKind.AuditTerminal, 1).Interact(Player); Reload();
            Check(F4.AuditMask == 3, "Partial remote-terminal audit persists on disk");
            S4(Floor4StationKind.AuditTerminal, 2).Interact(Player); S4(Floor4StationKind.LeakIntake).Interact(Player);
            Check(!F4.LeaksSealed && G.Cash == 0, "Incorrect personal-key conclusion gives no completion or reward");
            S4(Floor4StationKind.EvidenceReplay).Interact(Player);
            Check(F4.LeaksSealed && F4.EvidenceChoice == 2 && G.Cash == 250 && G.PocketFrogCount == 0,
                "Correct service-token evidence seals the leak with zero frogs");
            S4(Floor4StationKind.EvidenceReplay).Interact(Player); Check(G.Cash == 250, "Repeated evidence decision cannot duplicate rewards");
            BuyUpgrade(() => S4(Floor4StationKind.UpgradeTerminal).Interact(Player), "F4");
            for (int i = 0; i < 2; i++) S4(Floor4StationKind.BiometricKey, i).Interact(Player);
            S4(Floor4StationKind.Polygraph).Interact(Player);
            for (int i = 0; i < 3; i++) S4(Floor4StationKind.LaserNode, i).Interact(Player);
            Check(F4.ReadyForBoss, "Audit, polygraph and three laser nodes jointly unlock Warden");
        }
        public static async void Run()
        {
            BatchPlayModeLoop.SilenceAudio(); await System.Threading.Tasks.Task.Yield();
            report = new Report { utc = DateTime.UtcNow.ToString("o") };
            string save = Path.Combine(Application.persistentDataPath, "htvc_floor1_save.json");
            var files = new Dictionary<string, byte[]>();
            foreach (string path in new[] { save, save + ".bak", save + ".tmp" }) files[path] = File.Exists(path) ? File.ReadAllBytes(path) : null;
            string[] floats = { "HTVC_FOV", "HTVC_MouseSens", "HTVC_Vol_Master", "HTVC_Vol_Music", "HTVC_Vol_Sfx", "HTVC_Vol_Voice" };
            string[] ints = { "HTVC_ResW", "HTVC_ResH", "HTVC_Fullscreen", "HTVC_VSync", "HTVC_Quality" };
            var fp = floats.ToDictionary(k => k, k => (exists: PlayerPrefs.HasKey(k), value: PlayerPrefs.GetFloat(k)));
            var ip = ints.ToDictionary(k => k, k => (exists: PlayerPrefs.HasKey(k), value: PlayerPrefs.GetInt(k)));
            Application.logMessageReceived += OnLog;
            try
            {
                EditorSceneManager.OpenScene("Assets/Scenes/Floor2_HR.unity");
                using (loop = new BatchPlayModeLoop())
                {
                    loop.Enter(); Frames(6);
                    Floor2Director.Instance.CompleteNode(0); Floor2Director.Instance.CompleteNode(1);
                    BuyUpgrade(() => Object.FindObjectsByType<Floor2InteractableStation>(FindObjectsSortMode.None).First(s => s.Kind == Floor2StationKind.UpgradeTerminal).Interact(Player), "F2");
                    TestFloor3(); TestFloor4();
                }
                Check(report.errors.Count == 0, "No runtime errors or exceptions"); report.status = "PASS";
            }
            catch (Exception ex) { report.status = "FAIL"; report.failure = ex.ToString(); }
            finally
            {
                Application.logMessageReceived -= OnLog;
                foreach (var p in fp) { if (p.Value.exists) PlayerPrefs.SetFloat(p.Key, p.Value.value); else PlayerPrefs.DeleteKey(p.Key); }
                foreach (var p in ip) { if (p.Value.exists) PlayerPrefs.SetInt(p.Key, p.Value.value); else PlayerPrefs.DeleteKey(p.Key); }
                PlayerPrefs.Save();
                foreach (var f in files) { if (f.Value != null) File.WriteAllBytes(f.Key, f.Value); else if (File.Exists(f.Key)) File.Delete(f.Key); }
                string dir = Path.GetFullPath(Path.Combine(Application.dataPath, "../Logs")); Directory.CreateDirectory(dir);
                File.WriteAllText(Path.Combine(dir, "department-depth-regression.json"), JsonUtility.ToJson(report, true));
                Debug.Log($"[DepartmentDepthRegression] {report.status}: {report.passed} checks");
                EditorApplication.Exit(report.status == "PASS" ? 0 : 1);
            }
        }
    }
}
#endif
