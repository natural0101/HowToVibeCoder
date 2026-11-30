using System;
using System.IO;
using System.Linq;
using HowToVibeCoder.Audio;
using HowToVibeCoder.Entities;
using HowToVibeCoder.Player;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace HowToVibeCoder.Core
{
    /// <summary>Versioned campaign save. Load rebuilds the scene before restoring its durable state.</summary>
    public static class GameSaveSystem
    {
        private const string SaveFileName = "htvc_floor1_save.json";
        private static string SavePath => Path.Combine(Application.persistentDataPath, SaveFileName);
        private static SaveData _pendingLoad;

        [Serializable]
        private sealed class SaveData
        {
            public int Version;
            public string SceneName;
            public int CurrentFloor = 1;
            public int Cash, OwnedWeaponsMask, UpgradesMask;
            public int[] WeaponSkinMasks, EquippedWeaponSkins;
            public bool HasElevatorKeycard, ElevatorRepaired, MetVeronika, IsFloor2Unlocked;
            public bool BossDefeated, BossEscapedPursuit;
            public int Verdict, TotalCodersSoldToHr, SeatedCodersCount, PocketFrogCount, PocketFrogValue;
            public int CoffeeCharges, BaitStock, Onboarding, ShinyCodersCaught, StoryBeatsMask;
            public float ShiftTimer, TechDebt, SecurityLevel, ProdStability;
            public Vector3 PlayerPos;
            public float PlayerYaw, PlayerPitch, PlayerHp, PlayerStamina;
            public int EquippedWeapon, UziAmmo, ShotgunAmmo;
            public float SolderingHeat;
            public string Language, LastTarotVerdict;
            public bool FreeWifiBaitActive;
            public float FreeWifiBaitTimer;
            public Vector3 ActiveBaitPosition;
            public GameStateManager.ContractSaveState Contracts;
            public ElevatorBossController.SavedEncounter Boss;
            public FloorThreatDirector.SavedThreats Threats;
            public VibeCoderManager.SavedCoder[] Coders;
            public InteractableStation.SavedStation[] Stations;
        }

        public static bool HasSaveFile()
        {
            try { return File.Exists(SavePath); }
            catch (Exception ex) { Debug.LogWarning($"[GameSaveSystem] Save access failed: {ex.Message}"); return false; }
        }

        public static bool SaveNow()
        {
            var gsm = GameStateManager.Instance;
            if (gsm == null || !gsm.HasStartedShift) return false;
            try
            {
                var player = PlayerFPSController.Instance;
                var weapon = WeaponSystem.Instance;
                var data = new SaveData
                {
                    Version = 2, SceneName = gsm.gameObject.scene.name, CurrentFloor = gsm.CurrentFloor,
                    Cash = gsm.Cash, OwnedWeaponsMask = gsm.OwnedWeaponsMask, UpgradesMask = gsm.OwnedUpgradesMask,
                    WeaponSkinMasks = (int[])gsm.WeaponSkinMasks.Clone(), EquippedWeaponSkins = (int[])gsm.EquippedWeaponSkins.Clone(),
                    HasElevatorKeycard = gsm.HasElevatorKeycard, ElevatorRepaired = gsm.ElevatorRepaired,
                    MetVeronika = gsm.MetVeronika, IsFloor2Unlocked = gsm.IsFloor2Unlocked,
                    BossDefeated = gsm.BossDefeated, BossEscapedPursuit = gsm.BossEscapedPursuit, Verdict = (int)gsm.Verdict,
                    TotalCodersSoldToHr = gsm.TotalCodersSoldToHr, SeatedCodersCount = gsm.SeatedCodersCount,
                    PocketFrogCount = gsm.PocketFrogCount, PocketFrogValue = gsm.PocketFrogValue,
                    CoffeeCharges = gsm.CoffeeCharges, BaitStock = gsm.BaitStock, Onboarding = (int)gsm.Onboarding,
                    ShinyCodersCaught = gsm.ShinyCodersCaught, StoryBeatsMask = gsm.StoryBeatsMask,
                    ShiftTimer = gsm.ShiftTimer, TechDebt = gsm.TechDebt, SecurityLevel = gsm.SecurityLevel, ProdStability = gsm.ProdStability,
                    PlayerPos = player ? player.transform.position : PlayerFPSController.LobbyRespawn,
                    PlayerYaw = player ? player.CurrentYaw : 84f, PlayerPitch = player ? player.CurrentPitch : 0f,
                    PlayerHp = player ? player.Health : 100f, PlayerStamina = player ? player.Stamina : 100f,
                    EquippedWeapon = weapon ? (int)weapon.SavedEquippedWeapon : (int)WeaponType.Belt,
                    UziAmmo = weapon ? weapon.UziAmmo : 30, ShotgunAmmo = weapon ? weapon.SawedOffAmmo : 2,
                    SolderingHeat = weapon ? weapon.SolderingHeat : 0f,
                    Language = LocalizationDB.CurrentLanguage, LastTarotVerdict = gsm.LastTarotVerdict,
                    FreeWifiBaitActive = gsm.FreeWifiBaitActive, FreeWifiBaitTimer = gsm.FreeWifiBaitTimer,
                    ActiveBaitPosition = gsm.ActiveBaitPosition, Contracts = gsm.CaptureContracts(),
                    Boss = ElevatorBossController.Instance?.CaptureState(), Threats = FloorThreatDirector.Instance?.CaptureState(),
                    Coders = VibeCoderManager.CapturePopulation(),
                    Stations = UnityEngine.Object.FindObjectsByType<InteractableStation>(FindObjectsSortMode.None).Select(s => s.CaptureState()).ToArray()
                };
                Directory.CreateDirectory(Path.GetDirectoryName(SavePath));
                string temporary = SavePath + ".tmp";
                File.WriteAllText(temporary, JsonUtility.ToJson(data, true));
                // Replacing an existing save is atomic: an interrupted write cannot truncate it.
                if (File.Exists(SavePath)) File.Replace(temporary, SavePath, SavePath + ".bak");
                else File.Move(temporary, SavePath);
                return true;
            }
            catch (Exception ex) { Debug.LogWarning($"[GameSaveSystem] Save failed: {ex.Message}"); return false; }
        }

        public static bool LoadNow()
        {
            if (!GameStateManager.Instance || !HasSaveFile()) return false;
            try
            {
                var data = JsonUtility.FromJson<SaveData>(File.ReadAllText(SavePath));
                if (data == null || data.Version > 2) return false;
                string scene = string.IsNullOrEmpty(data.SceneName) ? "Floor1_Entropic" : data.SceneName;
                if (!Application.CanStreamedLevelBeLoaded(scene)) return false;
                _pendingLoad = data;
                Time.timeScale = 1f;
                SceneManager.LoadScene(scene);
                return true;
            }
            catch (Exception ex)
            {
                _pendingLoad = null;
                Debug.LogWarning($"[GameSaveSystem] Load failed: {ex.Message}");
                return false;
            }
        }

        // Invoked after scene Start callbacks, never while old scene objects still exist.
        public static bool ApplyPendingLoad()
        {
            var data = _pendingLoad;
            if (data == null) return false;
            _pendingLoad = null;
            var gsm = GameStateManager.Instance;
            bool modern = data.Version >= 2;
            if (!string.IsNullOrEmpty(data.Language)) LocalizationDB.SetLanguage(data.Language);
            gsm.CurrentFloor = Mathf.Max(1, data.CurrentFloor);
            gsm.Cash = Mathf.Max(0, data.Cash);
            gsm.OwnedWeaponsMask = data.OwnedWeaponsMask | (1 << (int)WeaponType.BareHands) | (1 << (int)WeaponType.Belt);
            gsm.OwnedUpgradesMask = data.UpgradesMask;
            CopyArray(data.WeaponSkinMasks, gsm.WeaponSkinMasks);
            CopyArray(data.EquippedWeaponSkins, gsm.EquippedWeaponSkins);
            gsm.HasElevatorKeycard = data.HasElevatorKeycard;
            gsm.ElevatorRepaired = data.ElevatorRepaired && (modern || data.IsFloor2Unlocked);
            gsm.MetVeronika = data.MetVeronika;
            gsm.IsFloor2Unlocked = data.IsFloor2Unlocked;
            gsm.BossDefeated = data.BossDefeated || (!modern && data.IsFloor2Unlocked);
            gsm.BossEscapedPursuit = data.BossEscapedPursuit;
            gsm.Verdict = (AgentVerdict)Mathf.Clamp(data.Verdict, 0, 2);
            gsm.TotalCodersSoldToHr = Mathf.Max(0, data.TotalCodersSoldToHr);
            gsm.SeatedCodersCount = Mathf.Max(0, data.SeatedCodersCount);
            gsm.PocketFrogCount = Mathf.Max(0, data.PocketFrogCount);
            gsm.PocketFrogValue = Mathf.Max(0, data.PocketFrogValue);
            gsm.CoffeeCharges = Mathf.Clamp(data.CoffeeCharges, 0, gsm.MaxCoffeeCharges);
            gsm.BaitStock = Mathf.Max(0, data.BaitStock);
            gsm.TechDebt = Mathf.Clamp(data.TechDebt, 0f, 100f);
            gsm.SecurityLevel = Mathf.Clamp(data.SecurityLevel, 0f, 100f);
            gsm.ProdStability = Mathf.Clamp(data.ProdStability, 0f, 100f);
            gsm.Onboarding = (OnboardingStep)Mathf.Clamp(data.Onboarding, 0, (int)OnboardingStep.Done);
            gsm.ShiftTimer = Mathf.Max(0f, data.ShiftTimer);
            gsm.StoryBeatsMask = data.StoryBeatsMask;
            gsm.ShinyCodersCaught = Mathf.Max(0, data.ShinyCodersCaught);
            gsm.LastTarotVerdict = data.LastTarotVerdict ?? string.Empty;
            gsm.FreeWifiBaitActive = data.FreeWifiBaitActive && data.FreeWifiBaitTimer > 0;
            gsm.FreeWifiBaitTimer = Mathf.Max(0, data.FreeWifiBaitTimer);
            gsm.ActiveBaitPosition = data.ActiveBaitPosition;
            gsm.RestoreContracts(data.Contracts);
            gsm.HasStartedShift = true;
            FloorThreatDirector.Instance?.RestoreState(data.Threats);
            VibeCoderManager.Instance?.RestorePopulation(data.Coders);
            var stations = UnityEngine.Object.FindObjectsByType<InteractableStation>(FindObjectsSortMode.None);
            if (data.Stations != null)
                foreach (var station in stations)
                {
                    var saved = Array.Find(data.Stations, entry => entry.Key == station.SaveKey);
                    if (saved != null) station.RestoreState(saved);
                }
            else RestoreLegacySeats(stations, gsm.SeatedCodersCount);
            ElevatorBossController.Instance?.RestoreState(data.Boss);
            foreach (var gate in UnityEngine.Object.FindObjectsByType<QuarantineGateController>(FindObjectsSortMode.None))
                gate.ApplyImmediate(gate.Unlocked(gsm));
            var player = PlayerFPSController.Instance;
            if (player)
            {
                Vector3 position = data.PlayerPos;
                if (!Finite(position.x) || !Finite(position.y) || !Finite(position.z)) position = PlayerFPSController.LobbyRespawn;
                // Ground hall and stairs are below Y=0; retain their real saved elevation.
                position.x = Mathf.Clamp(position.x, -37f, 37f);
                position.z = Mathf.Clamp(position.z, -37f, 37f);
                position.y = Mathf.Clamp(position.y, -3.8f, 20f);
                player.RestoreSavedPose(position, data.PlayerYaw, data.PlayerPitch,
                    data.PlayerHp > 0f ? data.PlayerHp : player.MaxHealth, modern ? data.PlayerStamina : player.MaxStamina);
            }
            var weapon = WeaponSystem.Instance;
            if (weapon)
            {
                var equipped = (WeaponType)Mathf.Clamp(data.EquippedWeapon, 0, (int)WeaponType.SawedOff);
                if (!gsm.HasWeapon(equipped)) equipped = WeaponType.Belt;
                weapon.RestoreSavedWeapon(equipped, modern ? data.UziAmmo : weapon.UziMaxAmmo,
                    modern ? data.ShotgunAmmo : WeaponSystem.SawedOffMaxAmmo, data.SolderingHeat);
            }
            Physics.SyncTransforms();
            GameScreen screen = gsm.IsFloor2Unlocked && (gsm.Verdict != AgentVerdict.Pending || !modern)
                ? GameScreen.Victory : (gsm.BossDefeated || gsm.BossEscapedPursuit ? GameScreen.EscapeDossier : GameScreen.Playing);
            gsm.SetScreen(screen, true);
            StudioAudioSystem.Instance?.PlayMusic(ElevatorBossController.Instance && ElevatorBossController.Instance.IsActive
                ? MusicTrack.BossFight : MusicTrack.Office90s);
            gsm.RequestBanner(LocalizationDB.T("Сохранение загружено.", "Save loaded."), 2.2f);
            return true;
        }

        private static void RestoreLegacySeats(InteractableStation[] stations, int count)
        {
            foreach (var station in stations.Where(s => s.Kind == StationKind.GalleyWorkstation).OrderBy(s => s.SaveKey).Take(count))
            {
                station.IsOccupied = true;
                var npc = new GameObject("VibeCoder_RestoredDesk").AddComponent<VibeCoderNPC>();
                npc.Initialize(0, station.transform.position);
                npc.SeatAtWorkstation(station.transform.position + station.transform.forward * 1.05f,
                    station.transform.rotation * Quaternion.Euler(0, 180f, 0));
            }
        }

        private static bool Finite(float value) => !float.IsNaN(value) && !float.IsInfinity(value);
        private static void CopyArray(int[] source, int[] destination)
        {
            Array.Clear(destination, 0, destination.Length);
            if (source != null) Array.Copy(source, destination, Math.Min(source.Length, destination.Length));
        }

        public static void ClearSave()
        {
            try { if (File.Exists(SavePath)) File.Delete(SavePath); }
            catch (Exception ex) { Debug.LogWarning($"[GameSaveSystem] Clear failed: {ex.Message}"); }
        }
    }
}
