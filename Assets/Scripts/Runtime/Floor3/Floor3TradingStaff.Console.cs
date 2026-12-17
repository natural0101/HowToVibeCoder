using System;
using UnityEngine;
using HowToVibeCoder.Entities;

namespace HowToVibeCoder.Floor3
{
    public sealed partial class Floor3TradingStaff
    {
        private ConsoleHand _signal;

        private ConsoleHand _bid, _ask;
        private Transform _screen;
        private float _height;

        private static float Window(float t, float begin, float top, float leave, float end) =>
            Mathf.SmoothStep(0f, 1f, (t - begin) / (top - begin)) *
            Mathf.SmoothStep(0f, 1f, (end - t) / (end - leave));

        // The lead and first analyst read the same column, then turn to
        // each other. The gaze leads the shoulders in both directions.
        private void Quote(float time)
        {
            float t = Mathf.Repeat(time, 11.6f);
            float scan = Window(t, 1.94f, 2.40f, 6.09f, 6.66f);
            float listen = Window(t, 6.51f, 7.09f, 8.67f, 9.18f);
            float check = Window(t, 2.17f, 2.92f, 5.94f, 6.67f);
            float answer = Window(t, 6.82f, 7.47f, 8.73f, 9.36f);
            float inhale = Window(t, .05f, 1.13f, 1.29f, 3.42f)
                + Window(t, 3.65f, 4.98f, 5.18f, 6.91f)
                + Window(t, 7.13f, 8.49f, 8.52f, 11.38f);
            float turn = -6.5f * check + (_paired ? -9f : 5f) * answer;
            float lean = 12f + 3.5f * check - 6f * answer - 1.1f * inhale;
            _spine.rotation = Quaternion.AngleAxis(turn, Vector3.up)
                * Quaternion.AngleAxis(lean, transform.right) * _spineRest;
            float tick = Window(t, 7.29f, 7.48f, 7.51f, 7.77f);
            float nod = 4.3f * tick - 1.45f * Window(t, 7.73f, 7.94f, 8.08f, 8.43f);
            float glance = -21f * scan + (_paired ? -46f : 18f) * listen;
            float down = Window(t, .32f, .52f, .75f, 1.02f) + Window(t, 9.19f, 9.50f, 9.78f, 10.1f);
            float pitch = -lean + 5f + nod + 14f * down - (_paired ? 22f : 3f) * listen;
            _neck.localRotation = _neckRest;
            _neck.rotation = Quaternion.AngleAxis(glance, Vector3.up)
                * Quaternion.AngleAxis(pitch, transform.right) * _neck.rotation;

            float reach = Window(t, 2.14f, 2.73f, 5.70f, 6.29f);
            float line = Window(t, .40f, .61f, 1.51f, 1.89f)
                + Window(t, 9.54f, 9.76f, 10.81f, 11.24f);
            float second = Window(t, 3.26f, 3.44f, 4.62f, 4.97f);
            float Tap(float at) => Window(t, at-.089f, at, at+.029f, at+.137f);
            float left = Tap(.25f) + Tap(.84f) + Tap(1.71f) + Tap(9.45f) + Tap(10.27f) + Tap(11.04f)
                - Tap(.64f) - Tap(1.42f) - Tap(9.94f) - Tap(10.78f);
            float right = Tap(.48f) + Tap(1.29f) + Tap(1.96f) + Tap(9.67f) + Tap(10.53f)
                - Tap(1.02f) - Tap(1.66f) - Tap(9.18f) - Tap(10.09f) - Tap(11.27f);
            float click = Tap(2.97f) + Tap(3.66f) + Tap(4.2f) + Tap(5.42f);
            _bid.Type(_screen, transform, left, line, 0f, 0f, _height);
            _ask.Type(_screen, transform, right, second, reach, click, _height);
        }

        // All three phalanges belong to the hand on these two skeletons.
        // Rebuild each stroke from the authored pose, not last frame's curl.
        private sealed class ConsoleHand
        {
            private readonly Transform _hand, _index, _little;
            private readonly Transform[] _joints = new Transform[15];
            private readonly Quaternion[] _rest = new Quaternion[15];
            private readonly Quaternion _shoulder, _elbow, _palm;
            private readonly bool _left, _v2;

            internal ConsoleHand(Func<string,Transform> bone, bool left, bool v2)
            {
                _left = left;
                _v2 = v2;
                string suffix = left ? "_l" : "_r";
                _hand = bone("hand" + suffix);
                _index = bone("index_04_leaf" + suffix);
                _little = bone("pinky_01" + suffix);
                _shoulder = _hand.parent.parent.localRotation;
                _elbow = _hand.parent.localRotation;
                _palm = _hand.localRotation;
                string[] digits = { "index", "middle", "ring", "pinky", "thumb" };
                for (int i = 0; i < _joints.Length; ++i)
                {
                    var joint = bone(digits[i/3] + "_0" + (1 + i%3) + suffix);
                    _joints[i] = joint;
                    if (joint) _rest[i] = joint.localRotation;
                }
            }

