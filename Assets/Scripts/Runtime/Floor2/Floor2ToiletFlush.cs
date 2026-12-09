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

        [SerializeField] private Transform flushButton;
        [SerializeField] private Transform waterDisc;
        [SerializeField] private Vector3 splashOffset = new Vector3(0f, 0.14f, 0f);

        private float _cooldown;
        private float _pulseTimer;
        private Vector3 _buttonRestLocalPos;
        private Vector3 _waterRestLocalScale;
        private bool _buttonRestCaptured;
        private bool _waterRestCaptured;

        public int FlushCount { get; private set; }
        public float CooldownRemaining => _cooldown;

        public void ConfigureReferences(Transform button, Transform water = null)
        {
            flushButton = button;
            waterDisc = water;
            CaptureRestTransforms();
        }

        private void Awake()
        {
            CaptureRestTransforms();
        }

        private void CaptureRestTransforms()
        {
            if (flushButton != null && !_buttonRestCaptured)
            {
                _buttonRestLocalPos = flushButton.localPosition;
                _buttonRestCaptured = true;
            }
            if (waterDisc != null && !_waterRestCaptured)
            {
                _waterRestLocalScale = waterDisc.localScale;
                _waterRestCaptured = true;
            }
        }

        private void Update()
        {
            if (_cooldown > 0f)
                _cooldown = Mathf.Max(0f, _cooldown - Time.deltaTime);

            if (_pulseTimer > 0f)
            {
                _pulseTimer = Mathf.Max(0f, _pulseTimer - Time.deltaTime);
                float normalized = 1f - (_pulseTimer / 1.1f);

                // Brief flush button depress and spring-back
                if (flushButton != null && _buttonRestCaptured)
                {
                    float press = normalized < 0.25f
                        ? Mathf.Sin((normalized / 0.25f) * Mathf.PI)
                        : 0f;
                    flushButton.localPosition = _buttonRestLocalPos + Vector3.down * (0.014f * press);
                }

                // Subtle water swirl/pulse inside the bowl
                if (waterDisc != null && _waterRestCaptured)
                {
                    float wave = Mathf.Sin(normalized * Mathf.PI * 5f) * (1f - normalized);
                    float s = 1f + 0.12f * wave;
                    waterDisc.localScale = new Vector3(
                        _waterRestLocalScale.x * s,
                        _waterRestLocalScale.y,
                        _waterRestLocalScale.z * s);
                    waterDisc.Rotate(Vector3.up, 320f * Time.deltaTime, Space.Self);
                }

                if (_pulseTimer <= 0f)
                {
                    if (flushButton != null && _buttonRestCaptured)
                        flushButton.localPosition = _buttonRestLocalPos;
                    if (waterDisc != null && _waterRestCaptured)
                        waterDisc.localScale = _waterRestLocalScale;
                }
            }
        }

        public bool CanInteract()
        {
            if (_cooldown > 0f) return false;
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

            CaptureRestTransforms();
            _cooldown = FlushCooldownSeconds;
            _pulseTimer = 1.1f;
            FlushCount++;

            Vector3 splashPos = transform.position + splashOffset;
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
