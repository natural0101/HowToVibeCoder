using HowToVibeCoder.Core;
using HowToVibeCoder.Player;
using UnityEngine;

namespace HowToVibeCoder.Floor3
{
    // Local offsets over Kristina's existing Idle. Both LODs share this skeleton.
    [DisallowMultipleComponent]
    public sealed class KristinaBriefingPose : MonoBehaviour
    {
        private enum Joint { Chest, Neck, Head, Shoulder, Upper, Lower, LeftUpper, LeftLower }
        private Floor3Director _floor;
        private Transform[] _bones;
        private Quaternion[] _idle;
        private bool _applied, _desk, _welcomed;
        private const float BriefDuration = 3.94f, DeskDuration = 2.74f;
        private float _time = BriefDuration, _yaw, _pitch;
        private float Duration => _desk ? DeskDuration : BriefDuration;

        public static KristinaBriefingPose Install(Floor3Director floor)
        {
            if (!floor || !floor.EntryAnchor || !floor.EntryAnchor.parent) return null;
            var actor = floor.EntryAnchor.parent.Find("f3_hr_kristina");
            if (!actor) return null;
            if (actor.TryGetComponent<KristinaBriefingPose>(out var existing)) return existing;
            var chest = actor.Find("f3_hr_kristina_Rig/Root/Hips/Spine/Chest");
            if (chest)
            {
                var bones = new[] {
                    chest, chest.Find("Neck"), chest.Find("Neck/Head"),
                    chest.Find("RightShoulder"), chest.Find("RightShoulder/RightUpperArm"),
                    chest.Find("RightShoulder/RightUpperArm/RightLowerArm"),
                    chest.Find("LeftShoulder/LeftUpperArm"), chest.Find("LeftShoulder/LeftUpperArm/LeftLowerArm")
                };
                if (!System.Array.Exists(bones, t => !t))
                {
                    var layer = actor.gameObject.AddComponent<KristinaBriefingPose>();
                    layer._floor = floor;
                    layer._bones = bones;
                    layer._idle = new Quaternion[bones.Length];
                    return layer;
                }
            }
            Debug.LogWarning("Kristina: briefing rig missing; retaining the authored idle.", actor);
            return null;
        }

        // Called by the actual dialogue, not by a restored Briefed flag.
        public void Explain()
        {
            if (_time < Duration) return;
            _desk = false;
            _time = 0f;
        }

        // Undo only the previous additive pass, before Animator sampling. This
        // also prevents accumulating rotations when the animator is paused.
        private void Update() => Restore();
        private void OnDisable() => Restore();
        private void Restore()
        {
            if (!_applied) return;
            for (int i = 0; i < _bones.Length; i++)
                if (_bones[i]) _bones[i].localRotation = _idle[i];
            _applied = false;
        }

        private void Add(Joint joint, Quaternion delta)
        {
            int i = (int)joint;
            _idle[i] = _bones[i].localRotation;
            _bones[i].localRotation = _idle[i] * delta;
        }

        private float Ease(float a, float b) => Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(a, b, _time));
        private float Beat(float start, float hold, float release, float end) => Ease(start, hold) * Ease(end, release);

        private void LateUpdate()
        {
            if (!_floor || _bones == null) return;
            var game = GameStateManager.Instance;
            float dt = game && game.CurrentScreen == GameScreen.Playing ? Time.deltaTime : 0f;
            _time = Mathf.Min(Duration, _time + dt);
            var player = PlayerFPSController.Instance;
            var camera = player ? player.PlayerCamera : null;
            var eyes = _bones[(int)Joint.Head].position + transform.up * .092f;
            var guest = camera ? transform.InverseTransformDirection(camera.transform.position - eyes) : Vector3.zero;
            float distance = guest.magnitude;
            float angle = Mathf.Atan2(guest.x, guest.z) * Mathf.Rad2Deg;
            float slope = -Mathf.Atan2(guest.y, new Vector2(guest.x, guest.z).magnitude) * Mathf.Rad2Deg;
            float interest = Mathf.InverseLerp(90f, 43f, Mathf.Abs(angle)) * Mathf.InverseLerp(7f, 3f, distance);
            float follow = 1f - Mathf.Exp(-5f * dt);
            _yaw = Mathf.Lerp(_yaw, Mathf.Clamp(angle, -35f, 35f) * interest, follow);
            _pitch = Mathf.Lerp(_pitch, Mathf.Clamp(slope, -9f, 14f) * interest, follow);

            // A shorter, lower gesture on the return trip. Do not start it from
            // behind her, repeat it at the desk or interrupt the briefing.
            if (distance > 7f) _welcomed = false;
            if (dt > 0f && camera && !_welcomed && _time >= Duration && distance < 4.8f &&
                Mathf.Abs(angle) < 104f && _floor.PowerOnline && _floor.CoolingMask == 7 && !_floor.FeedOnline)
            {
                _desk = _welcomed = true;
                _time = 0f;
            }
            if (_time >= Duration && Mathf.Abs(_yaw) + Mathf.Abs(_pitch) < .02f) return;

            // Eyes lead the hand: acknowledge the visitor, indicate the trading
            // rows on her right, sweep towards the server room, then reconnect.
            float nod = Beat(0f, .19f, .23f, .55f);
            float look = _desk ? Beat(.25f, .92f, 1.4f, 2.4f) : Beat(.22f, .96f, 2.41f, 3.24f);
            float show = _desk ? Beat(.36f, 1.17f, 1.76f, 2.74f) : Beat(.34f, 1.17f, 2.72f, 3.94f);
            float bend = _desk ? Beat(.21f, 1.02f, 1.58f, 2.52f) : Beat(.24f, 1.02f, 2.43f, 3.74f);
            float pan = _desk ? 0f : Ease(1.37f, 2.30f);
            float torso = Mathf.Lerp(.22f * _yaw, Mathf.Lerp(16f, 7f, pan), show);
            float target = _desk ? 46f : Mathf.Lerp(46f, 31f, Ease(1.15f, 1.94f));
            float yaw = Mathf.Clamp(Mathf.Lerp(_yaw, target, look) - torso, -31f, 31f);
            float pitch = Mathf.Lerp(_pitch, _desk ? 14f : 1f, look) + 4f * nod;
            Add(Joint.Chest, Quaternion.Euler(show, torso, 0f));
            Add(Joint.Neck, Quaternion.Euler(.62f * pitch, .59f * yaw, 0f));
            Add(Joint.Head, Quaternion.Euler(.38f * pitch, .41f * yaw, .7f * look));

            // In this rig local +Y runs down the arm. Spread the sweep across
            // clavicle and sleeve; the fingers share lower-arm skin weights.
            Add(Joint.Shoulder, Quaternion.Euler(Vector3.Lerp(new Vector3(0, 4, 8), new Vector3(2, -4, 4), pan) * show));
            Add(Joint.Upper, Quaternion.Euler(Vector3.Lerp(new Vector3(8, -12, 14), new Vector3(19, 7, 3), pan) * show));
            Add(Joint.Lower, Quaternion.Euler((_desk ? 41f : 59f) * bend, -5f * show, Mathf.Lerp(10f, 2f, pan) * show)
                * Quaternion.AngleAxis(-12f * bend, Vector3.up));
            Add(Joint.LeftUpper, Quaternion.Euler(4f * show, 0f, -4f * show));
            Add(Joint.LeftLower, Quaternion.Euler(7f * show, 0f, 0f));
            _applied = true;
        }
    }
}