            internal void Indicate(float amount)
            {
                for (int j = 0; j < _joints.Length; ++j)
                {
                    if (!_joints[j]) continue;
                    // Trace with a relaxed pair of fingers. The middle finger
                    // stays just behind the index, rather than forming a fist.
                    float angle = (j / 3) switch { 0 => -22f, 1 => -3f, 2 => 15f, 3 => 15f, _ => 2f };
                    float tip = j < 3 ? (j == 0 ? 1f : j == 1 ? .88f : .60f)
                        : j%3 == 0 ? 1f : j%3 == 1 ? .86f : .45f;
                    _joints[j].localRotation = _rest[j] * Quaternion.AngleAxis(angle * tip * amount, Vector3.right);
                }
            }

            internal void TurnToChart(float amount)
            {
                // Offer the edge of the palm, without shifting the pointing axis.
                _hand.rotation = Quaternion.AngleAxis(56f * amount, _index.position - _hand.position) * _hand.rotation;
            }

            private bool _keyDown;

            internal void Type(Transform desk, Transform body, float beat, float line, float reach, float click, float stature)
            {
                _hand.parent.parent.localRotation = _shoulder;
                _hand.parent.localRotation = _elbow;
                _hand.localRotation = _palm;
                for (int i = 0; i < _joints.Length; ++i)
                    if (_joints[i]) _joints[i].localRotation = _rest[i];

                float drift = _left ? .026f * line : -.026f * line;
                float height = Mathf.InverseLerp(_v2 ? 1.72f : 1.77f, _v2 ? 1.79f : 1.82f, stature);
                float high = _v2 ? (_left ? .8625f + .0014f * height : .8573f + .0012f * height)
                    : (_left ? .8403f + .0009f * height : .84245f + .0002f * height);
                float origin = _v2 ? (_left ? .062f : -.055f) : (_left ? .092f : -.064f);
                float depth = _v2 ? (_left ? .209f : .247f) : .277f;
                var target = desk.TransformPoint(origin + drift, high, depth);
                float slide = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.08f, .91f, reach));
                if (reach > 0f)
                {
                    var mouse = _v2 ? desk.TransformPoint(-.242f + .001f * height, .8634f + .001f * height, .219f)
                        : desk.TransformPoint(-.257f, .845f, .250f);
                    float arc = reach * (1f - reach);
                    target = Vector3.Lerp(target, mouse, slide) + Vector3.up * (.52f * arc * arc);
                }

                float side = _left ? -1f : 1f;
                float yaw = _left ? (_v2 ? 21f : 28f) : Mathf.Lerp(_v2 ? -21f : -30f, 0f, slide);
                float flare = _left ? .30f : Mathf.Lerp(_v2 ? .61f : .58f, .59f, slide);
                var swivel = Quaternion.AngleAxis(yaw, Vector3.up);
                DeskReach.Place(_hand, _index, target, swivel * body.forward, swivel * body.right,
                    side, 1f, .32f, _little, flare);
                float roll = _v2 ? (_left ? -22f : 18f + slide) : 13f * side;
                _hand.rotation = Quaternion.AngleAxis(roll, _index.position - _hand.position) * _hand.rotation;
                float amount = Mathf.Abs(beat);
                Audio.StudioAudioSystem.Contact(ref _keyDown, target, Mathf.Max(amount * (1f - slide), click), click > 0f);
                float first = Mathf.Max(0f, beat), next = Mathf.Max(0f, -beat);
                float indexStroke = _v2 ? (_left ? 15f : 11f) : (_left ? Mathf.Lerp(6f, 6.65f, height) : 9.5f);
                float middleStroke = _v2 ? (_left ? 3f : 9f) : (_left ? Mathf.Lerp(2.5f, 3.2f, height) : 3.1f);
                float index = indexStroke * first + .7f * next + click * (_v2 ? 4f : .63f);
                float middle = middleStroke * next + .82f * first;
                for (int j = 0; j < _joints.Length; ++j)
                {
                    if (!_joints[j]) continue;
                    float curl = (j / 3) switch
                    {
                        0 => index, 1 => middle, 2 => amount * .45f, 3 => amount * .72f,
                        _ => amount * .35f
                    };
                    float tip = j%3 == 0 ? 1f : j%3 == 1 ? .23f : .11f;
                    _joints[j].localRotation *= Quaternion.AngleAxis(curl * tip, Vector3.right);
                }
            }
        }
    }
}
