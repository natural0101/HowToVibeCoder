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
        private Vector3 _keys, _mouse;
        private float _phase, _reachTrim;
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
            }
            else
            {
                _secondRig = glasses;
                _reachTrim = (height - (glasses ? 1.77f : 1.795f)) * (glasses ? .044f : .016f);
                // Chair is scaled to .9; keep the local .525 m seat reference.
                // Desk top .795 m, keycaps .831 m, mouse crown .844 m. Put the
                // hip sockets just over the cushion; do not lower a standing root.
                Vector3 hips = (lFoot.parent.parent.position + rFoot.parent.parent.position) * .5f;
                rig.transform.position += chair.TransformPoint(0f, .525f, .105f) + Vector3.up * .101f - hips;
                FoldLeg(lFoot, -1f, height);
                FoldLeg(rFoot, 1f, height);
                _keys = desk.TransformPoint(0, .839f, .267f);
                _mouse = desk.TransformPoint(-.274f, glasses ? .8618f : .8466f, .25f);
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
            float drop = Mathf.Clamp(hip.position.y - transform.position.y - sole - calf * .98f, 0, thigh * .45f);
            Vector3 direction = (transform.forward + transform.right * (.12f * side)).normalized;
            Vector3 thighAxis = direction * Mathf.Sqrt(thigh * thigh - drop * drop) - Vector3.up * drop;
            hip.rotation = Quaternion.FromToRotation(knee.position - hip.position, thighAxis) * hip.rotation;
            knee.rotation = Quaternion.FromToRotation(ankle.position - knee.position, Vector3.down + direction * .20f) * knee.rotation;
            ankle.rotation = footRotation;
        }

        private void LateUpdate()
        {
            var game = GameStateManager.Instance;
            if (!_floor || !game || game.CurrentScreen != GameScreen.Playing) return;
            if (_clerk) ReviewSheet();
            else Pose(_floor.Elapsed + _phase);
        }

        private void Pose(float t)
        {
            float cycle = Mathf.Repeat(t, 11.6f);
            float review = Mathf.SmoothStep(0f, 1f, (cycle - 2f) * 1.8f) *
                           Mathf.SmoothStep(0f, 1f, (6.6f - cycle) * 1.8f);
            float reply = Mathf.SmoothStep(0f, 1f, (cycle - 6.7f) * 2f) *
                          Mathf.SmoothStep(0f, 1f, (9.1f - cycle) * 2f);
            float breath = Mathf.Sin(2.07f * t);
            float lean = (_lead ? 6f + 9f * review : 16f - 6f * review) + .75f * breath;
            float turn = _lead ? 16f * reply - 9f * review : -9f * review;
            _spine.rotation = Quaternion.AngleAxis(turn, Vector3.up) *
                              Quaternion.AngleAxis(lean, transform.right) * _spineRest;
            float glance = _lead ? 22f * reply : (_paired ? -34f : 20f) * reply - 20f * review;
            float nod = reply * Mathf.Sin(7f * t) * 3f;
            float pitch = (_lead ? 14f : -lean + 5f - (_paired ? 15f * reply : 0f)) + nod;
            _neck.localRotation = _neckRest;
            _neck.rotation = Quaternion.AngleAxis(glance, Vector3.up) *
                             Quaternion.AngleAxis(pitch, transform.right) * _neck.rotation;

            if (_lead)
            {
                Vector3 resting = transform.TransformPoint(-.27f, .89f, .15f);
                _left.Reach(Vector3.Lerp(resting, _keys, review), transform, -1f, 2.6f - 2.4f * review);
                return;
            }
            float typing = (1f - review) * (1f - reply);
            Vector3 Key(float side)
            {
                // The end bone is inside the hand, not on the pad of the
                // finger. Offsets include the clearance for each thumb.
                float pad = _secondRig ? (side < 0f ? .032f + _reachTrim : .0205f)
                    : (side < 0f ? .0097f : .0115f) + _reachTrim;
                float stroke = Mathf.Sin(t * (side < 0f ? 19f : 23f)) * typing;
                return _keys + transform.right * (.082f * side + .033f * Mathf.Sin(t * 3f) * typing)
                    + transform.forward * (.022f * Mathf.Sin(t * 4f + side))
                    + Vector3.up * (pad + .009f + .009f * stroke);
            }
            _left.Reach(Key(-1f), transform, -1f, .70f);
            // Lift over the outside edge of the keyboard on both strokes.
            var transfer = Vector3.Lerp(Key(1f), _mouse, review)
                + Vector3.up * ((.096f + (_secondRig ? .10f * Mathf.Pow(review, 6f) : 0f)) * review * (1f - review));
            _right.Reach(transfer, transform, 1f, .70f);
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
            public void Present(Vector3 target, Quaternion basis, Vector3 right, float side, bool support)
            {
                Reset();
                var axis = (_tip.position - _hand.position).normalized;
                var across = Vector3.ProjectOnPlane(_tip.position - _pinky.position, axis).normalized;
                var turn = basis * Quaternion.Inverse(Quaternion.LookRotation(axis, Vector3.Cross(axis, across)));
                var contact = support ? Vector3.Lerp(_hand.position, (_tip.position + _pinky.position) * .5f, .8f) : _tip.position;
                var wrist = target - turn * (contact - _hand.position);
                var orientation = turn * _hand.rotation;
                if (!DeskReach.PlaceWrist(_hand, wrist, right, side, 1f)) return;
                var forearm = _hand.parent;
                var axisOfRoll = _hand.position - forearm.position;
                var span = _tip.position - _pinky.position;
                var desired = orientation * _hand.InverseTransformDirection(span);
                float roll = Vector3.SignedAngle(Vector3.ProjectOnPlane(span, axisOfRoll),
                    Vector3.ProjectOnPlane(desired, axisOfRoll), axisOfRoll);
                forearm.rotation = Quaternion.AngleAxis(roll * .75f, axisOfRoll) * forearm.rotation;
                _hand.rotation = orientation;
            }
        }
    }
}
