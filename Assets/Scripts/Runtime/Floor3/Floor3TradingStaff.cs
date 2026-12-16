using HowToVibeCoder.Core;
using HowToVibeCoder.Entities;
using UnityEngine;

namespace HowToVibeCoder.Floor3
{
    // Visual occupants, not capture targets. Each role needs its assigned work area.
    public sealed partial class Floor3TradingStaff : MonoBehaviour
    {
        private Transform _spine, _neck;
        private Quaternion _spineRest, _neckRest;
        private Arm _left, _right;
        private Vector3 _keys;
        private float _phase;
        private bool _lead, _paired, _secondRig;
        private Floor3Director _floor;

        public static void Install(Floor3Director director)
        {
            if (!director || !Application.isPlaying || director.GetComponentInChildren<Floor3TradingStaff>()) return;
            var props = director.EntryAnchor ? director.EntryAnchor.parent : null;
            if (!props) return;
            // Keep the cross-aisles, Kristina and all three fuse cabinets clear.
            Seat(-10, 7, false, 1.77f, 0f, new Color32(209, 229, 244, 255), true);
            Seat(-10, 13, true, 1.72f, 4.7f, new Color32(245, 220, 178, 255));
            Seat(-15, 13, false, 1.82f, 7.3f, new Color32(226, 189, 176, 255));
            Seat(-10, 1, true, 1.79f, 2.4f, new Color32(172, 213, 203, 255));
            InstallClerk(director, props.Find("f3_hr_kristina"));

            void Seat(float x, float z, bool glasses, float stature, float phase, Color tint, bool paired = false)
            {
                Transform desk = null, chair = null;
                Vector3 expected = new Vector3(x, 0f, z);
                foreach (Transform prop in props)
                {
                    if (prop.name.StartsWith("f3_trading_terminal_", System.StringComparison.Ordinal)
                        && (prop.position - expected).sqrMagnitude < .04f) desk = prop;
                    if (prop.name == "f1_ergo_chair" &&
                        (prop.position - expected - Vector3.forward * 1.1f).sqrMagnitude < .04f) chair = prop;
                }
                if (!desk || !chair || Vector3.Dot(desk.forward, chair.forward) > -.95f) return;
                // The authored chairs sit pulled out for an empty office. Roll an
                // occupied seat in until both forearms can physically reach the keys.
                Vector3 parked = chair.position;
                chair.position = desk.TransformPoint(0f, 0f, .85f);
                if (!Spawn(false, glasses, stature, tint)) chair.position = parked;
                else if (paired) Spawn(true, true, 1.83f, new Color32(245, 244, 246, 255));

                bool Spawn(bool lead, bool secondRig, float height, Color fabric)
                {
                    var anchor = new GameObject(lead ? "Desk lead" : "Exchange analyst").transform;
                    anchor.SetParent(director.transform, false);
                    anchor.SetPositionAndRotation(lead ? desk.TransformPoint(.81f, 0f, .86f) : chair.position,
                        lead ? Quaternion.AngleAxis(21f, Vector3.up) * chair.rotation : chair.rotation);
                    var analyst = anchor.gameObject.AddComponent<Floor3TradingStaff>();
                    analyst._floor = director;
                    analyst._phase = phase;
                    analyst._lead = lead;
                    analyst._paired = paired;
                    if (analyst.Setup(desk, chair, secondRig, height, fabric)) return true;
                    anchor.gameObject.SetActive(false);
                    Destroy(anchor.gameObject);
                    return false;
                }
            }
        }

