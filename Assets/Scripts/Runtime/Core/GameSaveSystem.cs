using System;
using System.IO;
using System.Linq;
using System.Reflection;
using HowToVibeCoder.Audio;
using HowToVibeCoder.Coop;
using HowToVibeCoder.Entities;
using HowToVibeCoder.Floor2;
using HowToVibeCoder.Player;
using HowToVibeCoder.Progression;
using HowToVibeCoder.Soul;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace HowToVibeCoder.Core
{
    /// <summary>Versioned campaign save. Load rebuilds the scene before restoring its durable state.</summary>
    public static class GameSaveSystem
    {
        private const string SaveFileName = "htvc_floor1_save.json";
        private const int CurrentVersion = 5;
        private static readonly string[] FloorScenes = { "Floor1_Entropic", "Floor2_HR", "Floor3_Fintech", "Floor4_Security" };
        internal static string SceneForFloor(int floor) => floor >= 1 && floor <= FloorScenes.Length ? FloorScenes[floor - 1] : null;
        private static string SavePath => Path.Combine(GameProfile.DataPath, SaveFileName);
        private static SaveData _pendingLoad;
        private static GameStateManager _loadSource;
        private static bool _saveAfterArrival;
        private static SaveData _travelDeparture;
        private static bool _inMemoryDeparture;
        public static string TravelFailureReason { get; private set; }
        internal static bool IsLoadPending => _pendingLoad != null;
        public static bool IsTravelPending => IsLoadPending && _saveAfterArrival;
        public static event Action<int> OnTravelArrived;
        public static void CancelPendingLoad()
        {
            _pendingLoad = _travelDeparture = null;
            _loadSource = null;
            _saveAfterArrival = _inMemoryRide = _inMemoryDeparture = false;
        }

        [Serializable]
        private sealed class SaveData
        {
            public int Version;
            public string SceneName;
            public int CurrentFloor = 1;
            public int Cash, OwnedWeaponsMask, UpgradesMask;
            public int[] WeaponSkinMasks, EquippedWeaponSkins;
            public bool HasElevatorKeycard, HasGuruAccessChip, ElevatorRepaired, MetVeronika, IsFloor2Unlocked;
            public bool TriedLobbyLift;
            public bool BossDefeated, BossEscapedPursuit;
            public int VerdictPayout = -1; // Missing from earlier v5 checkpoints; zero is not "unknown".
            public int PriorDeskPlacements;
            public int Verdict, TotalCodersSoldToHr, SeatedCodersCount, PocketFrogCount, PocketFrogValue, SlotCoupons;
            public int PocketRareFrogs;
            public int FloorSpinSpend; // Absent in older checkpoints: no recorded spend.
            public int CoffeeCharges, BaitStock, Onboarding, ShinyCodersCaught, StoryBeatsMask;
            public float ShiftTimer, TechDebt, SecurityLevel, ProdStability;
            public Vector3 PlayerPos;
            public float PlayerYaw, PlayerPitch, PlayerHp, PlayerStamina;
            public float PagerCooldown, Co2Cooldown;
            public int EquippedWeapon, UziAmmo, ShotgunAmmo;
            public float SolderingHeat;
            public string Language, LastTarotVerdict;
            public bool FreeWifiBaitActive;
            public float FreeWifiBaitTimer;
            public Vector3 ActiveBaitPosition;
            public WifiBaitOrigin ActiveBaitOrigin;
            public float ActiveBaitYaw;
            public BugFrogManager.Snapshot Floor1Frogs;
            public GameStateManager.ContractSaveState Contracts;
            public ElevatorBossController.SavedEncounter Boss;
            public FloorThreatDirector.SavedThreats Threats;
            public VibeCoderManager.SavedCoder[] Coders;
            public VibeCoderManager.ArrivalState Floor1Arrivals;
            public InteractableStation.SavedStation[] Stations;
            public Floor2Director.Snapshot Floor2;
            public string UpperFloorProgress;
            public string WeaponProgressionJson;
            public int HubDecorOwnedMask;
            public float StylePoints;
            public int MicroGrantsIssued;
            public bool HasFloor2Plunger;
            [NonSerialized] public bool UseFloorEntrance, RecoveredFromBackup;
        }

        public static bool HasSaveFile()
        {
            try { return File.Exists(SavePath) || File.Exists(SavePath + ".bak"); }
            catch (Exception ex) { Debug.LogWarning($"[GameSaveSystem] Save access failed: {ex.Message}"); return false; }
        }

        // Losing the host does not turn the received shift back into the player's own.
        internal static bool DetachedGuest => GameStateManager.Instance && GameStateManager.Instance.HasHostWorld &&
            (!LanCoopSession.Instance || LanCoopSession.Instance.Role == CoopRole.Offline);

        internal static string DisconnectedHint => LocalizationDB.T(
            "Связь с ведущим потеряна. Подключись снова или загрузи личную смену из меню.",
            "Host disconnected. Rejoin or load your own shift from the menu.",
            "房主已断开。请重连或从菜单载入个人存档。");

        internal static bool HostOwnsCheckpoint => DetachedGuest ||
            (LanCoopSession.Instance && LanCoopSession.Instance.Role == CoopRole.Guest) ||
            (Floor4.Floor4Director.Instance && Floor4.Floor4Director.Instance.HasHostReport);

        // The player can inherit the host role, not ownership of the original
        // host's shift. Signing and travel still work, but only in memory.
        internal static bool PersonalSlotProtected => HostOwnsCheckpoint ||
            (GameStateManager.Instance && GameStateManager.Instance.HasHostWorld);

        internal static bool BorrowedHost => PersonalSlotProtected && !HostOwnsCheckpoint;

        public static bool SaveNow() => TryCaptureCheckpoint(true, out _);

        private static bool TryCaptureCheckpoint(bool writeToDisk, out SaveData data)
        {
            data = null;
            if (writeToDisk && PersonalSlotProtected) return false;
            var gsm = GameStateManager.Instance;
            if (gsm == null || !gsm.HasStartedShift || IsLoadPending || DeveloperConsoleController.IsFloorChangePending) return false;
            try
            {
                var player = PlayerFPSController.Instance;
                var weapon = WeaponSystem.Instance;
                var scene = gsm.gameObject.scene;
                var floor2 = Floor2Director.Instance;
                var upperFloor = CampaignProgress.Active;
                // Never rotate a good save away for a half-initialized departure or arrival.
                if (scene.name != SceneForFloor(gsm.CurrentFloor) ||
                    !player || player.gameObject.scene != scene || !weapon || weapon.gameObject.scene != scene ||
                    (gsm.CurrentFloor == 2 && (!floor2 || floor2.gameObject.scene != scene)) ||
                    (gsm.CurrentFloor >= 3 && upperFloor == null)) return false;
                data = new SaveData
                {
                    Version = CurrentVersion, SceneName = gsm.gameObject.scene.name, CurrentFloor = gsm.CurrentFloor,
                    Cash = gsm.Cash, OwnedWeaponsMask = gsm.OwnedWeaponsMask, UpgradesMask = gsm.OwnedUpgradesMask,
                    WeaponSkinMasks = (int[])gsm.WeaponSkinMasks.Clone(), EquippedWeaponSkins = (int[])gsm.EquippedWeaponSkins.Clone(),
                    HasElevatorKeycard = gsm.HasElevatorKeycard, HasGuruAccessChip = gsm.HasGuruAccessChip, ElevatorRepaired = gsm.ElevatorRepaired,
                    MetVeronika = gsm.MetVeronika, IsFloor2Unlocked = gsm.IsFloor2Unlocked,
                    TriedLobbyLift = gsm.TriedLobbyLift,
                    BossDefeated = gsm.BossDefeated, BossEscapedPursuit = gsm.BossEscapedPursuit, Verdict = (int)gsm.Verdict,
                    VerdictPayout = gsm.VerdictPayout ?? -1,
                    PriorDeskPlacements = gsm.PriorDeskPlacements,
                    TotalCodersSoldToHr = gsm.TotalCodersSoldToHr, SeatedCodersCount = gsm.SeatedCodersCount,
                    PocketFrogCount = gsm.PocketFrogCount, PocketFrogValue = gsm.PocketFrogValue,
                    PocketRareFrogs = gsm.PocketRareFrogs, SlotCoupons = gsm.SlotCoupons,
                    FloorSpinSpend = gsm.FloorSpinSpend,
                    CoffeeCharges = gsm.CoffeeCharges, BaitStock = gsm.BaitStock, Onboarding = (int)gsm.Onboarding,
                    ShinyCodersCaught = gsm.ShinyCodersCaught, StoryBeatsMask = gsm.StoryBeatsMask,
                    ShiftTimer = gsm.ShiftTimer, TechDebt = gsm.TechDebt, SecurityLevel = gsm.SecurityLevel, ProdStability = gsm.ProdStability,
                    PlayerPos = player.transform.position, PlayerYaw = player.CurrentYaw, PlayerPitch = player.CurrentPitch,
                    PlayerHp = player.Health, PlayerStamina = player.Stamina,
                    PagerCooldown = player.PagerCooldownRemaining, Co2Cooldown = player.Co2CooldownRemaining,
                    EquippedWeapon = (int)weapon.SavedEquippedWeapon, UziAmmo = weapon.UziAmmo,
                    ShotgunAmmo = weapon.SawedOffAmmo, SolderingHeat = weapon.SolderingHeat,
                    Language = LocalizationDB.CurrentLanguage, LastTarotVerdict = gsm.LastTarotVerdict,
                    FreeWifiBaitActive = gsm.FreeWifiBaitActive, FreeWifiBaitTimer = gsm.FreeWifiBaitTimer,
                    ActiveBaitPosition = gsm.ActiveBaitPosition, Contracts = gsm.CaptureContracts(),
                    ActiveBaitOrigin = gsm.ActiveBaitOrigin, ActiveBaitYaw = gsm.ActiveBaitYaw,
                    Floor1Frogs = gsm.CurrentFloor == 1 && BugFrogManager.Instance
                        ? BugFrogManager.Instance.CaptureState() : null,
                    Boss = ElevatorBossController.Instance ? ElevatorBossController.Instance.CaptureState() : null,
                    Threats = FloorThreatDirector.Instance ? FloorThreatDirector.Instance.CaptureState() : null,
                    Floor2 = gsm.CurrentFloor == 2 ? floor2.CaptureState() : null,
                    UpperFloorProgress = upperFloor?.CaptureProgressJson(),
                    WeaponProgressionJson = WeaponProgressionState.EnsureInstance().ToJson(false),
                    HubDecorOwnedMask = HubDecorProgression.Instance != null ? HubDecorProgression.Instance.OwnedMask : 0,
                    StylePoints = gsm.StylePoints,
                    MicroGrantsIssued = gsm.MicroGrantsIssued,
                    HasFloor2Plunger = HowToVibeCoder.Floor2.Floor2PlungerPickup.PlayerHasPlunger,
                    Floor1Arrivals = gsm.CurrentFloor == 1 && VibeCoderManager.Instance
                        ? VibeCoderManager.Instance.CaptureArrivals() : default,
                    Coders = VibeCoderManager.CapturePopulation(),
                    Stations = UnityEngine.Object.FindObjectsByType<InteractableStation>(FindObjectsSortMode.None).Select(s => s.CaptureState()).ToArray()
                };
                if (writeToDisk)
                {
                    WriteCheckpoint(SavePath, data);
                    gsm.ReportNeedsSave = false;
                }
                return true;
            }
            catch (Exception ex) { Debug.LogWarning($"[GameSaveSystem] Save failed: {ex.Message}"); return false; }
        }

        private static void WriteCheckpoint(string path, SaveData data)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            string temporary = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                using (var stream = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                using (var writer = new StreamWriter(stream))
                {
                    writer.Write(JsonUtility.ToJson(data, true));
                    writer.Flush();
                    stream.Flush(true);
                }

                ReadCheckpoint(temporary);
                if (!File.Exists(path))
                {
                    File.Move(temporary, path);
                    return;
                }

                // Only rotate a loadable primary into .bak, even on the first save after a restart.
                string backup = path + ".bak";
                try { ReadCheckpoint(path); }
                catch (Exception ex) when (ex is InvalidDataException || ex is ArgumentException)
                {
                    backup = null;
                }
                File.Replace(temporary, path, backup);
            }
            finally { File.Delete(temporary); }
        }

        public static bool LoadNow()
        {
            if (!GameStateManager.Instance || IsLoadPending || DeveloperConsoleController.IsFloorChangePending ||
                CampaignLiftTransition.IsActive || !HasSaveFile()) return false;
            try
            {
                SaveData data;
                try { data = ReadCheckpoint(SavePath); }
                catch (Exception ex) when ((ex is IOException || ex is ArgumentException || ex is InvalidDataException || ex is UnauthorizedAccessException)
                    && File.Exists(SavePath + ".bak"))
                {
                    data = ReadCheckpoint(SavePath + ".bak");
                    data.RecoveredFromBackup = true;
                    Debug.LogWarning($"[GameSaveSystem] Using backup checkpoint: {ex.Message}");
                }
                BeginLoad(data, false);
                return true;
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[GameSaveSystem] Load failed: {ex.Message}");
                return false;
            }
        }

        private static SaveData ReadCheckpoint(string path)
        {
            string json = File.ReadAllText(path).Trim();
            if (json.Length < 2 || json[0] != '{' || json[json.Length - 1] != '}')
                throw new InvalidDataException("Incomplete checkpoint data.");
            var snapshot = ReadSnapshotObject(json, isCheckpoint: true);
            int cash = ReadCheckpointInt(snapshot, nameof(SaveData.Cash));
            if (cash == int.MinValue) throw new InvalidDataException("Invalid checkpoint cash value.");
            var data = new SaveData { Cash = int.MinValue };
            JsonUtility.FromJsonOverwrite(json, data);
            if (data.Cash != cash || data.Version != ((int?)snapshot[nameof(SaveData.Version)] ?? 0))
                throw new InvalidDataException("Checkpoint header did not deserialize correctly.");
            // Either identifier can recover an older checkpoint, but two conflicting
            // identifiers must never apply one department's progress to another.
            var floorNumber = snapshot[nameof(SaveData.CurrentFloor)];
            if (data.Version >= 4 && (floorNumber != null || string.IsNullOrEmpty(data.SceneName)))
            {
                string declaredScene = SceneForFloor(ReadCheckpointInt(snapshot, nameof(SaveData.CurrentFloor)));
                if (declaredScene == null || (!string.IsNullOrEmpty(data.SceneName) && declaredScene != data.SceneName))
                    throw new InvalidDataException("Checkpoint floor and scene do not match.");
                data.SceneName = declaredScene;
            }
            if (string.IsNullOrEmpty(data.SceneName))
                data.SceneName = SceneForFloor(data.Version < 2 && data.CurrentFloor < 1 ? 1 : data.CurrentFloor);
            int floor = Array.IndexOf(FloorScenes, data.SceneName) + 1;
            if (floor == 0) throw new InvalidDataException("Unknown checkpoint scene.");
            if (!Application.CanStreamedLevelBeLoaded(data.SceneName)) throw new InvalidDataException("Checkpoint scene is not in this build.");
            data.CurrentFloor = floor;
            if (floor == 1 && snapshot[nameof(SaveData.VerdictPayout)] != null)
            {
                int paid = ReadCheckpointInt(snapshot, nameof(SaveData.VerdictPayout));
                if (paid != data.VerdictPayout || paid < -1 || (paid >= 0 &&
                    data.Verdict != (int)AgentVerdict.Contained && data.Verdict != (int)AgentVerdict.Released))
                    throw new InvalidDataException("Invalid first-floor verdict receipt.");
            }
            var upperFloor = ReadEmbeddedSnapshot(snapshot[nameof(SaveData.UpperFloorProgress)]);
            if (data.Version >= 4)
            {
                var hr = snapshot[nameof(SaveData.Floor2)] as JObject;
                if (floor == 2 && hr?[nameof(Floor2Director.Snapshot.CompletedNodes)]?.Type != JTokenType.Integer)
                    throw new InvalidDataException("Missing HR checkpoint progress.");
                if (floor >= 3 && upperFloor?[floor == 3 ? "CoolingMask" : "LaserMask"]?.Type != JTokenType.Integer)
                    throw new InvalidDataException("Missing department checkpoint progress.");
                if (data.Version >= 5)
                {
                    if (floor == 2) ValidateProductReport(hr, data);
                    if (floor == 3) ValidateFintechReport(upperFloor);
                    if (floor == 4) ValidateSecurityReport(upperFloor);
                }
            }
            data.UpperFloorProgress = upperFloor?.ToString(Formatting.None);
            data.WeaponProgressionJson = ReadEmbeddedSnapshot(snapshot[nameof(SaveData.WeaponProgressionJson)])?.ToString(Formatting.None);
            // Older checkpoints have only the total. Recover a crab reward only
            // when the cleared encounter and the value rule out an ordinary batch.
            const int legacyCrabValue = 120, legacyMaxOrdinaryValue = 65;
            if (snapshot[nameof(SaveData.PocketRareFrogs)] == null && data.Floor2?.CrabDefeated == true &&
                data.PocketFrogCount > 0 && data.PocketFrogValue >= legacyCrabValue &&
                data.PocketFrogValue > (long)data.PocketFrogCount * legacyMaxOrdinaryValue)
                data.PocketRareFrogs = 1;
            var pose = snapshot[nameof(SaveData.PlayerPos)] as JObject;
            data.UseFloorEntrance = !IsCoordinate(pose?["x"]) || !IsCoordinate(pose?["y"]) || !IsCoordinate(pose?["z"]);
            if (data.Boss != null && !Enum.IsDefined(typeof(ElevatorBossState), data.Boss.State))
                throw new InvalidDataException("Unknown checkpoint boss state.");
            if (data.Coders != null && Array.Exists(data.Coders, coder => coder == null))
                data.Coders = Array.FindAll(data.Coders, coder => coder != null);
            if (data.Coders != null && Array.Exists(data.Coders, coder => !Enum.IsDefined(typeof(CoderAIState), coder.State)))
                throw new InvalidDataException("Unknown checkpoint coder state.");
            return data;
        }

        private static int ReportVerdict(JObject progress)
        {
            // The signature pays now, the lift finishes the department later.
            // JsonUtility would otherwise read a lost verdict as "not paid".
            int verdict = ReadCheckpointInt(progress, "Verdict");
            if ((uint)verdict > 2 || progress["Finished"]?.Type != JTokenType.Boolean ||
                ((bool)progress["Finished"] && verdict == 0))
                throw new InvalidDataException("Invalid department report status.");
            return verdict;
        }

        private static void ValidateProductReport(JObject progress, SaveData data)
        {
            int verdict = ReportVerdict(progress);
            int minutes = Narrative.MeetingMinutes.Decision(data.StoryBeatsMask);
            // Pre-clerk v5 saves have neither an appointment nor a cancellation on file.
            if (data.Floor2 == null || data.Floor2.Verdict != verdict ||
                data.Floor2.Finished != (bool)progress["Finished"] || (minutes != 0 && minutes != verdict))
                throw new InvalidDataException("Conflicting product report.");
        }

        private static void ValidateFintechReport(JObject progress)
        {
            int verdict = ReportVerdict(progress);
            if (progress["ReceiptKind"] == null && progress["Credited"] == null) return; // Pre-receipt v5.
            int source = ReadCheckpointInt(progress, "ReceiptKind");
            if (!Floor3.Floor3Director.ReceiptFits(source, verdict) ||
                (source != 0 && ReadCheckpointInt(progress, "Credited") < 0))
                throw new InvalidDataException("Conflicting settlement receipt.");
        }

        private static void ValidateSecurityReport(JObject progress)
        {
            int verdict = ReportVerdict(progress);
            if (verdict != 0 && (!(progress["Boss"] is JObject boss) ||
                boss["Defeated"]?.Type != JTokenType.Boolean || !(bool)boss["Defeated"]))
                throw new InvalidDataException("Signed security report without a defeated warden.");
        }

        private static int ReadCheckpointInt(JObject snapshot, string field)
        {
            var token = snapshot[field];
            if (token?.Type != JTokenType.Integer) throw new InvalidDataException("Expected an integer at " + field);
            try { return (int)token; }
            catch (OverflowException ex) { throw new InvalidDataException("Checkpoint integer out of range at " + field, ex); }
        }

        // These are JSON objects stored as strings. Validate before replacing the scene
        // so a broken inner snapshot uses the same backup path as a broken outer save.
        private static JObject ReadEmbeddedSnapshot(JToken field)
        {
            if (field == null || field.Type == JTokenType.Null) return null;
            if (field.Type != JTokenType.String) throw new InvalidDataException("Expected a JSON string at " + field.Path);
            string json = (string)field;
            return string.IsNullOrWhiteSpace(json) ? null : ReadSnapshotObject(json, isCheckpoint: false);
        }

        private static JObject ReadSnapshotObject(string json, bool isCheckpoint)
        {
            try
            {
                using var reader = new JsonTextReader(new StringReader(json)) { DateParseHandling = DateParseHandling.None };
                var snapshot = JObject.Load(reader, new JsonLoadSettings { DuplicatePropertyNameHandling = DuplicatePropertyNameHandling.Error });
                if (reader.Read()) throw new InvalidDataException("Unexpected data after checkpoint object.");
                // Legacy saves lack Version. Never validate a newer schema with this build's rules.
                if (isCheckpoint && snapshot[nameof(SaveData.Version)] != null)
                {
                    int version = ReadCheckpointInt(snapshot, nameof(SaveData.Version));
                    if (version < 0) throw new InvalidDataException("Invalid checkpoint version.");
                    if (version > CurrentVersion) throw new NotSupportedException("Checkpoint was created by a newer game version.");
                }
                foreach (var token in snapshot.Descendants())
                {
                    if (token.Type == JTokenType.Constructor || token.Type == JTokenType.Undefined)
                        throw new InvalidDataException("Invalid checkpoint value: " + token.Path);
                    if (token.Type != JTokenType.Float && token.Type != JTokenType.Integer) continue;
                    if (Finite((float)token)) continue;
                    // ApplyPendingLoad already recovers these individual player fields at spawn.
                    if (isCheckpoint && (token.Path.StartsWith("PlayerPos.", StringComparison.Ordinal) ||
                        token.Path == nameof(SaveData.PlayerYaw) || token.Path == nameof(SaveData.PlayerPitch) ||
                        token.Path == nameof(SaveData.PlayerHp) || token.Path == nameof(SaveData.PlayerStamina))) continue;
                    throw new InvalidDataException("Non-finite checkpoint value: " + token.Path);
                }
                return snapshot;
            }
            catch (JsonException ex) { throw new InvalidDataException("Invalid checkpoint JSON.", ex); }
        }

        private static bool _inMemoryRide;
        private static void BeginLoad(SaveData data, bool saveAfterArrival, bool inMemoryRide = false)
        {
            float previousScale = Time.timeScale;
            _loadSource = GameStateManager.Instance;
            _pendingLoad = data;
            _saveAfterArrival = saveAfterArrival;
            _inMemoryRide = inMemoryRide;
            try
            {
                Time.timeScale = 1f;
                SceneManager.LoadScene(data.SceneName);
            }
            catch
            {
                CancelPendingLoad();
                Time.timeScale = previousScale;
                throw;
            }
        }

        public static bool CanTravelToFloor(int nextFloor, out string reason)
        {
            reason = null;
            var gsm = GameStateManager.Instance;
            string scene = SceneForFloor(nextFloor);
            if (IsLoadPending || DeveloperConsoleController.IsFloorChangePending)
                reason = LocalizationDB.T("Дождись окончания перехода.", "Wait for the current transition to finish.", "请等待当前切换完成。");
            else if (!gsm || scene == null || nextFloor < 2 || nextFloor != gsm.CurrentFloor + 1)
                reason = LocalizationDB.T("Лифт не обслуживает этот маршрут.", "The lift does not serve this route.");
            else if (DetachedGuest) reason = DisconnectedHint;
            else if (LanCoopSession.Instance && LanCoopSession.Instance.Role == CoopRole.Guest)
            {
                if (!LanCoopSession.Instance.FollowingHostTo(nextFloor))
                    reason = LocalizationDB.T("Дождись ведущего у лифта.", "Wait for the host at the lift.", "在电梯旁等房主。");
            }
            else if ((gsm.CurrentFloor == 1 && (!gsm.IsFloor2Unlocked || gsm.Verdict == AgentVerdict.Pending)) ||
                (gsm.CurrentFloor == 2 && (!Floor2Director.Instance || Floor2Director.Instance.Verdict == 0)) ||
                (gsm.CurrentFloor == 3 && (!HowToVibeCoder.Floor3.Floor3Director.Instance || HowToVibeCoder.Floor3.Floor3Director.Instance.Verdict == 0)))
                reason = LocalizationDB.T("Сначала заверши отдел и подпиши акт.", "Complete the department and sign its report first.");
            if (reason == null && !Application.CanStreamedLevelBeLoaded(scene))
                reason = LocalizationDB.FormatT("Этаж {0} отсутствует в этой сборке.", "Floor {0} is not included in this build.", nextFloor);
            return reason == null;
        }

        /// <summary>Called once while the physical lift doors are closed. Arrival commits the new floor.</summary>
        public static bool QueueTravelToFloor(int nextFloor)
        {
            TravelFailureReason = null;
            if (!CanTravelToFloor(nextFloor, out string reason)) return TravelFailed(reason);
            var gsm = GameStateManager.Instance;
            string scene = SceneForFloor(nextFloor);
            try
            {
                // A promoted guest still carries the team's world. Keep both
                // the forward ride and a possible rollback off the local disk.
                bool memoryOnly = PersonalSlotProtected;
                if (!TryCaptureCheckpoint(!memoryOnly, out var departure))
                    return TravelFailed(LocalizationDB.T("Не удалось сохранить смену перед поездкой.", "Could not save your shift before departure.",
                        "出发前未能保存班次。"));
                _travelDeparture = memoryOnly ? departure : ReadCheckpoint(SavePath);
                _inMemoryDeparture = memoryOnly;
                var data = JsonUtility.FromJson<SaveData>(JsonUtility.ToJson(_travelDeparture));
                data.CurrentFloor = nextFloor; data.SceneName = scene;
                data.FloorSpinSpend = 0; // Keep the original tally for lift rollback.
                data.Boss = null; data.Threats = null; data.Coders = null; data.Stations = null;
                // Desks and active contracts stay behind; the shift's income and grant clock do not.
                data.Contracts = new GameStateManager.ContractSaveState
                {
                    TotalEarned = gsm.TotalEarned, EarnedAtAcceptance = gsm.TotalEarned,
                    MicroGrantCooldown = _travelDeparture.Contracts?.MicroGrantCooldown ?? 0f
                };
                data.Floor2 = null; data.UpperFloorProgress = null;
                // Archive only in the arrival copy: a failed trip must not count these seats twice.
                data.PriorDeskPlacements = (int)Math.Min(int.MaxValue,
                    (long)data.PriorDeskPlacements + data.SeatedCodersCount);
                data.ElevatorRepaired = false; data.SeatedCodersCount = 0;
                data.FreeWifiBaitActive = false; data.FreeWifiBaitTimer = 0f;
                data.Floor1Frogs = null; data.Floor1Arrivals = default;
                data.SecurityLevel = data.TechDebt = 0f; data.ProdStability = 100f;
                data.PagerCooldown = data.Co2Cooldown = 0f;
                data.UseFloorEntrance = true;
                BeginLoad(data, true, memoryOnly);
                LanCoopSession.Instance?.BoardLift(nextFloor);
                return true;
            }
            catch (Exception ex)
            {
                CancelPendingLoad();
                Debug.LogWarning($"[GameSaveSystem] Travel failed: {ex.Message}");
                return TravelFailed(PersonalSlotProtected
                    ? LocalizationDB.T("Поездка прервана. Личное сохранение не изменилось.",
                        "Trip interrupted. Your personal save is unchanged.", "行程中断。个人存档未更改。")
                    : LocalizationDB.T("Поездка прервана. Сохранение перед отправлением осталось доступно.",
                        "Travel interrupted. Your departure checkpoint is still available.", "行程中断。出发前的存档仍可用。"));
            }
        }

        public static bool RestoreTravelDeparture()
        {
            var departure = _travelDeparture;
            if (departure == null || !Application.CanStreamedLevelBeLoaded(departure.SceneName)) return false;
            bool memoryOnly = _inMemoryDeparture;
            _travelDeparture = null;
            _inMemoryDeparture = false;
            try { BeginLoad(departure, false, memoryOnly); return true; }
            catch (Exception ex) { Debug.LogWarning("[GameSaveSystem] Departure restore failed: " + ex.Message); return false; }
        }

        private static bool TravelFailed(string reason)
        {
            TravelFailureReason = reason;
            GameStateManager.Instance?.RequestBanner(reason, 4f);
            return false;
        }

        // Invoked after scene Start callbacks, never while old scene objects still exist.
        public static bool ApplyPendingLoad()
        {
            var data = _pendingLoad;
            var gsm = GameStateManager.Instance;
            if (data == null || !gsm || gsm == _loadSource) return false;
            if (gsm.gameObject.scene.name != data.SceneName)
            {
                CancelPendingLoad();
                return false;
            }
            bool commitArrival = _saveAfterArrival;
            // A live host snapshot may already have reached this scene.
            bool receivedWorld = gsm.HasHostWorld;
            bool sharedCopy = receivedWorld && Narrative.FactoryShare.HasCopy(gsm);
            bool guestArrival = _inMemoryRide || receivedWorld;
            _inMemoryRide = false;
            _pendingLoad = null;
            _loadSource = null;
            _saveAfterArrival = false;
            bool modern = data.Version >= 2;
            if (!string.IsNullOrEmpty(data.Language)) LocalizationDB.SetLanguage(data.Language);
            gsm.HasHostWorld = guestArrival;
            gsm.CurrentFloor = Mathf.Max(1, data.CurrentFloor);
            // The report and wallet must refer to the same shift. A team
            // balance accepted before scene Start supersedes the lift snapshot.
            if (!receivedWorld || gsm.CurrentFloor is not (1 or 2 or 3)) gsm.Cash = Mathf.Max(0, data.Cash);
            // Scene Start grants the tools required by this department (net, then soldering iron).
            gsm.OwnedWeaponsMask |= data.OwnedWeaponsMask;
            gsm.OwnedUpgradesMask = data.UpgradesMask;
            CopyArray(data.WeaponSkinMasks, gsm.WeaponSkinMasks);
            CopyArray(data.EquippedWeaponSkins, gsm.EquippedWeaponSkins);
            bool liveLift = gsm.CurrentFloor == 1 && gsm.ReceivedLiftWorld;
            if (!liveLift) gsm.HasElevatorKeycard = data.HasElevatorKeycard;
            gsm.HasGuruAccessChip = data.HasGuruAccessChip;
            gsm.SlotCoupons = Mathf.Max(0, data.SlotCoupons);
            if (!receivedWorld) gsm.FloorSpinSpend = data.FloorSpinSpend;
            if (!liveLift) gsm.ElevatorRepaired = data.ElevatorRepaired && (modern || data.IsFloor2Unlocked);
            gsm.MetVeronika = data.MetVeronika;
            gsm.TriedLobbyLift = data.TriedLobbyLift;
            // On an aborted guest ride an accepted world can beat scene Start.
            // Never mix its wallet with a verdict from the departure checkpoint.
            if (!liveLift)
            {
                gsm.IsFloor2Unlocked = data.IsFloor2Unlocked;
                gsm.BossDefeated = data.BossDefeated || (!modern && data.IsFloor2Unlocked);
                gsm.BossEscapedPursuit = data.BossEscapedPursuit;
                gsm.Verdict = (AgentVerdict)Mathf.Clamp(data.Verdict, 0, 2);
                gsm.VerdictPayout = gsm.Verdict != AgentVerdict.Pending && data.VerdictPayout >= 0
                    ? data.VerdictPayout : (int?)null;
            }
            gsm.TotalCodersSoldToHr = Mathf.Max(0, data.TotalCodersSoldToHr);
            gsm.PriorDeskPlacements = Mathf.Max(0, data.PriorDeskPlacements);
            bool sharedDesks = receivedWorld && gsm.CurrentFloor == 1;
            if (!sharedDesks) gsm.SeatedCodersCount = Mathf.Max(0, data.SeatedCodersCount);
            gsm.PocketFrogCount = Mathf.Max(0, data.PocketFrogCount);
            // The old dollar total is metadata for legacy rarity recovery only.
            gsm.PocketRareFrogs = Mathf.Clamp(data.PocketRareFrogs, 0, gsm.PocketFrogCount);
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
            if (!liveLift)
                gsm.RestoreWifiBait(data.FreeWifiBaitActive, data.FreeWifiBaitTimer, data.ActiveBaitPosition,
                    data.ActiveBaitOrigin, data.ActiveBaitYaw);
            if (gsm.CurrentFloor == 1 && BugFrogManager.Instance)
                BugFrogManager.Instance.RestoreState(data.Floor1Frogs, gsm.PocketFrogCount);
            gsm.RestoreContracts(data.Contracts, sharedDesks);
            gsm.HasStartedShift = true;
            if (FloorThreatDirector.Instance) FloorThreatDirector.Instance.RestoreState(data.Threats);
            var stations = UnityEngine.Object.FindObjectsByType<InteractableStation>(FindObjectsSortMode.None);
            if (data.Stations != null)
                foreach (var station in stations)
                {
                    // An early full F1 packet has already seated this scene's
                    // replicas. Only the unrelated stations belong to departure.
                    if (liveLift && station.Kind is StationKind.GalleyWorkstation or StationKind.WaterCooler) continue;
                    var saved = Array.Find(data.Stations, entry => entry != null && entry.Key == station.SaveKey);
                    if (saved != null) station.RestoreState(saved);
                }
            if (liveLift)
            {
                if (CoopWorldSync.Instance) CoopWorldSync.Instance.FinishEarlyOffice();
                VibeCoderManager.AdoptOffice(gsm);
            }
            else
            {
                // Memory-only travel alone is not proof of a newer roster.
                if (VibeCoderManager.Instance) VibeCoderManager.Instance.RestorePopulation(data.Coders, data.Floor1Arrivals);
                if (data.Stations == null) RestoreLegacySeats(stations, gsm.SeatedCodersCount);
            }
            if (!liveLift && ElevatorBossController.Instance) ElevatorBossController.Instance.RestoreState(data.Boss);
            if (gsm.CurrentFloor == 1 && !liveLift && guestArrival && gsm.Verdict == AgentVerdict.Pending &&
                (gsm.BossDefeated || gsm.BossEscapedPursuit)) gsm.SharedLiftAct = true;
            if (Floor2Director.Instance)
            {
                // Older saves can carry only the top-level pickup flag. Restore the
                // inventory once, before the department reconstructs its encounters.
                if (data.Floor2 == null) Floor2PlungerPickup.RestoreSavedState(data.HasFloor2Plunger);
                else
                {
                    data.Floor2.HasPlunger |= data.HasFloor2Plunger;
                    Floor2Director.Instance.RestoreState(data.Floor2);
                }
            }
            if (CampaignProgress.Active != null && CampaignProgress.Active.FloorIndex == gsm.CurrentFloor &&
                !(receivedWorld && CampaignProgress.Active is Floor3.Floor3Director { HasTeamTasks: true }))
                CampaignProgress.Active.RestoreProgressJson(data.UpperFloorProgress);
            // Only a packet already accepted by this scene supersedes the
            // restored notes. A promoted host's own in-memory ride does not.
            if (receivedWorld)
            {
                Narrative.MeetingMinutes.ReceivedWorld(gsm);
                Narrative.FactoryShare.ReceivedCopy(gsm, sharedCopy);
            }
            var progression = WeaponProgressionState.EnsureInstance();
            if (!string.IsNullOrEmpty(data.WeaponProgressionJson))
                progression.FromJson(data.WeaponProgressionJson);
            else
                progression.InitializeDefaults(); // The singleton survives scene loads; legacy saves predate it.
            RestoreStyleAndMicroGrants(gsm, data.StylePoints, data.MicroGrantsIssued);
            RestoreHubDecorOwnedMask(data.HubDecorOwnedMask);
            foreach (var gate in UnityEngine.Object.FindObjectsByType<QuarantineGateController>(FindObjectsSortMode.None))
                gate.ApplyImmediate(gate.Unlocked(gsm));
            var player = PlayerFPSController.Instance;
            if (player)
            {
                Vector3 position = data.PlayerPos;
                // Keep legal edge positions and the F1 basement. A broken pose belongs at
                // the actual entrance, not clamped inside a perimeter wall or under a floor.
                bool atEntrance = data.UseFloorEntrance || !Finite(position.x) || !Finite(position.y) || !Finite(position.z) ||
                    Mathf.Abs(position.x) > 37.2f || Mathf.Abs(position.z) > 37.2f || position.y < -4f || position.y > 20f;
                if (atEntrance)
                    position = CampaignProgress.Active?.RespawnPosition ?? (Floor2Director.Instance ? Floor2Director.Instance.EntryPosition : PlayerFPSController.LobbyRespawn);
                float yaw = atEntrance ? (gsm.CurrentFloor == 1 ? 84f : 180f) : data.PlayerYaw;
                // Establish badge-adjusted caps before clamping absolute checkpoint
                // values; restoring a badge is not a second equip/heal event.
                player.SyncPassiveVitals(gsm.GetActivePassiveStats());
                player.RestoreSavedPose(position, Finite(yaw) ? yaw : player.CurrentYaw,
                    !atEntrance && Finite(data.PlayerPitch) ? data.PlayerPitch : 0f,
                    Finite(data.PlayerHp) && data.PlayerHp > 0f ? data.PlayerHp : player.MaxHealth,
                    modern && Finite(data.PlayerStamina) ? data.PlayerStamina : player.MaxStamina);
                player.RestoreEquipmentCooldowns(gsm.HasUpgrade(Sidegrade.Pager) ? data.PagerCooldown : 0f,
                    gsm.HasUpgrade(Sidegrade.PortableCo2) ? data.Co2Cooldown : 0f);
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
            GameScreen screen = gsm.CurrentFloor == 4 && CampaignProgress.Active?.FloorFinished == true ? GameScreen.Victory
                : gsm.CurrentFloor > 1 ? GameScreen.Playing : gsm.IsFloor2Unlocked && (gsm.Verdict != AgentVerdict.Pending || !modern)
                ? GameScreen.Victory : (gsm.BossDefeated || gsm.BossEscapedPursuit ? GameScreen.EscapeDossier : GameScreen.Playing);
            gsm.SetScreen(screen, true);
            bool bossActive = (ElevatorBossController.Instance && ElevatorBossController.Instance.IsActive &&
                ElevatorBossController.Instance.State != ElevatorBossState.EscapedPursuit) ||
                (Floor2Director.Instance && Floor2Director.Instance.BossActive) ||
                (gsm.CurrentFloor >= 3 && CampaignHud.Source != null && CampaignHud.Source.BossActive);
            StudioAudioSystem.Instance?.PlayMusic(bossActive
                ? MusicTrack.BossFight : MusicTrack.Office90s);
            // The first ride commits its own transfer snapshot. It isn't a Continue action.
            if (!(commitArrival && CampaignLiftTransition.IsActive && gsm.CurrentFloor == 2))
                gsm.RequestBanner(data.RecoveredFromBackup
                    ? LocalizationDB.T("Загружена резервная копия сохранения.", "Loaded the backup checkpoint.", "已加载备用存档。")
                    : LocalizationDB.T("Сохранение загружено.", "Save loaded."), 2.2f);
            if (commitArrival)
            {
                if (guestArrival || SaveNow())
                {
                    _travelDeparture = null;
                    _inMemoryDeparture = false;
                    OnTravelArrived?.Invoke(gsm.CurrentFloor);
                }
                else TravelFailed(LocalizationDB.T("Этаж загружен, но сохранение прибытия не записалось. Сохрани смену ещё раз.",
                    "Floor loaded, but the arrival checkpoint could not be written. Save your shift again."));
            }
            return true;
        }

        private static void RestoreLegacySeats(InteractableStation[] stations, int count)
        {
            var desks = stations.Where(s => s.Kind == StationKind.GalleyWorkstation).ToArray();
            int missing = Mathf.Max(0, count - desks.Count(s => s.IsOccupied));
            foreach (var station in desks.Where(s => !s.IsOccupied).OrderBy(s => s.SaveKey).Take(missing))
            {
                var npc = new GameObject("VibeCoder_RestoredDesk").AddComponent<VibeCoderNPC>();
                npc.Initialize(0, station.transform.position);
                station.SeatCoder(npc);
            }
        }

        private static void RestoreStyleAndMicroGrants(GameStateManager gsm, float stylePoints, int microGrantsIssued)
        {
            if (gsm == null) return;
            const BindingFlags flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
            float clampedStyle = Mathf.Clamp(stylePoints, 0f, 360f);
            typeof(GameStateManager).GetProperty(nameof(GameStateManager.StylePoints), flags)?.SetValue(gsm, clampedStyle);
            typeof(GameStateManager).GetProperty(nameof(GameStateManager.StyleMultiplier), flags)?.SetValue(gsm, EconomyProgressionConfig.GetStyleMultiplier(clampedStyle));
            typeof(GameStateManager).GetProperty(nameof(GameStateManager.MicroGrantsIssued), flags)?.SetValue(gsm, Mathf.Max(0, microGrantsIssued));
        }

        private static void RestoreHubDecorOwnedMask(int savedMask)
        {
            var decor = HubDecorProgression.Instance;
            if (decor == null || savedMask <= 0) return;
            const BindingFlags flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
            int validMask = savedMask & ((1 << HubDecorProgression.Catalog.Length) - 1);
            int mergedOwned = decor.OwnedMask | validMask;
            int mergedLocked = decor.LockedCycleBonusMask | mergedOwned;
            typeof(HubDecorProgression).GetProperty(nameof(HubDecorProgression.OwnedMask), flags)?.SetValue(decor, mergedOwned);
            typeof(HubDecorProgression).GetProperty(nameof(HubDecorProgression.LockedCycleBonusMask), flags)?.SetValue(decor, mergedLocked);
            typeof(HubDecorProgression).GetProperty(nameof(HubDecorProgression.IsCycleLocked), flags)?.SetValue(decor, mergedLocked != 0);
            typeof(HubDecorProgression).GetMethod("SavePersistentState", flags)?.Invoke(decor, null);
            typeof(HubDecorProgression).GetMethod("RebuildHubPropsIfReceptionPresent", flags)?.Invoke(decor, null);
        }

        private static bool IsCoordinate(JToken token) => token?.Type == JTokenType.Float || token?.Type == JTokenType.Integer;
        private static bool Finite(float value) => !float.IsNaN(value) && !float.IsInfinity(value);
        private static void CopyArray(int[] source, int[] destination)
        {
            Array.Clear(destination, 0, destination.Length);
            if (source != null) Array.Copy(source, destination, Math.Min(source.Length, destination.Length));
        }

        public static void ClearSave()
        {
            try
            {
                File.Delete(SavePath + ".bak");
                File.Delete(SavePath + ".tmp");
                File.Delete(SavePath);
            }
            catch (DirectoryNotFoundException) { /* Fresh profile: no checkpoint directory yet. */ }
            catch (Exception ex) { Debug.LogWarning($"[GameSaveSystem] Clear failed: {ex.Message}"); }
        }
    }
}
