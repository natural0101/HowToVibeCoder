using HowToVibeCoder.Core;
using HowToVibeCoder.Floor3;
using HowToVibeCoder.Floor4;
using HowToVibeCoder.Player;
using UnityEngine;

namespace HowToVibeCoder.Floor2
{
    // Scene-authored perimeter and visible gates. Boss state remains the single saved owner.
    public sealed class DepartmentArenaLock : MonoBehaviour
    {
        public HRDirectorBoss Max;
        public MinerLeviathanBoss Leviathan;
        public NDAWardenBoss Warden;
        public DepartmentArenaGate[] Gates;
        public Vector2[] Footprint;
        public float MinimumY = -.5f, MaximumY = 7f;
        bool pending, wasActive, restorePending = true;
        PlayerFPSController cachedPlayer;
        CharacterController cachedCapsule;
        public bool IsSealed { get { if (Gates == null || Gates.Length == 0) return false; foreach (var gate in Gates) if (!gate || !gate.IsClosed) return false; return true; } }
        public bool IsClosing => pending;
        bool BossActive => Max ? Max.Active : Leviathan ? Leviathan.Active : Warden && Warden.Active;
        bool BossDefeated => Max ? Max.Defeated : Leviathan ? Leviathan.Defeated : Warden && Warden.Defeated;
        bool Valid { get { if (Footprint == null || Footprint.Length < 3 || Gates == null || Gates.Length == 0) return false; foreach (var gate in Gates) if (!gate || !gate.IsValid) return false; return Max || Leviathan || Warden; } }

        public bool Contains(Vector3 world)
        {
            Vector3 p = transform.InverseTransformPoint(world);
            if (p.y < MinimumY || p.y > MaximumY || Footprint == null) return false;
            bool inside = false;
            for (int i = 0, j = Footprint.Length - 1; i < Footprint.Length; j = i++)
            {
                Vector2 a = Footprint[i], b = Footprint[j];
                if ((a.y > p.z) != (b.y > p.z) && p.x < (b.x - a.x) * (p.z - a.y) / (b.y - a.y) + a.x) inside = !inside;
            }
            return inside;
        }

        public void RequestStart()
        {
            if (pending || BossActive || BossDefeated) return;
            var g = GameStateManager.Instance;
            var player = PlayerFPSController.Instance;
            if (!g || g.CurrentScreen != GameScreen.Playing || !player || !Valid) return;
            if (!Contains(player.transform.position) || Occupied(player))
            {
                g.RequestBanner(LocalizationDB.T("Войди на арену и отойди от створок.", "Enter the arena and stand clear of the doors.", "请进入竞技场并远离门扇。"), 3f);
                return;
            }
            pending = true;
            restorePending = false;
        }

        public void RestoreAfterLoad()
        {
            // The save system restores player pose after the floor. Inspect it on the next Update.
            pending = false;
            restorePending = true;
        }

        bool Occupied(PlayerFPSController player)
        {
            if (cachedPlayer != player) { cachedPlayer = player; cachedCapsule = player.GetComponent<CharacterController>(); }
            foreach (var gate in Gates) if (gate.Occupied(cachedCapsule)) return true;
            return false;
        }

        void Awake() { SetImmediate(true); }
        void SetImmediate(bool open) { if (Gates != null) foreach (var gate in Gates) if (gate) gate.SetImmediate(open); }
        void Tick(bool open, float dt) { foreach (var gate in Gates) gate.Tick(open, dt); }

        void Update()
        {
            var g = GameStateManager.Instance;
            var player = PlayerFPSController.Instance;
            if (!g || !player || !Valid) return;
            bool active = BossActive;
            bool inside = Contains(player.transform.position);
            if (restorePending)
            {
                // Legacy saves may contain an active boss with the player outside. Allow re-entry,
                // never teleport or close a solid leaf through that saved player.
                SetImmediate(!active || !inside || Occupied(player));
                wasActive = active && IsSealed;
                restorePending = false;
            }
            if (!active && wasActive)
            {
                pending = false;
                wasActive = false;
                if (g.CurrentScreen != GameScreen.Playing) SetImmediate(true);
            }
            if (g.CurrentScreen != GameScreen.Playing) return;
            if (pending && (!inside || Occupied(player))) pending = false;
            bool close = pending || active && (wasActive || inside && !Occupied(player));
            Tick(!close, Time.deltaTime);
            if (active && IsSealed) wasActive = true;
            if (pending && IsSealed)
            {
                pending = false;
                if (Max) Max.BeginEncounter();
                else if (Leviathan) Leviathan.BeginEncounter();
                else if (Warden) Warden.BeginEncounter();
                wasActive = BossActive;
            }
        }
    }
}