        private bool Setup(Transform desk, Transform chair, bool glasses, float height, Color tint)
        {
            string key = glasses ? "f1_char_vibecoder_v2" : "f1_char_vibecoder";
            GameObject rig = RuntimeModelLoader.TryInstantiateModel("Floor1_AAA", key, transform);
            if (!rig) return false;
            // The authored idle is braced for action. Start the standing host
            // from neutral hips, clavicles and level shoulders instead.
            if (!_clerk) AaaGlbMeshFixer.SampleAnimationForShowcase(rig, "idle_loop", _phase * .29f);
            var anim = rig.GetComponentInChildren<Animation>();
            if (anim) anim.enabled = false;
            if (!AaaGlbMeshFixer.NormalizeSkinnedHeightAndGround(rig, height)) return false;
            AaaGlbMeshFixer.FixWindingAndMaterials(rig, key);

            Transform[] bones = rig.GetComponentsInChildren<Transform>();
            Transform Bone(string name) => System.Array.Find(bones, t => t.name == name);
            _spine = Bone("spine_01");
            _neck = Bone("neck_01");
            var lFoot = Bone("foot_l");
            var rFoot = Bone("foot_r");
            if (!_spine || !_neck || !lFoot || !rFoot) return false;
            _left = new Arm(Bone("hand_l"), Bone("index_04_leaf_l"), Bone("pinky_01_l"));
            _right = new Arm(Bone("hand_r"), Bone("index_04_leaf_r"), Bone("pinky_01_r"));
            if (!_left.Valid || !_right.Valid) return false;
            _spineRest = _spine.rotation;
            _neckRest = _neck.localRotation;

            // Tint only the clothing atlas, not the separate face or eye materials.
            var block = new MaterialPropertyBlock();
            block.SetColor("_BaseColor", tint);
            foreach (var skin in rig.GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                var slots = skin.sharedMaterials;
                for (int i = 0; i < slots.Length; ++i)
                    if (slots[i] && slots[i].name.StartsWith("Hero_PBR_Seamless", System.StringComparison.Ordinal))
                        skin.SetPropertyBlock(block, i);
            }

            if (_lead || _clerk)
            {
                // Inside the footprint of this desk bay, clear of the main aisle.
                var body = gameObject.AddComponent<CapsuleCollider>();
                body.radius = .21f;
                body.height = 1.75f;
                body.center = new Vector3(0f, .875f, 0f);
                if (_clerk) return PrepareSheet(Bone("Head"));
                _keys = desk.TransformPoint(.88f, 1.23f, .09f);
                _signal = new ConsoleHand(Bone, true, glasses);
            }
            else
            {
                _secondRig = glasses;
                _height = height;
                _screen = desk;
                // The two cuts of the jacket have different hems. Position
                // the hip sockets relative to the cushion, in world metres.
                Vector3 hips = (lFoot.parent.parent.position + rFoot.parent.parent.position) * .5f;
                float tall = Mathf.InverseLerp(glasses ? 1.72f : 1.77f, glasses ? 1.79f : 1.82f, height);
                float fore = glasses ? Mathf.Lerp(.137f, .126f, tall) : Mathf.Lerp(.139f, .149f, tall);
                float rise = glasses ? Mathf.Lerp(.231f, .218f, tall) : Mathf.Lerp(.227f, .224f, tall);
                rig.transform.position += chair.TransformPoint(0f, .525f, .105f) - hips
                    + chair.right * (.019f + (glasses ? 0f : .004f * tall))
                    + chair.forward * fore + Vector3.up * rise;
                FoldLeg(lFoot, -1f, height);
                FoldLeg(rFoot, 1f, height);
                _bid = new ConsoleHand(Bone, true, glasses);
                _ask = new ConsoleHand(Bone, false, glasses);
            }
            Pose(_floor.Elapsed + _phase);
            return true;
        }

        private void FoldLeg(Transform ankle, float side, float height)
        {
            Transform knee = ankle.parent, hip = knee.parent;
            var footRotation = ankle.rotation;
            float calf = Vector3.Distance(knee.position, ankle.position);
            float thigh = Vector3.Distance(hip.position, knee.position);
            // Different soles, different neutral ankle pitch on the two rigs.
            float sole = _secondRig ? .1186f + .078f * (height - 1.72f)
                : .1214f + .083f * (height - 1.77f);
            if (side > 0) sole -= _secondRig ? .0012f : .0017f;
            // Set one shoe slightly ahead of the other, under the desk.
            float reach = _secondRig ? 0f : Mathf.InverseLerp(1.77f, 1.82f, height);
            float kick = side < 0f ? (_secondRig ? .40f : .43f + .09f * reach) : 0f;
            sole += side < 0f ? -.00175f - .0006f * reach : .00165f;
            float drop = Mathf.Clamp(hip.position.y - transform.position.y - sole - calf / Mathf.Sqrt(1f + kick*kick), 0, thigh * .60f);
            Vector3 direction = (transform.forward + transform.right * ((.045f - .085f * reach) * side)).normalized;
            Vector3 thighAxis = direction * Mathf.Sqrt(thigh * thigh - drop * drop) - Vector3.up * drop;
            hip.rotation = Quaternion.FromToRotation(knee.position - hip.position, thighAxis) * hip.rotation;
            knee.rotation = Quaternion.FromToRotation(ankle.position - knee.position, Vector3.down + direction * kick) * knee.rotation;
            ankle.rotation = footRotation;
        }

        private void LateUpdate()
        {
            var game = GameStateManager.Instance;
            if (!_floor || !game || game.CurrentScreen != GameScreen.Playing) return;
            if (_clerk) ReviewSheet();
            else Pose(_floor.Elapsed + _phase);
        }

