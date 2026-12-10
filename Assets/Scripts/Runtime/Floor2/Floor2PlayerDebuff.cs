using HowToVibeCoder.Core;
using HowToVibeCoder.Player;
using UnityEngine;

namespace HowToVibeCoder.Floor2
{
    public sealed class Floor2PlayerDebuff : MonoBehaviour
    {
        private const float SpeedFactor = .55f;
        private PlayerFPSController _player;
        private float _remaining;
        private float _walk, _sprint, _crouch;
        private string _message;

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
            if (game && game.CurrentScreen != GameScreen.Playing) return;
            if (Time.deltaTime >= _remaining) Restore();
            else _remaining -= Time.deltaTime;
        }

        private void OnDisable() => Restore();

        private void Restore()
        {
            if (_remaining <= 0f) return;
            _remaining = 0f;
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

