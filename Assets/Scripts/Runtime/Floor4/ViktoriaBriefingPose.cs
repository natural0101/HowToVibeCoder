using HowToVibeCoder.Core;
using HowToVibeCoder.Player;
using UnityEngine;

namespace HowToVibeCoder.Floor4
{
    // Upper-body layer on the existing Idle clip. NativeLOD1 uses the same live
    // skeleton. Never move the actor root, the station, the feet or the colliders.
    [DisallowMultipleComponent]
    public sealed class ViktoriaBriefingPose : MonoBehaviour
    {
        private Floor4Director _director;
        private Transform _chest, _neck, _head;
        private Quaternion _chestRest, _neckRest, _idleHead, _lastHead;
        private Arm _left, _right;
        private bool _briefed;
        private float _gestureTime = 3f, _yaw, _pitch, _clock;
        // The GLB uses +Y along the middle metacarpal, +Z towards the index.
        // Interpolate complete wrist frames: blending the two opposed finger
        // directions instead would whip the hand through the middle of the arc.
        private static Quaternion Palm(Vector3 fingers, Vector3 thumb) =>
            Quaternion.LookRotation(Vector3.ProjectOnPlane(thumb, fingers), fingers);
        private static readonly Quaternion LeftRest = Palm(new Vector3(.70f, -.71f, .12f), new Vector3(0, 1, .04f));
        private static readonly Quaternion RightRest = Palm(new Vector3(-.88f, -.36f, .25f), new Vector3(0, 1, .03f));
        private static readonly Quaternion RightOpen = Palm(new Vector3(.91f, .068f, .40f), new Vector3(0, .75f, -.66f));

        public static void Install(Floor4Director director)
        {
            if (!director || !director.EntryAnchor) return;
            var actor = director.EntryAnchor.parent.Find("f4_hr_viktoria");
            if (!actor || actor.TryGetComponent<ViktoriaBriefingPose>(out _)) return;
            var animator = actor.GetComponentInChildren<Animator>();
            var chest = (animator ? animator.transform : actor).Find("Armature/Hips/Spine/Chest");
            var neck = chest ? chest.Find("Neck") : null;
            var head = neck ? neck.Find("Head") : null;
            if (!head || !Arm.Bind(chest, "Left", out var left) || !Arm.Bind(chest, "Right", out var right))
            {
                Debug.LogWarning("Viktoria: briefing skeleton unavailable; retaining authored idle.", actor);
                return;
            }

            var pose = actor.gameObject.AddComponent<ViktoriaBriefingPose>();
            pose._director = director;
            pose._briefed = director.Briefed;
            pose._left = left;
            pose._right = right;
            pose._chest = chest;
            pose._neck = neck;
            pose._head = head;
            pose._chestRest = chest.localRotation;
            pose._neckRest = neck.localRotation;
            pose._idleHead = head.localRotation;
        }

