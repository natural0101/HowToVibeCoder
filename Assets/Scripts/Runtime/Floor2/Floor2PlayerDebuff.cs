using HowToVibeCoder.Core;
using HowToVibeCoder.Player;
using UnityEngine;

namespace HowToVibeCoder.Floor2
{
    public sealed class Floor2PlayerDebuff : MonoBehaviour
    {
        private PlayerFPSController _player;
        private float _remaining, _walk, _sprint, _crouch;
        public void Slow(float duration)
        {
            if (!_player) _player = GetComponent<PlayerFPSController>();
            if (_remaining <= 0) { _walk = _player.WalkSpeed; _sprint = _player.SprintSpeed; _crouch = _player.CrouchSpeed; }
            _remaining = Mathf.Max(_remaining, duration);
            _player.WalkSpeed = _walk * .55f; _player.SprintSpeed = _sprint * .55f; _player.CrouchSpeed = _crouch * .55f;
        }
        private void Update() { if (_remaining > 0 && (_remaining -= Time.deltaTime) <= 0) Restore(); }
        private void OnDisable() => Restore();
        private void Restore() { if (_player && _walk > 0) { _player.WalkSpeed = _walk; _player.SprintSpeed = _sprint; _player.CrouchSpeed = _crouch; } _remaining = 0; }
    }
}

