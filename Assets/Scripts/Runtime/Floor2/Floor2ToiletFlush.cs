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

        private void StopPulse()
        {
            if (_pulseTimer <= 0f) return;
            _pulseTimer = 0f;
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
                float wave = Mathf.Sin(t * Mathf.PI * 2f);
                float scale = 1f - 0.12f * wave * wave * (1f - t);
                waterDisc.localScale = new Vector3(_waterRestLocalScale.x * scale, _waterRestLocalScale.y, _waterRestLocalScale.z * scale);
                float turn = Mathf.SmoothStep(0f, 360f, t);
                waterDisc.localRotation = _waterRestRotation * Quaternion.AngleAxis(turn, Vector3.up);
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
