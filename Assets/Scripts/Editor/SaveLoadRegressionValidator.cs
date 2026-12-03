#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using HowToVibeCoder.Core;
using HowToVibeCoder.Entities;
using HowToVibeCoder.Player;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

namespace HowToVibeCoder.Editor
{
    /// <summary>Separate persistence regression: real scene reloads and normal gameplay state APIs.</summary>
    public static class SaveLoadRegressionValidator
    {
        [Serializable] private sealed class Report
        {
            public string utc, status = "RUNNING", failure;
            public int passed, exceptions;
            public List<string> checks = new(), errors = new();
        }
        private static Report report;
        private static BatchPlayModeLoop loop;
        private static GameStateManager G => GameStateManager.Instance;
        private static PlayerFPSController P => PlayerFPSController.Instance;
        private static WeaponSystem W => WeaponSystem.Instance;
        private static ElevatorBossController B => ElevatorBossController.Instance;
        private static void Frames(int count) { for (int i = 0; i < count; i++) loop.Frame(); }
        private static void Check(bool condition, string message)
        {
            if (!condition) throw new InvalidOperationException(message);
            report.checks.Add(message);
            report.passed++;
        }
        private static void OnLog(string message, string stack, LogType type)
        {
            if (type == LogType.Exception) report.exceptions++;
            if (type == LogType.Exception || type == LogType.Error || type == LogType.Assert) report.errors.Add(message + "\n" + stack);
        }
        private static void Reload()
        {
            Check(GameSaveSystem.SaveNow(), "Save was written atomically");
            int previous = G.GetInstanceID();
            Check(GameSaveSystem.LoadNow(), "Save accepted for scene reload");
            Frames(5);
            Check(G.GetInstanceID() != previous, "Load created a fresh scene instance");
        }

