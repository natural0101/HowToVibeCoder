using HowToVibeCoder.Audio;
using UnityEngine;

namespace HowToVibeCoder.Core
{
    public enum QuarantineZone { West, East, North }

    public sealed class QuarantineGateController : MonoBehaviour
    {
        public QuarantineZone Zone;
        public Transform[] Leaves;
        public Light[] StatusLights;
        public Material LockedLens, OpenLens;
        public GameObject[] ClearedSigns;
        private Vector3[] _closed;
        private Collider[] _solids;
        private float _travel;
        private bool _playedOpenSfx;
        public bool IsOpen => _travel >= 1f;

        public bool Unlocked(GameStateManager state) => state && (Zone switch
        {
            QuarantineZone.West => state.WestUnlocked,
            QuarantineZone.East => state.EastUnlocked,
            QuarantineZone.North => state.NorthUnlocked,
            _ => false
        });

        public void ForceOpenImmediate() => ApplyImmediate(true);

        public void ApplyImmediate(bool unlocked)
        {
            _playedOpenSfx = unlocked;
            _travel = unlocked ? 1f : 0f;
            ApplyPose();
            SetClearSignal(IsOpen);
        }

        private void Awake()
        {
            if (Leaves?.Length > 0) CacheLeaves();
        }

        private void Start()
        {
            ApplyPose();
            SetClearSignal(IsOpen);
        }

        private void CacheLeaves()
        {
            if (_closed != null) return;
            _closed = new Vector3[Leaves.Length];
            _solids = new Collider[Leaves.Length];
            for (int i = 0; i < Leaves.Length; i++)
            {
                if (!Leaves[i]) continue;
                _closed[i] = Leaves[i].localPosition;
                _solids[i] = Leaves[i].GetComponent<Collider>();
            }
        }

        private void Update()
        {
            var state = GameStateManager.Instance;
            if (!state) return;
            bool unlocked = Unlocked(state);
            float target = unlocked ? 1f : 0f;
            if (_travel == target || Time.deltaTime <= 0f) return;
            bool wasOpen = IsOpen;
            if (unlocked && !_playedOpenSfx && Leaves?.Length > 0)
            {
                Transform nearest = null;
                var listener = Camera.main;
                Vector3 origin = listener ? listener.transform.position : transform.position;
                float nearestDistance = float.PositiveInfinity;
                foreach (var leaf in Leaves)
                {
                    if (!leaf) continue;
                    float distance = (leaf.position - origin).sqrMagnitude;
                    if (distance >= nearestDistance) continue;
                    nearest = leaf;
                    nearestDistance = distance;
                }
                if (nearest) StudioAudioSystem.Instance?.PlaySfxAtPoint("door_slide", nearest.position, .9f, 1f);
            }
            _playedOpenSfx = unlocked;
            _travel = Mathf.MoveTowards(_travel, target, Time.deltaTime * 1.25f);
            ApplyPose();
            if (wasOpen != IsOpen) SetClearSignal(IsOpen);
        }

        private void ApplyPose()
        {
            if (Leaves == null || Leaves.Length == 0) return;
            CacheLeaves();
            float height = Mathf.SmoothStep(0f, 3.7f, _travel);
            for (int i = 0; i < Leaves.Length; i++)
            {
                if (!Leaves[i]) continue;
                Leaves[i].localPosition = _closed[i] + Vector3.up * height;
                Leaves[i].gameObject.SetActive(!IsOpen);
                if (_solids[i]) _solids[i].enabled = !IsOpen;
            }
        }

        private void SetClearSignal(bool clear)
        {
            if (ClearedSigns != null)
                foreach (var sign in ClearedSigns)
                    if (sign) sign.SetActive(clear);
            if (StatusLights != null)
                foreach (var lamp in StatusLights)
                {
                    if (!lamp) continue;
                    lamp.color = clear ? Color.green : Color.red;
                    var lens = lamp.GetComponentInChildren<MeshRenderer>();
                    if (lens) lens.sharedMaterial = clear ? OpenLens : LockedLens;
                }
        }
    }
}
