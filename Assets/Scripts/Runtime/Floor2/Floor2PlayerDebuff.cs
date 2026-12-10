using HowToVibeCoder.Core;
using HowToVibeCoder.Player;
using UnityEngine;
using UnityEngine.UI;

namespace HowToVibeCoder.Floor2
{
    public sealed class Floor2PlayerDebuff : MonoBehaviour
    {
        private const float SpeedFactor = .55f;
        private PlayerFPSController _player;
        private float _remaining;
        private float _walk, _sprint, _crouch;
        private string _message;
        private Canvas _glowCanvas;
        private RawImage _glow;
        private Texture2D _glowMask;

        public void Slow(float duration)
        {
            if (!isActiveAndEnabled || !(duration > 0f) || float.IsInfinity(duration)) return;
            if (!_player && !TryGetComponent(out _player)) return;
            var game = GameStateManager.Instance;
            if (_player.IsDowned || (game && game.CurrentScreen != GameScreen.Playing)) return;

            if (_remaining > 0f)
            {
                _remaining = Mathf.Max(_remaining, duration);
                return;
            }

            _walk = _player.WalkSpeed;
            _sprint = _player.SprintSpeed;
            _crouch = _player.CrouchSpeed;
            _player.WalkSpeed = _walk * SpeedFactor;
            _player.SprintSpeed = _sprint * SpeedFactor;
            _player.CrouchSpeed = _crouch * SpeedFactor;
            _remaining = duration;
            if (!_glowCanvas) CreateGlow();
            UpdateGlow();
            _message = LocalizationDB.T("Луч замедлил движение", "Slowed by the beam", "被光束击中，移动减速");
            game?.RequestBanner(_message, duration);
        }

        private void Update()
        {
            if (_remaining <= 0f) return;
            var game = GameStateManager.Instance;
            if (!_player || _player.IsDowned || (game && (game.CurrentScreen == GameScreen.Knockout ||
                game.CurrentScreen == GameScreen.MainMenu || game.CurrentScreen == GameScreen.Victory)))
            {
                Restore();
                return;
            }
            if (game && game.CurrentScreen != GameScreen.Playing)
            {
                _glowCanvas.enabled = false;
                return;
            }
            if (Time.deltaTime >= _remaining) Restore();
            else
            {
                _remaining -= Time.deltaTime;
                UpdateGlow();
            }
        }

        private void CreateGlow()
        {
            const int size = 96;
            _glowMask = new Texture2D(size, size, TextureFormat.RGBA32, false)
                { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float nx = (2f * x / (size - 1)) - 1f;
                float ny = (2f * y / (size - 1)) - 1f;
                float edge = 1f - (1f - nx * nx) * (1f - ny * ny);
                float halo = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.57f, 1f, edge));
                pixels[y * size + x] = new Color(.15f + .5f * halo, .72f + .26f * halo, 1f, halo * halo);
            }
            _glowMask.SetPixels32(pixels);
            _glowMask.Apply(false, true);

            var root = new GameObject("HR Slow Glow", typeof(Canvas));
            root.transform.SetParent(transform, false);
            _glowCanvas = root.GetComponent<Canvas>();
            _glowCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _glowCanvas.sortingOrder = -1; // Keep the HUD and damage flash above the glow.
            if (_player.PlayerCamera) _glowCanvas.targetDisplay = _player.PlayerCamera.targetDisplay;
            _glow = new GameObject("Edge Glow", typeof(RawImage)).GetComponent<RawImage>();
            _glow.rectTransform.SetParent(root.transform, false);
            _glow.rectTransform.anchorMin = Vector2.zero;
            _glow.rectTransform.anchorMax = Vector2.one;
            _glow.rectTransform.offsetMin = Vector2.zero;
            _glow.rectTransform.offsetMax = Vector2.zero;
            _glow.texture = _glowMask;
            _glow.raycastTarget = false;
        }

        private void UpdateGlow()
        {
            _glowCanvas.enabled = true;
            float pulse = .38f + .055f * Mathf.Sin(Time.time * 6f);
            _glow.color = new Color(1f, 1f, 1f, pulse * Mathf.Clamp01(_remaining / .35f));
        }

        private void OnDisable() => Restore();

        private void OnDestroy()
        {
            if (_glowCanvas) Destroy(_glowCanvas.gameObject);
            if (_glowMask) Destroy(_glowMask);
        }

        private void Restore()
        {
            if (_remaining <= 0f) return;
            _remaining = 0f;
            if (_glowCanvas) _glowCanvas.enabled = false;
            if (_player)
            {
                // Reset only values still owned by this effect, not a later speed override.
                if (_player.WalkSpeed == _walk * SpeedFactor) _player.WalkSpeed = _walk;
                if (_player.SprintSpeed == _sprint * SpeedFactor) _player.SprintSpeed = _sprint;
                if (_player.CrouchSpeed == _crouch * SpeedFactor) _player.CrouchSpeed = _crouch;
            }
            HowToVibeCoder.UI.GameUIManager.Instance?.DismissBannerIfCurrent(_message);
            _message = null;
        }
    }
}

