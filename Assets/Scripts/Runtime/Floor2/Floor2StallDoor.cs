using HowToVibeCoder.Audio;
using HowToVibeCoder.Core;
using UnityEngine;

namespace HowToVibeCoder.Floor2
{
    /// <summary>
    /// Interactive swinging restroom stall door for Floor 2 WC stalls.
    /// Allows the player to open/close any stall with [E] so all 3 flushable toilets are reachable.
    /// </summary>
    public sealed class Floor2StallDoor : MonoBehaviour, IInteractable
    {
        [SerializeField] private Transform pivot;
        [SerializeField] private float closedYaw = 0f;
        [SerializeField] private float openYaw = -82f;
        [SerializeField] private bool isOpen;
        [SerializeField] private float swingSpeed = 7.5f;

        private float _currentYaw;
        private float _yawVelocity;

        public bool IsOpen => isOpen;

        public void Configure(Transform doorPivot, bool startOpen, float openAngleDeg = -82f)
        {
            pivot = doorPivot;
            closedYaw = 0f;
            openYaw = openAngleDeg;
            isOpen = startOpen;
            SnapToTarget();
        }

        private void Awake()
        {
            if (pivot == null) pivot = transform.parent;
            SnapToTarget();
        }

        private void OnDisable()
        {
            if (Application.isPlaying)
                SnapToTarget();
        }

        private void SnapToTarget()
        {
            _yawVelocity = 0f;
            _currentYaw = isOpen ? openYaw : closedYaw;
            if (pivot != null)
                pivot.localRotation = Quaternion.Euler(0f, _currentYaw, 0f);
        }

        private void Update()
        {
            if (pivot == null || Time.deltaTime <= 0f) return;
            float target = isOpen ? openYaw : closedYaw;
            if (_currentYaw == target && _yawVelocity == 0f) return;

            // A critically damped hinge keeps its momentum on reversal and closes more softly.
            float dt = Time.deltaTime;
            float response = Mathf.Max(0.01f, swingSpeed) * (isOpen ? 1.6f : 1.3f);
            float offset = _currentYaw - target;
            float slope = _yawVelocity + response * offset;
            float decay = Mathf.Exp(-response * dt);
            _currentYaw = target + (offset + slope * dt) * decay;
            _yawVelocity = (_yawVelocity - response * slope * dt) * decay;
            if (Mathf.Abs(_currentYaw - target) < 0.05f && Mathf.Abs(_yawVelocity) < 1f)
                SnapToTarget();
            else
                pivot.localRotation = Quaternion.Euler(0f, _currentYaw, 0f);
        }

        public bool CanInteract()
        {
            if (!enabled || !gameObject.activeInHierarchy || pivot == null) return false;
            var gsm = GameStateManager.Instance;
            return gsm == null || gsm.CurrentScreen == GameScreen.Playing;
        }

        public string GetPromptText()
        {
            return isOpen
                ? LocalizationDB.T("[E] Закрыть кабинку", "[E] Close stall", "[E] 关隔间门")
                : LocalizationDB.T("[E] Открыть кабинку", "[E] Open stall", "[E] 开隔间门");
        }

        public void Interact(GameObject interactor)
        {
            if (!CanInteract()) return;
            isOpen = !isOpen;
            StudioAudioSystem.Instance?.PlaySfx("ui_click", 0.55f, isOpen ? 1.05f : 0.85f);
            if (!Application.isPlaying)
                SnapToTarget();
        }
    }
}
