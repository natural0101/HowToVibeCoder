using HowToVibeCoder.Audio;
using HowToVibeCoder.Core;
using HowToVibeCoder.VFX;
using UnityEngine;

namespace HowToVibeCoder.Floor2
{
    /// <summary>
    /// Interactive flushable toilet inside the Floor 2 Restroom stalls.
    /// Plays flush water SFX, spawns splash VFX, animates the flush button & water pulse,
    /// and shows a witty short 90s-hero/corporate banner with a 3.5s cooldown.
    /// </summary>
    public sealed class Floor2ToiletFlush : MonoBehaviour, IInteractable
    {
        public const float FlushCooldownSeconds = 3.5f;
        private const float PulseDuration = 1.1f;

        [SerializeField] private Transform flushButton;
        [SerializeField] private Transform waterDisc;
        [SerializeField] private Vector3 splashOffset = new Vector3(0f, 0.14f, 0f);

        private double _cooldownEndsAt;
        private float _pulseTimer;
        private Vector3 _buttonRestLocalPos;
        private Vector3 _waterRestLocalScale;
        private Quaternion _waterRestRotation;
        private LineRenderer _foam;
        private MaterialPropertyBlock _foamTint;
        private static readonly int BaseColor = Shader.PropertyToID("_BaseColor");

        public int FlushCount { get; private set; }
        public float CooldownRemaining => Mathf.Max(0f, (float)(_cooldownEndsAt - Time.timeAsDouble));

        public void ConfigureReferences(Transform button, Transform water = null)
        {
            StopPulse();
            flushButton = button;
            waterDisc = water;
        }

        private void OnDisable()
        {
            StopPulse();
        }

        private void OnDestroy()
        {
            if (_foam != null) Destroy(_foam.gameObject);
        }

        private void PrepareFoam()
        {
            if (_foam != null && _foam.transform.parent == waterDisc) return;
            if (!waterDisc.TryGetComponent<Renderer>(out var surface) || surface.sharedMaterial == null) return;
            if (_foam == null)
            {
                _foam = new GameObject("Flush foam").AddComponent<LineRenderer>();
                _foamTint = new MaterialPropertyBlock();
                _foam.useWorldSpace = false;
                _foam.alignment = LineAlignment.View;
                _foam.generateLightingData = true;
                _foam.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                _foam.receiveShadows = false;
                _foam.widthCurve = AnimationCurve.Linear(0f, 1f, 1f, 0.125f);
                _foam.numCapVertices = 2;
                _foam.positionCount = 32;
                for (int i = 0; i < _foam.positionCount; i++)
                {
                    float u = i / (float)(_foam.positionCount - 1);
                    float angle = u * Mathf.PI * 2.4f;
                    float radius = Mathf.Lerp(0.35f, 0.055f, u);
                    _foam.SetPosition(i, new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * radius);
                }
            }
            _foam.transform.SetParent(waterDisc, false);
            // The baked water cylinder is two local units high; keep the foam just above its top.
            _foam.transform.localPosition = Vector3.up * 1.5f;
            _foam.gameObject.layer = waterDisc.gameObject.layer;
            _foam.sharedMaterial = surface.sharedMaterial;
            _foam.sortingOrder = surface.sortingOrder + 1;
            _foam.enabled = false;
        }

        private void StopPulse()
        {
            if (_pulseTimer <= 0f) return;
            _pulseTimer = 0f;
            if (_foam != null) _foam.enabled = false;
            if (flushButton != null)
                flushButton.localPosition = _buttonRestLocalPos;
            if (waterDisc != null)
            {
                waterDisc.localScale = _waterRestLocalScale;
                waterDisc.localRotation = _waterRestRotation;
            }
        }

        private void Update()
        {
            if (_pulseTimer <= 0f || Time.deltaTime <= 0f) return;
            if (Time.deltaTime >= _pulseTimer)
            {
                StopPulse();
                return;
            }

            _pulseTimer -= Time.deltaTime;
            float t = 1f - _pulseTimer / PulseDuration;
            if (flushButton != null)
            {
                float press = Mathf.Sin(Mathf.Clamp01(t / 0.25f) * Mathf.PI);
                flushButton.localPosition = _buttonRestLocalPos + Vector3.down * (0.014f * press * press);
            }
            if (waterDisc != null)
            {
                float drain = Mathf.Sin(t * Mathf.PI);
                float scale = 1f - 0.06f * drain * drain;
                waterDisc.localScale = new Vector3(_waterRestLocalScale.x * scale, _waterRestLocalScale.y, _waterRestLocalScale.z * scale);
                float turn = Mathf.SmoothStep(0f, 720f, t);
                waterDisc.localRotation = _waterRestRotation * Quaternion.AngleAxis(turn, Vector3.up);
                if (_foam != null && _foam.transform.parent == waterDisc)
                {
                    float fade = Mathf.SmoothStep(0f, 1f, t / 0.18f)
                        * Mathf.SmoothStep(1f, 0f, Mathf.InverseLerp(0.4f, 1f, t));
                    _foam.transform.localScale = Vector3.one * Mathf.SmoothStep(1f, 0.35f, t);
                    _foam.widthMultiplier = 0.032f * fade;
                    _foamTint.SetColor(BaseColor, new Color(0.87f, 0.96f, 1f, 0.8f * fade));
                    _foam.SetPropertyBlock(_foamTint);
                    _foam.enabled = true;
                }
            }
        }

        public bool CanInteract()
        {
            if (!enabled || !gameObject.activeInHierarchy || CooldownRemaining > 0f) return false;
            var gsm = GameStateManager.Instance;
            return gsm == null || gsm.CurrentScreen == GameScreen.Playing;
        }

        public string GetPromptText()
        {
            return LocalizationDB.T(
                "[E] Смыть унитаз",
                "[E] Flush toilet",
                "[E] 冲马桶");
        }

        public void Interact(GameObject interactor)
        {
            if (!CanInteract()) return;

            if (flushButton != null)
                _buttonRestLocalPos = flushButton.localPosition;
            if (waterDisc != null)
            {
                _waterRestLocalScale = waterDisc.localScale;
                _waterRestRotation = waterDisc.localRotation;
                if (Application.isPlaying) PrepareFoam();
            }
            _cooldownEndsAt = Time.timeAsDouble + FlushCooldownSeconds;
            _pulseTimer = PulseDuration;
            FlushCount++;

            Vector3 splashPos = waterDisc != null ? waterDisc.position : transform.position + splashOffset;
            StudioAudioSystem.Instance?.PlaySfx("toilet_flush", 0.9f, 0.72f);
            CombatJuiceVFX.Instance?.SpawnWaterSplash(splashPos, Vector3.up);

            GameStateManager.Instance?.RequestBanner(
                LocalizationDB.T(
                    "Смыв работает. Хоть что-то в этом офисе не на вайбкоде.",
                    "Flush works. At least something in this office isn't vibe-coded.",
                    "冲水正常。这办公室里总算有样东西不是靠氛围编程写的。"),
                3.5f);
        }
    }
}
