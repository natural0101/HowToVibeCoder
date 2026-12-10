using System.Linq;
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
        private (Light lamp, MeshRenderer lens)[] _indicators;
        private MaterialPropertyBlock _sweepTint;
        private static readonly int BaseColor = Shader.PropertyToID("_BaseColor");
        private static readonly Color MovingAmber = new Color(1f, .52f, .045f);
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
            ApplySignals();
        }

        private void Awake()
        {
            if (Leaves?.Length > 0) CacheLeaves();
        }

        private void Start()
        {
            ApplyPose();
            ApplySignals();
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
            ApplySignals();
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

        private void ApplySignals()
        {
            bool clear = IsOpen;
            if (ClearedSigns != null)
                foreach (var sign in ClearedSigns)
                    if (sign && sign.activeSelf != clear) sign.SetActive(clear);
            if (StatusLights == null) return;
            // North spans X; the wing interlocks run along Z. Builder order is not spatial.
            _indicators ??= StatusLights.Where(lamp => lamp)
                .OrderBy(lamp => Zone == QuarantineZone.North ? lamp.transform.localPosition.x : lamp.transform.localPosition.z)
                .Select(lamp => (lamp, lamp.GetComponentInChildren<MeshRenderer>())).ToArray();
            bool moving = _travel > 0f && !clear;
            for (int i = 0; i < _indicators.Length; i++)
            {
                var (lamp, lens) = _indicators[i];
                if (!lamp) continue;
                if (moving)
                {
                    float delay = .65f * i / Mathf.Max(1, _indicators.Length - 1);
                    float sweep = Mathf.SmoothStep(0f, 1f, (_travel - delay) / .35f);
                    lamp.color = Color.Lerp(Color.red, MovingAmber, sweep);
                    if (!lens) continue;
                    _sweepTint ??= new MaterialPropertyBlock();
                    _sweepTint.SetColor(BaseColor, lamp.color);
                    lens.SetPropertyBlock(_sweepTint);
                }
                else
                {
                    lamp.color = clear ? Color.green : Color.red;
                    if (!lens) continue;
                    lens.SetPropertyBlock(null);
                    lens.sharedMaterial = clear ? OpenLens : LockedLens;
                }
            }
        }
    }
}