        public static async void Run()
        {
            BatchPlayModeLoop.SilenceAudio();
            await System.Threading.Tasks.Task.Yield();
            report = new Report { utc = DateTime.UtcNow.ToString("o") };
            string save = Path.Combine(Application.persistentDataPath, "htvc_floor1_save.json");
            var originals = new Dictionary<string, byte[]>();
            foreach (string path in new[] { save, save + ".bak", save + ".tmp" })
                originals[path] = File.Exists(path) ? File.ReadAllBytes(path) : null;
            Application.logMessageReceived += OnLog;
            try
            {
                EditorSceneManager.OpenScene(Floor1SceneBuilder.ScenePath);
                using (loop = new BatchPlayModeLoop())
                {
                    loop.Enter(); Frames(3); G.StartNewShift(true); Frames(2);
                    G.AddCash(2000);
                    Check(G.TryBuyWeapon(0), "Net purchased through normal economy");
                    Check(G.AcceptContract(2), "Fintech contract accepted");
                    G.AddCash(175);
                    P.RestoreSavedPose(PlayerFPSController.LobbyRespawn, 84f, -12f, 64f, 73f);
                    G.SetScreen(GameScreen.Pause);
                    int savedCash = G.Cash;
                    float shift = G.ShiftTimer;
                    Reload();
                    Check(G.Cash == savedCash && G.HasWeapon(WeaponType.CaptureNet), "Cash and purchased inventory survived");
                    Check(P.transform.position.y < -3.2f && Mathf.Abs(P.CurrentPitch + 12f) < .1f, "Basement height and look angle survived");
                    Check(Mathf.Abs(P.Health - 64f) < .1f, "Health survived");
                    Check(G.ShiftTimer >= shift && G.ShiftTimer < shift + 1f, "Shift time resumed rather than resetting");
                    Check(G.ActiveContractIndex == 2 && G.ContractProgress().Contains("175"), "Active contract progress survived");
                    G.AddCash(225);
                    Check((G.CompletedMask & (1 << 2)) != 0 && G.ActiveContractIndex == -1, "Restored contract completed at the remaining $225");
                    G.SetScreen(GameScreen.Pause); Reload();
                    Check(!G.AcceptContract(2), "Completed contract cannot pay out again after load");

                    var station = Object.FindObjectsByType<InteractableStation>(FindObjectsSortMode.None)
                        .First(s => s.Kind == StationKind.GalleyWorkstation);
                    string stationKey = station.SaveKey;
                    var first = VibeCoderManager.Instance.SpawnNextCoder();
                    first.State = CoderAIState.Subdued; first.Interact(P.gameObject);
                    station.Interact(P.gameObject);
                    var second = VibeCoderManager.Instance.SpawnNextCoder();
                    second.State = CoderAIState.Subdued; second.Interact(P.gameObject);
                    G.SetScreen(GameScreen.Pause); Reload();
                    Check(G.SeatedCodersCount == 1 && Object.FindObjectsByType<VibeCoderNPC>(FindObjectsSortMode.None).Count(n => n.State == CoderAIState.SeatedAtDesk) == 1,
                        "Seated count matches a restored seated actor");
                    station = Object.FindObjectsByType<InteractableStation>(FindObjectsSortMode.None).First(s => s.SaveKey == stationKey);
                    Check(station.IsOccupied && !station.CanInteract(), "Occupied desk cannot grant another seating bonus");
                    Check(G.CarriedCoder is VibeCoderNPC carried && carried.State == CoderAIState.Carried, "Coder in hands survived scene reload");
                    G.CarriedCoder = null;
                    foreach (var npc in Object.FindObjectsByType<VibeCoderNPC>(FindObjectsSortMode.None).Where(n => n.State == CoderAIState.Carried))
                        npc.DropFromCarry(new Vector3(-15, 0, 7));
                    // Match PlayerFPSController's normal throw path before choosing another weapon.
                    W.RestoreWeaponAfterCarry();
                    Frames(2);

                    G.OwnedWeaponsMask |= (1 << (int)WeaponType.SolderingIron) | (1 << (int)WeaponType.MicroUzi);
                    G.HasElevatorKeycard = true;
                    W.Equip(WeaponType.MicroUzi); W.UziAmmo = 17;
                    P.RestoreSavedPose(new Vector3(3f, .05f, -7f), 180f, 0f, 100f, 100f);
                    B.TriggerBossSequenceAfterSoldering();
                    for (int i = 0; i < 160 && !B.IsInCombat; i++) Frames(1);
                    Check(B.IsInCombat, "Boss reached combat through repaired-panel sequence");
                    B.ApplyDamage(new DamageInfo { Amount = 600f, Kind = DamageKind.Bullet, HitPoint = B.transform.position + Vector3.up, HitDirection = Vector3.forward });
                    B.ApplyDamage(new DamageInfo { Amount = 4500f, Kind = DamageKind.Bullet, HitPoint = B.transform.position + Vector3.up, HitDirection = Vector3.forward });
                    float hp = B.Hp, shield = B.ShieldHp;
                    Check(W.EquippedWeapon == WeaponType.MicroUzi && W.UziAmmo == 17,
                        $"Pre-save weapon is MicroUzi with 17 rounds (actual {W.EquippedWeapon}/{W.UziAmmo})");
                    G.SetScreen(GameScreen.Pause); Reload();
                    Check(B.IsInCombat && B.Phase == 2 && Mathf.Abs(B.Hp - hp) < .1f && Mathf.Abs(B.ShieldHp - shield) < .1f,
                        "Boss phase, health and shield survived load");
                    Check(G.ElevatorRepaired && !B.DestructibleArenaWall.activeSelf, "Repaired arena is open after load");
                    Check(W.EquippedWeapon == WeaponType.MicroUzi && W.UziAmmo == 17,
                        $"Selected weapon and magazine survived (actual {W.EquippedWeapon}/{W.UziAmmo})");
                    B.ApplyDamage(new DamageInfo { Amount = 100000f, Kind = DamageKind.Bullet, HitPoint = B.transform.position + Vector3.up, HitDirection = Vector3.forward });
                    B.ApplyDamage(new DamageInfo { Amount = 100000f, Kind = DamageKind.Bullet, HitPoint = B.transform.position + Vector3.up, HitDirection = Vector3.forward });
                    for (int i = 0; i < 100 && !B.IsDefeated; i++) Frames(1);
                    Check(B.IsDefeated && G.BossDefeated, "Boss defeat reached dossier");
                    Reload();
                    Check(B.IsDefeated && G.CurrentScreen == GameScreen.EscapeDossier, "Unchosen verdict survived load without a dead-end panel");
                    G.ApplyBossVerdict(AgentVerdict.Contained);
                    int finalCash = G.Cash;
                    Reload();
                    Check(G.Verdict == AgentVerdict.Contained && G.IsFloor2Unlocked && G.Cash == finalCash && G.CurrentScreen == GameScreen.Victory,
                        "Chosen verdict and its single reward survived");
                    G.ApplyBossVerdict(AgentVerdict.Contained);
                    Check(G.Cash == finalCash, "Verdict reward remains idempotent");
                    G.StartNewShift(true); Frames(5);
                    Check(G.Cash == 0 && !G.HasWeapon(WeaponType.CaptureNet) && G.CompletedMask == 0 && G.SeatedCodersCount == 0,
                        "New game resets money, inventory, contracts and desks");
                    Check(!G.BossDefeated && !G.ElevatorRepaired && B.State == ElevatorBossState.Inactive && P.transform.position.y < -3f,
                        "New game resets boss and returns to ground hall");
                }
                Check(report.errors.Count == 0 && report.exceptions == 0, "No runtime errors or exceptions");
                report.status = "PASS";
            }
            catch (Exception ex) { report.status = "FAIL"; report.failure = ex.ToString(); }
            finally
            {
                Application.logMessageReceived -= OnLog;
                foreach (var entry in originals)
                {
                    if (entry.Value == null) { if (File.Exists(entry.Key)) File.Delete(entry.Key); }
                    else File.WriteAllBytes(entry.Key, entry.Value);
                }
                string target = Path.GetFullPath(Path.Combine(Application.dataPath, "../Logs/save-load-regression.json"));
                File.WriteAllText(target, JsonUtility.ToJson(report, true));
                Debug.Log($"[SaveLoadRegression] {report.status}: {report.passed} checks, {report.exceptions} exceptions");
                EditorApplication.Exit(report.status == "PASS" ? 0 : 1);
            }
        }
    }
}
#endif
