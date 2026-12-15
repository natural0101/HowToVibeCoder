using System.Collections.Generic;
using HowToVibeCoder.Entities;
using UnityEngine;

namespace HowToVibeCoder.VFX
{
    // The wind-up toy snaps out of its crouch, banks once and dives below the
    // player's eye line. The key catches the light on the upward beat.
    internal sealed class FrogCatchFlight : MonoBehaviour
    {
        private Camera _camera;
        private List<Material> _materials;
        private Vector3 _start, _scale;
        private Quaternion _rotation;
        private Color _tint;
        private float _startTime;
        private bool _glinted;
        private FrogClockwork _clockwork;

        internal static bool TryLaunch(Transform visual, Color tint, List<Material> materials)
        {
            if (!Application.isPlaying || !visual.gameObject.activeInHierarchy) return false;
            var camera = Camera.main;
            if (!camera || camera.orthographic) return false;
            var clock = visual.GetComponentInChildren<FrogClockwork>();
            Vector3 centre = clock ? clock.transform.TransformPoint(Vector3.up*.085f) : visual.position + Vector3.up*.06f;
            var screen = camera.WorldToViewportPoint(centre);
            if (screen.z < .45f || screen.z > 5f || screen.x < -.1f || screen.x > 1.1f ||
                screen.y < -.1f || screen.y > 1.1f) return false;

            visual.SetParent(null, true);
            var flight = visual.gameObject.AddComponent<FrogCatchFlight>();
            flight._camera = camera;
            flight._materials = materials;
            flight._tint = tint;
            flight._start = visual.position;
            flight._rotation = visual.rotation;
            flight._scale = visual.localScale;
            flight._startTime = Time.time;
            flight._clockwork = clock;
            if (flight._clockwork) flight._clockwork.Takeoff(0f);
            return true;
        }

        private void LateUpdate()
        {
            // Esc changes the screen in Update, after the frame clock has
            // advanced. Do not spend that tick on either side of the pause.
            if (Time.timeScale <= 0f)
            {
                _startTime = Mathf.Min(Time.time, _startTime + Time.deltaTime);
                return;
            }
            float age = Time.time - _startTime;
            if (age >= .36f || !_camera || !_camera.isActiveAndEnabled)
            {
                Destroy(gameObject);
                return;
            }

            // Work in world space so the pickup leaves the floor it was actually on.
            // A moving end point follows a strafing player, but the launch stays put.
            float t = Mathf.Clamp01((age - .045f) / .315f);
            var eye = _camera.transform;
            var pocket = _camera.ViewportToWorldPoint(new Vector3(.64f, -.13f, .66f));
            float arc = 4f * t * (1f - t);
            float rise = Mathf.Clamp(Vector3.Distance(_start, pocket) * .32f, .24f, .55f);
            Vector3 position = Vector3.Lerp(_start, pocket, t * (.45f + .55f * t))
                + (Vector3.up * rise - eye.right * .065f) * arc;
            Quaternion bank = Quaternion.AngleAxis(-18f * arc, eye.forward)
                * Quaternion.AngleAxis(Mathf.Lerp(-13f, 33f, t) * arc, eye.right);
            // Lead with the eyes. Otherwise a retreating toy flies backwards
            // and the player only sees its winding key during the catch.
            Vector3 toPlayer = eye.position - _start;
            toPlayer.y = Mathf.Min(toPlayer.y, .52f * Vector3.ProjectOnPlane(toPlayer, Vector3.up).magnitude);
            Quaternion face = toPlayer.sqrMagnitude > .001f ? Quaternion.LookRotation(toPlayer) : _rotation;
            transform.SetPositionAndRotation(position, bank * Quaternion.Slerp(_rotation, face,
                Mathf.SmoothStep(0f, 1f, t / .53f)));

            float spring = Mathf.Lerp(1f, .78f, Mathf.Clamp01(age / .045f));
            spring = Mathf.Lerp(spring, 1.18f, Mathf.SmoothStep(0f, 1f, t / .22f));
            spring = Mathf.Lerp(spring, 1f, Mathf.SmoothStep(0f, 1f, (t - .22f) / .23f));
            if (_clockwork)
            {
                _clockwork.Pocket(age, t, Time.deltaTime);
                spring = 1f; // Real joints compress, not the metal key and eyes.
            }
            float radial = 1f / Mathf.Sqrt(spring);
            float tuck = 1f - Mathf.SmoothStep(0f, 1f, (t - .24f) / .76f);
            transform.localScale = Vector3.Scale(_scale,
                new Vector3(radial, spring, radial)) * tuck;

            if (!_glinted && t >= .18f)
            {
                _glinted = true;
                var key = _clockwork ? _clockwork.transform.TransformPoint(new Vector3(0,.141f,-.032f))
                    : position + transform.up * .07f;
                CombatJuiceVFX.Instance?.EmitCatchGlints(key, _tint);
            }
        }

        private void OnDestroy()
        {
            if (_materials == null) return;
            foreach (var material in _materials)
                if (material) Destroy(material);
        }
    }
}