        private void LateUpdate()
        {
            if (!_director) return;
            var game = GameStateManager.Instance;
            float dt = game && game.CurrentScreen == GameScreen.Playing ? Time.deltaTime : 0f;
            _clock += dt;
            var player = PlayerFPSController.Instance;
            var camera = player ? player.PlayerCamera : null;
            Vector3 eye = _head.position + transform.up * .092f;
            Vector3 toGuest = camera ? transform.InverseTransformDirection(camera.transform.position - eye) : Vector3.zero;
            if (!_briefed && _director.Briefed && toGuest.sqrMagnitude < 25f && camera)
                _gestureTime = 0f;
            _briefed = _director.Briefed;
            _gestureTime += dt;

            // Eyes lead, then the open right hand indicates the polygraph aisle.
            // Keep the movement local, including when a guest walks behind her.
            float glance = Pulse(.12f, .52f, 1.06f, 1.55f);
            float offer = Pulse(.28f, .93f, 1.55f, 2.43f);
            float nod = Pulse(0f, .16f, .19f, .43f);
            float angle = Mathf.Atan2(toGuest.x, toGuest.z) * Mathf.Rad2Deg;
            float interest = Mathf.InverseLerp(95f, 55f, Mathf.Abs(angle)) *
                             Mathf.InverseLerp(11f, 6f, toGuest.magnitude);
            float pitch = -Mathf.Atan2(toGuest.y, new Vector2(toGuest.x, toGuest.z).magnitude) * Mathf.Rad2Deg;
            float follow = 1f - Mathf.Exp(-6f * dt);
            _yaw = Mathf.Lerp(_yaw, Mathf.Clamp(angle, -38f, 38f) * interest, follow);
            _pitch = Mathf.Lerp(_pitch, Mathf.Clamp(pitch, -10f, 17f) * interest, follow);

            float shift = Mathf.Sin(_clock * .91f);
            float turn = 11f * offer + .19f * _yaw;
            _chest.localRotation = _chestRest * Quaternion.Euler(.5f * shift, turn, -.9f + .5f * shift);
            // Keep the base of the neck inside the shirt stand. Finish the
            // turn at the skull, preserving the original gaze and nod.
            // Idle may not resample the head during a pause or LOD switch.
            Quaternion idle = _head.localRotation;
            if (idle != _lastHead) _idleHead = idle;
            var look = Quaternion.Euler(_pitch + 5f * nod + 2f * glance,
                Mathf.Lerp(_yaw, 41f, glance) - turn, 1.2f - .5f * shift);
            var baseTurn = Quaternion.Slerp(Quaternion.identity, look, .20f);
            _neck.localRotation = _neckRest * baseTurn;
            _head.localRotation = Quaternion.Inverse(baseTurn) * look * _idleHead;
            _lastHead = _head.localRotation;

            // Model-space directions, not absolute wrist positions. Follow the
            // shoulder line so both hands breathe together in front of the jacket.
            Quaternion basis = Quaternion.LookRotation(Vector3.Cross(_right.Root.position - _left.Root.position,
                transform.up), transform.up);
            _left.Pose(basis, new Vector3(-.048f, -.25f, .084f), new Vector3(.132f, -.148f, .127f),
                LeftRest, -16f);
            _right.Pose(basis,
                Vector3.Lerp(new Vector3(.052f, -.25f, .098f), new Vector3(.112f, -.221f, .056f), offer),
                Vector3.Lerp(new Vector3(-.145f, -.115f, .183f), new Vector3(.174f, .054f, .15f), offer),
                Quaternion.Slerp(RightRest, RightOpen, offer),
                -64f * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.2f, .85f, offer)));
        }

        private float Pulse(float start, float peak, float release, float end) =>
            Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(start, peak, _gestureTime)) *
            Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(end, release, _gestureTime));

        private struct Arm
        {
            public Transform Root;
            private Transform _elbow, _hand;
            private Quaternion _upperRest, _lowerRest;

            public static bool Bind(Transform chest, string side, out Arm arm)
            {
                arm = default;
                var wrist = chest.Find($"{side}Shoulder/{side}UpperArm/{side}LowerArm/{side}Hand");
                if (!wrist) return false;
                arm._hand = wrist;
                arm._elbow = wrist.parent;
                arm.Root = arm._elbow.parent;
                arm._upperRest = arm.Root.localRotation;
                arm._lowerRest = arm._elbow.localRotation;
                return true;
            }

            public void Pose(Quaternion basis, Vector3 upper, Vector3 lower, Quaternion palm, float roll)
            {
                Root.localRotation = _upperRest;
                _elbow.localRotation = _lowerRest;
                Root.rotation = Quaternion.FromToRotation(_elbow.position - Root.position, basis * upper) * Root.rotation;
                Vector3 forearm = basis * lower;
                _elbow.rotation = Quaternion.AngleAxis(roll, forearm) *
                    Quaternion.FromToRotation(_hand.position - _elbow.position, forearm) * _elbow.rotation;
                _hand.rotation = basis * palm;
            }
        }
    }
}