        private void Pose(float time)
        {
            if (!_lead) { Quote(time); return; }
            float t = Mathf.Repeat(time, 11.6f);
            float focus = Window(t, 1.48f, 2.37f, 5.94f, 6.72f);
            float point = Window(t, 1.87f, 2.58f, 5.46f, 6.32f);
            float compare = Window(t, 3.14f, 3.88f, 4.65f, 5.26f);
            float turn = Window(t, 6.03f, 6.74f, 8.29f, 9.02f);
            float listen = Window(t, 6.31f, 6.99f, 8.56f, 9.36f);
            float agree = Window(t, 7.92f, 8.13f, 8.21f, 8.55f);
            float breath = Window(t, .12f, 1.28f, 1.5f, 3.32f)
                + Window(t, 3.66f, 4.74f, 4.88f, 6.64f) + Window(t, 7.6f, 8.86f, 8.98f, 11.27f);
            float lean = 6f + 10f * focus + 2f * listen - 1.12f * breath;
            var chest = Quaternion.AngleAxis(12f * listen - 10f * focus, Vector3.up);
            _spine.rotation = chest * Quaternion.AngleAxis(lean, transform.right) * _spineRest;
            _neck.localRotation = _neckRest;
            _neck.rotation = Quaternion.AngleAxis(28f * turn - 11f * focus + 5.5f * compare, Vector3.up) *
                Quaternion.AngleAxis(9f - 15f * focus + 3f * listen + 5f * agree, chest * transform.right) * _neck.rotation;

            var resting = transform.TransformPoint(-.27f, .89f + .012f * breath, .15f);
            float lift = Window(t, 1.77f, 2.13f, 2.23f, 2.61f) + Window(t, 5.51f, 5.93f, 6.03f, 6.44f);
            Vector3 trace = _keys + new Vector3(.054f - .154f * compare, -.04f + .082f * compare, .046f);
            // Pose the finger first: its length and line are inputs to the elbow solve.
            float show = Window(t, 1.91f, 2.49f, 5.5f, 6.08f);
            _signal.Indicate(show);
            _left.Reach(Vector3.Lerp(resting, trace, point) + Vector3.up * (.024f * lift),
                transform, -1f, Mathf.Lerp(2.6f, .035f, point * (2f - point)));
            _signal.TurnToChart(show);
            _right.Reach(transform.TransformPoint(.33f + .014f * focus, .894f + .016f * listen,
                .16f + .062f * focus - .023f * turn), transform, 1f, 2.91f);
        }

        private readonly struct Arm
        {
            private readonly Transform _hand, _tip, _pinky;
            private readonly Quaternion _shoulderRest, _elbowRest, _handRest;
            public bool Valid => _hand && _tip && _pinky;
            public Arm(Transform hand, Transform tip, Transform pinky)
            {
                _hand = hand;
                _tip = tip;
                _pinky = pinky;
                _shoulderRest = hand ? hand.parent.parent.localRotation : Quaternion.identity;
                _elbowRest = hand ? hand.parent.localRotation : Quaternion.identity;
                _handRest = hand ? hand.localRotation : Quaternion.identity;
            }
            private void Reset()
            {
                _hand.parent.parent.localRotation = _shoulderRest;
                _hand.parent.localRotation = _elbowRest;
                _hand.localRotation = _handRest;
            }

            public void Reach(Vector3 key, Transform body, float side, float slope)
            {
                Reset();
                DeskReach.Place(_hand, _tip, key, body.forward, body.right, side, 1f, slope, _pinky);
            }

            // Target the underside with the palm, or a single row with the index.
            // The elbow pole follows the body, even as the hand turns palm-up.
            public void Present(Vector3 target, Quaternion basis, Vector3 right, float side, bool support, float show = 0f)
            {
                Reset();
                var axis = (_tip.position - _hand.position).normalized;
                var across = Vector3.ProjectOnPlane(_tip.position - _pinky.position, axis).normalized;
                var turn = basis * Quaternion.Inverse(Quaternion.LookRotation(axis, Vector3.Cross(axis, across)));
                var contact = support ? Vector3.Lerp(_hand.position, (_tip.position + _pinky.position) * .5f, .8f) : _tip.position;
                var wrist = target - turn * (contact - _hand.position);
                var orientation = turn * _hand.rotation;
                if (!DeskReach.PlaceWrist(_hand, wrist, right, side, 1f, support ? .65f : 1.25f)) return;
                var forearm = _hand.parent;
                var axisOfRoll = _hand.position - forearm.position;
                // The reading hand turns from palm-down to an open invitation.
                // Keep one continuous arc through the signed-angle boundary.
                float roll = Mathf.Lerp(120f, 42f, show);
                if (support)
                {
                    var span = _tip.position - _pinky.position;
                    var desired = orientation * _hand.InverseTransformDirection(span);
                    roll = .75f * Vector3.SignedAngle(Vector3.ProjectOnPlane(span, axisOfRoll),
                        Vector3.ProjectOnPlane(desired, axisOfRoll), axisOfRoll);
                }
                forearm.rotation = Quaternion.AngleAxis(roll, axisOfRoll) * forearm.rotation;
                _hand.rotation = orientation;
            }
        }
    }
}
