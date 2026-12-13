using HowToVibeCoder.Core;
using HowToVibeCoder.Player;
using UnityEngine;

namespace HowToVibeCoder.Floor2
{
    // One additive layer over Alisa's imported idle. Both LODs use this skeleton.
    [DisallowMultipleComponent]
    public sealed class AlisaBriefingPose : MonoBehaviour
    {
        private enum Joint { Chest, Neck, Head, LeftArm, LeftForearm, RightArm, RightForearm }
        private Transform[] _bones;
        private Quaternion[] _idle;
        private bool _applied;
        private const float Duration = 2.85f;
        private float _time = Duration, _yaw, _pitch;

        public static AlisaBriefingPose Install(Floor2Director director)
        {
            foreach (var root in director.gameObject.scene.GetRootGameObjects())
            {
                if (root.name != "Floor2_HR_Props") continue;
                var actor = root.transform.Find("f2_hr_alisa");
                if (!actor) break;
                if (actor.TryGetComponent<AlisaBriefingPose>(out var existing)) return existing;
                var chest = actor.Find("f2_hr_alisa_Rig/Root/Hips/Spine/Chest");
                if (!chest) break;
                var bones = new[] {
                    chest, chest.Find("Neck"), chest.Find("Neck/Head"),
                    chest.Find("LeftShoulder/LeftUpperArm"),
                    chest.Find("LeftShoulder/LeftUpperArm/LeftLowerArm"),
                    chest.Find("RightShoulder/RightUpperArm"),
                    chest.Find("RightShoulder/RightUpperArm/RightLowerArm")
                };
                if (System.Array.Exists(bones, bone => !bone)) break;
                var pose = actor.gameObject.AddComponent<AlisaBriefingPose>();
                pose._bones = bones;
                pose._idle = new Quaternion[bones.Length];
                return pose;
            }
            Debug.LogWarning("Alisa: reception rig unavailable, keeping the imported idle.", director);
            return null;
        }

        public void IndicateTray()
        {
            // Repeated interaction must not snap the hand back across her body.
            if (_time >= Duration) _time = 0f;
        }

        // Remove only our local offsets before Animator sampling. Also handles a
        // paused or culled Animator that does not write new values this frame.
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

        private float Ease(float from, float to) =>
            Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(from, to, _time));

        private void LateUpdate()
        {
            if (_bones == null) return;
            var game = GameStateManager.Instance;
            float dt = game && game.CurrentScreen == GameScreen.Playing ? Time.deltaTime : 0f;
            _time = Mathf.Min(Duration, _time + dt);
            var player = PlayerFPSController.Instance;
            var camera = player ? player.PlayerCamera : null;
            var eyes = _bones[(int)Joint.Head].position + transform.up * .092f;
            var guest = camera ? transform.InverseTransformDirection(camera.transform.position - eyes) : Vector3.zero;
            float angle = Mathf.Atan2(guest.x, guest.z) * Mathf.Rad2Deg;
            float attention = Mathf.InverseLerp(82f, 44f, Mathf.Abs(angle)) *
                              Mathf.InverseLerp(6.6f, 3.3f, guest.magnitude);
            float slope = -Mathf.Atan2(guest.y, new Vector2(guest.x, guest.z).magnitude) * Mathf.Rad2Deg;
            float follow = 1f - Mathf.Exp(-5.3f * dt);
            _yaw = Mathf.Lerp(_yaw, Mathf.Clamp(angle, -33f, 33f) * attention, follow);
            _pitch = Mathf.Lerp(_pitch, Mathf.Clamp(slope, -8f, 14f) * attention, follow);

            // Acknowledge, glance down to the tray on her left, then regain eye
            // contact while the hand is still open. Keep the ponytail off the hood.
            float nod = Ease(0f, .18f) * Ease(.48f, .20f);
            float look = Ease(.29f, .97f) * Ease(2.18f, 1.44f);
            float offer = Ease(.43f, 1.29f) * Ease(Duration, 1.83f);
            float torso = Mathf.Lerp(.22f * _yaw, -11f, offer);
            float yaw = Mathf.Clamp(Mathf.Lerp(_yaw, -37f, look) - torso, -28f, 28f);
            float pitch = Mathf.Lerp(_pitch, 12f, look) + 4f * nod;
            Add(Joint.Chest, Quaternion.Euler(offer, torso, 0f));
            Add(Joint.Neck, Quaternion.Euler(.58f * pitch, .62f * yaw, 0f));
            Add(Joint.Head, Quaternion.Euler(.42f * pitch, .38f * yaw, -1.2f * look));

            // The GLB has no finger joints and weak wrist weights. Turn the whole
            // forearm, leaving the sleeve cuff, palm and curled fingers together.
            Add(Joint.RightArm, Quaternion.Euler(6f, 40f, 4f));
            Add(Joint.RightForearm, Quaternion.Euler(47f, 7f, 9f));
            Add(Joint.LeftArm, Quaternion.Euler(16f + 4f * offer, -41f + 42f * offer, -11f - 2f * offer));
            Add(Joint.LeftForearm, Quaternion.Euler(46f + 26f * offer, -11f + 21f * offer, -7f + 12f * offer) *
                Quaternion.AngleAxis(48f * offer, Vector3.up));
            _applied = true;
        }
    }
}
