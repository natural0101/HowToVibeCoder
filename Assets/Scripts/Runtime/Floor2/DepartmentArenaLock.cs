using System.Collections.Generic;
using HowToVibeCoder.Coop;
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
        readonly List<Bounds> partyCapsules = new List<Bounds>(LanCoopSession.MaxPlayers);
        public bool IsSealed => GatesAtEnd(false);
        public bool IsClosing => pending;
        bool BossActive => Max ? Max.Active : Leviathan ? Leviathan.Active : Warden && Warden.Active;
        bool BossDefeated => Max ? Max.Defeated : Leviathan ? Leviathan.Defeated : Warden && Warden.Defeated;
        bool Valid { get { if (Footprint == null || Footprint.Length < 3 || Gates == null || Gates.Length == 0) return false; foreach (var gate in Gates) if (!gate || !gate.IsValid) return false; return Max || Leviathan || Warden; } }

        bool GatesAtEnd(bool open)
        {
            if (Gates == null || Gates.Length == 0) return false;
            foreach (var gate in Gates)
                if (!gate || !(open ? gate.IsOpen : gate.IsClosed)) return false;
            return true;
        }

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
            if (!g || g.CurrentScreen != GameScreen.Playing || !player || player.IsDowned || !Valid) return;
            if (!CollectPartyBoundsAndCheckInside(player) || Occupied())
            {
                var session = LanCoopSession.Instance;
                g.RequestBanner(session && session.RemoteAvatars.Count > 0
                    ? LocalizationDB.T("Вся команда должна войти на арену и отойти от створок.", "Everyone must enter the arena and stand clear of the doors.", "所有队员都必须进入竞技场并远离门扇。")
                    : LocalizationDB.T("Войди на арену и отойди от створок.", "Enter the arena and stand clear of the doors.", "请进入竞技场并远离门扇。"), 3f);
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

        CharacterController PlayerCapsule(PlayerFPSController player)
        {
            if (cachedPlayer != player)
            {
                cachedPlayer = player;
                cachedCapsule = player.GetComponent<CharacterController>();
            }
            return cachedCapsule;
        }

        // Only spawned partners participate; a reserved lobby slot has no body to lock out.
        bool CollectPartyBoundsAndCheckInside(PlayerFPSController player)
        {
            partyCapsules.Clear();
            var local = PlayerCapsule(player);
            if (local && local.enabled) partyCapsules.Add(local.bounds);
            bool inside = Contains(player.transform.position);
            var session = LanCoopSession.Instance;
            if (!session || session.RemoteAvatars.Count == 0) return inside;
            foreach (var partner in session.RemoteAvatars)
            {
                if (!partner || !partner.isActiveAndEnabled || partner.gameObject.scene != gameObject.scene) continue;
                inside &= Contains(partner.transform.position);
                if (partner.TryGetComponent(out CapsuleCollider body) && body.enabled) partyCapsules.Add(body.bounds);
            }
            return inside;
        }

        bool Occupied()
        {
            foreach (var gate in Gates)
                foreach (var capsule in partyCapsules)
                    if (gate.Occupied(capsule)) return true;
            return false;
        }

        void Awake()
        {
            if (Gates == null) return;
            bool moved = false;
            foreach (var gate in Gates)
                if (gate) moved |= gate.SetPose(1f);
            if (moved) Physics.SyncTransforms();
        }

        void Update()
        {
            var g = GameStateManager.Instance;
            var player = PlayerFPSController.Instance;
            if (!g || !player || !Valid) return;
            bool active = BossActive;
            bool ended = wasActive && !active;
            wasActive = active;
            bool playing = g.CurrentScreen == GameScreen.Playing;
            bool knockout = g.CurrentScreen == GameScreen.Knockout;
            if (knockout || player.IsDowned || ended) pending = false;
            if (!playing && !knockout && !restorePending && !ended) return;
            if (!pending && !active && !restorePending && GatesAtEnd(true)) return;

            bool inside = CollectPartyBoundsAndCheckInside(player);
            // Touching a sealed gate from inside is not an exit request. A respawn or a
            // late arrival outside is: reopen, then seal again only after everyone is clear.
            bool close = (pending || active) && !knockout && !player.IsDowned && inside &&
                ((active && IsSealed && !restorePending) || !Occupied());
            if (!close) pending = false;
            float dt = knockout ? Time.unscaledDeltaTime : Time.deltaTime;
            if (restorePending || (ended && !playing)) dt = float.PositiveInfinity;
            restorePending = false;
            bool moved = false;
            foreach (var gate in Gates) moved |= gate.Advance(!close, dt, partyCapsules);
            if (moved) Physics.SyncTransforms();
            if (pending && IsSealed)
            {
                pending = false;
                if (Max)
                {
                    // Present all three monitor wings to the player during the descent.
                    Vector3 facing = player.transform.position - Max.transform.position;
                    facing.y = 0f;
                    if (facing.sqrMagnitude > .01f) Max.transform.rotation = Quaternion.LookRotation(facing);
                    Max.BeginEncounter();
                }
                else if (Leviathan) Leviathan.BeginEncounter();
                else if (Warden) Warden.BeginEncounter();
                wasActive = BossActive;
            }
        }
    }
}
