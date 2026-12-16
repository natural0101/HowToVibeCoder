using System.Collections.Generic;
using UnityEngine;

namespace HowToVibeCoder.Entities
{
    public sealed partial class VibeCoderNPC
    {
        private Footwork _feet;

        // Heights of the walking surfaces, including non-colliding rugs. The
        // character capsule stays on the structural floor throughout a step.
        private static float FinishAt(float x, float z)
        {
            x = Mathf.Abs(x);
            if (x >= 13f && x <= 35.4f && z >= -36f && z <= 17f) return .02f;
            if (x <= 2.4f && z >= -24.5f && z <= -12.2f) return .025f;
            if (x <= 13f && z >= -36.6f && z <= -24.4f) return .02f;
            if (x <= 2.3f && z >= 5.378f && z <= 15.30f)
            {
                if (z >= 5.38f && z <= 15.29f &&
                    ((x >= 2.134f && x <= 2.156f) || (x >= 2.2265f && x <= 2.2815f))) return .0243f;
                return .023f;
            }
            if (x <= 1.85f && z >= 5.04f && z <= 5.36f) return .02f;
            return x*x + (z-2.84f)*(z-2.84f) <= 1.625625f ? .000805f : 0f;
        }

        // Calibrate against the actual boot instead of a sphere on the ankle.
        // The heel has calf weights and the toe box bends with the ball joint.
        // Express all four contributions about the ankle once, in bind space.
        private readonly struct Tread
        {
            public readonly Vector3 upper, shin, shoe, toe;
            public readonly bool hasHip;
            public Tread(Vector3 v, float thigh, float lower, float main, float front,
                Vector3 knee, Vector3 ankle, Vector3 ball, Matrix4x4 hip, Matrix4x4 leg, Matrix4x4 foot, Matrix4x4 tip)
            {
                hasHip = thigh > 0;
                upper = hip.MultiplyVector(thigh * (v - knee));
                shin = leg.MultiplyVector(lower * (v - ankle) + thigh * (knee - ankle));
                shoe = foot.MultiplyVector(main * (v - ankle) + front * (ball - ankle));
                toe = tip.MultiplyVector(front * (v - ball));
            }
        }

        // The tailored mesh is shared by every hire wearing that cut. Only
        // immutable bind-space measurements are shared. Do not retain the mesh,
        // a particular skeleton or the pressure history of another actor.
        private sealed class SolePattern
        {
            public Tread[] left, right;
        }

        private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<Mesh, SolePattern>
            Patterns = new System.Runtime.CompilerServices.ConditionalWeakTable<Mesh, SolePattern>();

        private sealed class Boot
        {
            public readonly Transform hip, knee, ankle, ball;
            public readonly float reach;
            public readonly Quaternion flat, ballRest;
            private readonly Quaternion _hipRest, _kneeRest;
            private readonly Tread[] _samples;

            public Boot(Transform foot, Transform toe, Transform root, Tread[] samples)
            {
                ankle = foot;
                ball = toe;
                knee = foot.parent;
                hip = knee.parent;
                _hipRest = hip.localRotation;
                _kneeRest = knee.localRotation;
                reach = Vector3.Distance(hip.position, knee.position) + Vector3.Distance(knee.position, ankle.position);
                Vector3 line = Quaternion.Inverse(root.rotation) * (ball.position - foot.position);
                float turn = Mathf.Atan2(line.x, line.z) * Mathf.Rad2Deg;
                flat = Quaternion.AngleAxis(-turn, Vector3.up) * Quaternion.Inverse(root.rotation) * ankle.rotation;
                ballRest = ball.localRotation;

                _samples = samples;
                _lastPatch = new Vector3[samples.Length];
            }

            public static Tread[] Measure(Transform ankle, Transform ball, Matrix4x4[] binding,
                Transform[] bones, Vector3[] vertices, BoneWeight[] weights)
            {
                var knee = ankle.parent;
                var hip = knee.parent;
                int h = System.Array.IndexOf(bones, hip);
                int k = System.Array.IndexOf(bones, knee);
                int f = System.Array.IndexOf(bones, ankle);
                int t = System.Array.IndexOf(bones, ball);
                Vector3 j = binding[k].inverse.MultiplyPoint3x4(Vector3.zero);
                Vector3 a = binding[f].inverse.MultiplyPoint3x4(Vector3.zero);
                Vector3 b = binding[t].inverse.MultiplyPoint3x4(Vector3.zero);
                var data = new List<Tread>(288);
                var unique = new HashSet<(Vector3, BoneWeight)>();
                for (int i = 0; i < vertices.Length; ++i)
                {
                    Vector3 v = vertices[i];
                    if (v.y >= .090f) continue;
                    var w = weights[i];
                    if (w.boneIndex0 != k && w.boneIndex0 != f && w.boneIndex0 != t) continue;
                    float front = Influence(w, t);
                    if (v.y >= .050f && front < .50f) continue;
                    if (!unique.Add((v, w))) continue;
                    data.Add(new Tread(v, Influence(w,h), Influence(w,k), Influence(w,f), front,
                        j, a, b, binding[h], binding[k], binding[f], binding[t]));
                }
                return data.ToArray();
            }

            private static float Influence(BoneWeight w, int index) =>
                (w.boneIndex0 == index ? w.weight0 : 0) + (w.boneIndex1 == index ? w.weight1 : 0) +
                (w.boneIndex2 == index ? w.weight2 : 0) + (w.boneIndex3 == index ? w.weight3 : 0);

            public float Clearance(bool record = false)
            {
                var h = hip.localToWorldMatrix;
                var a = knee.localToWorldMatrix;
                var b = ankle.localToWorldMatrix;
                var c = ball.localToWorldMatrix;
                var origin = ankle.position;
                if (_samples.Length == 0) return origin.y - FinishAt(origin.x, origin.z) - .124f;
                float min = float.MaxValue;
                for (int i = 0; i < _samples.Length; i++)
                {
                    ref readonly var v = ref _samples[i];
                    // Exclude only vertices above the highest possible rug. On the
                    // recording pass also preserve candidates for the next contact.
                    var upper = v.hasHip ? h.MultiplyVector(v.upper) : Vector3.zero;
                    float y = origin.y + upper.y +
                              a.m10*v.shin.x + a.m11*v.shin.y + a.m12*v.shin.z +
                              b.m10*v.shoe.x + b.m11*v.shoe.y + b.m12*v.shoe.z +
                              c.m10*v.toe.x + c.m11*v.toe.y + c.m12*v.toe.z;
                    if (y > min + .02501f && (!record || y > .02801f))
                    {
                        if (record) _lastPatch[i].y = float.PositiveInfinity;
                        continue;
                    }
                    var p = origin + upper + a.MultiplyVector(v.shin) + b.MultiplyVector(v.shoe) + c.MultiplyVector(v.toe);
                    p.y -= FinishAt(p.x,p.z);
                    if (record) _lastPatch[i] = p;
                    min = Mathf.Min(min, p.y);
                }
                return min;
            }

            private readonly Vector3[] _lastPatch;
            private bool _rested;

            // Roll over the part of the sole actually in contact. The heel
            // moves relative to the ankle as the weighted shin comes forward.
            // Predict the new contact from the old and new compression together.
            private Vector2 Hold()
            {
                var h = hip.localToWorldMatrix;
                var a = knee.localToWorldMatrix;
                var b = ankle.localToWorldMatrix;
                var c = ball.localToWorldMatrix;
                var centre = ankle.position;
                Vector2 total = default;
                float sum = 0f;
                for (int i = 0; i < _samples.Length; ++i)
                {
                    Vector3 old = _lastPatch[i];
                    if (old.y > .003f) continue;
                    ref readonly var v = ref _samples[i];
                    Vector3 p = centre + a.MultiplyVector(v.shin) + b.MultiplyVector(v.shoe) + c.MultiplyVector(v.toe);
                    if (v.hasHip) p += h.MultiplyVector(v.upper);
                    float above = p.y - FinishAt(p.x,p.z);
                    float w = Mathf.Clamp01(1f - (old.y + above) / .004f);
                    total += new Vector2(old.x-p.x, old.z-p.z)*w;
                    sum += w;
                }
                return sum > .001f ? Vector2.ClampMagnitude(total/sum, .018f) : Vector2.zero;
            }

            public void Release() => _rested = false;

            public Vector3 Put(VibeCoderNPC owner, Vector3 goal, Quaternion rotation, float toeRoll, float gap)
            {
                hip.localRotation = _hipRest;
                knee.localRotation = _kneeRest;
                ball.localRotation = Quaternion.AngleAxis(-toeRoll, Vector3.right) * ballRest;
                var sole = rotation * flat;
                Vector3 applied = default;
                owner.SolveLeg(ankle, goal, sole);
                bool touching = gap < .0008f;
                for (int count = 0; count < 4; ++count)
                {
                    float change = gap - Clearance();
                    var hold = touching && _rested ? Hold() : Vector2.zero;
                    if (Mathf.Abs(change) < .00012f && hold.sqrMagnitude < .00000004f) break;
                    Vector3 shift = new Vector3(hold.x,0f,hold.y);
                    applied += shift;
                    goal += shift;
                    goal.y += change;
                    owner.SolveLeg(ankle, goal, sole);
                }
                _rested = touching;
                if (touching) Clearance(true);
                return applied;
            }
        }

        private void BindFootwork()
        {
            if (!_leftToe || !_rightToe || !_jogPelvis) return;
            foreach (var renderer in VisualRoot.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                var geometry = renderer.sharedMesh;
                if (!geometry || !geometry.isReadable || !geometry.name.Contains("_ready")) continue;
                var bones = renderer.bones;
                if (System.Array.IndexOf(bones, _deskLeftFoot.parent.parent) < 0 ||
                    System.Array.IndexOf(bones, _deskRightFoot.parent.parent) < 0 ||
                    System.Array.IndexOf(bones, _deskLeftFoot.parent) < 0 ||
                    System.Array.IndexOf(bones, _deskRightFoot.parent) < 0 ||
                    System.Array.IndexOf(bones, _deskLeftFoot) < 0 ||
                    System.Array.IndexOf(bones, _deskRightFoot) < 0 ||
                    System.Array.IndexOf(bones, _leftToe.parent) < 0 ||
                    System.Array.IndexOf(bones, _rightToe.parent) < 0) continue;
                if (!Patterns.TryGetValue(geometry, out var pattern))
                {
                    var vertices = geometry.vertices;
                    var weights = geometry.boneWeights;
                    var binding = geometry.bindposes;
                    if (vertices.Length != weights.Length || bones.Length != binding.Length) continue;
                    pattern = new SolePattern
                    {
                        left = Boot.Measure(_deskLeftFoot,_leftToe.parent,binding,bones,vertices,weights),
                        right = Boot.Measure(_deskRightFoot,_rightToe.parent,binding,bones,vertices,weights)
                    };
                    if (pattern.left.Length == 0 || pattern.right.Length == 0) continue;
                    Patterns.Add(geometry,pattern);
                }
                _feet = new Footwork(new Boot(_deskLeftFoot,_leftToe.parent,transform,pattern.left),
                    new Boot(_deskRightFoot,_rightToe.parent,transform,pattern.right));
                break;
            }
        }
        // Project the same acceleration and turning law as the controller,
        // never the other way round. No change to movement or collision.
        private struct Approach
        {
            private Vector3 _base;
            private float _speed, _travel, _face, _goal, _pace;
            public float Cut;
            public float Bend => Mathf.DeltaAngle(_face,_goal);
            private bool _follows;

            public void Start(Transform root, Vector3 velocity, Vector3 next)
            {
                _base = root.position;
                _speed = velocity.magnitude;
                _face = root.eulerAngles.y;
                _travel = _speed > .001f ? Mathf.Atan2(velocity.x,velocity.z) * Mathf.Rad2Deg : _face;
                _follows = next.sqrMagnitude > .025f;
                _pace = _follows ? next.magnitude : _speed;
                _goal = _follows ? Mathf.Atan2(next.x,next.z) * Mathf.Rad2Deg : _travel;
                float bend = Mathf.Abs(Mathf.DeltaAngle(_face,_goal));
                Cut = _follows ? Mathf.SmoothStep(0f,1f,(bend-9f)/76f) : 0f;
            }

            private static Vector3 Right(float degrees)
            {
                float angle = degrees*Mathf.Deg2Rad;
                return new Vector3(Mathf.Cos(angle),0f,-Mathf.Sin(angle));
            }

            private void Advance(float dt)
            {
                if (dt < .00001f) return;
                int steps = Mathf.Clamp(Mathf.CeilToInt(dt*30f),1,10);
                float h = dt / steps;
                float ease = 1f-Mathf.Exp(-10f*h);
                float turn = 1f-Mathf.Exp(-9f*h);
                for (int i=0; i<steps; ++i)
                {
                    _speed = Mathf.Lerp(_speed,_pace,ease);
                    _travel = Mathf.LerpAngle(_travel,_goal,ease);
                    if (_follows) _face = Mathf.LerpAngle(_face,_travel,turn);
                    _base += Right(_travel-90f)*(_speed*h);
                }
            }

            private Vector3 Limit(Vector3 point, float side)
            {
                Vector3 right = Right(_face);
                float room = (Vector3.Dot(point - _base,right) - .024f)*side;
                return point + right * (side * Mathf.Max(0f,.074f-room));
            }

            public Vector3 Land(float time, float hold, float side, out float yaw)
            {
                var contact = this;
                contact.Advance(time);
                var middle = contact;
                middle.Advance(hold);
                var release = middle;
                release.Advance(hold);
                yaw = middle._face + 4f * side;
                Vector3 aim = middle._base + Right(middle._face)*(.024f + side*(.087f+.025f*Cut));
                for (int i=0; i<2; ++i)
                    aim = contact.Limit(middle.Limit(release.Limit(aim,side),side),side);
                return aim;
            }
        }


        // A step has two endpoints in world space. Only the free foot can
        // change its destination. Braking finishes the step, not the clip.
        private sealed class Print
        {
            public readonly Boot boot;
            private readonly float _side;
            private Vector3 _pin, _to, _from;
            private float _yaw, _toYaw, _fromYaw, _rise, _duration, _age, _contact;
            private float _pitch, _depart, _attack;
            private float _divert, _divertHeight, _redirectTime;
            private Vector3 _inertia;
            public bool Flying => _age < _duration || _divert > 0f || _stopTime > 0f;
            public float Remaining => Mathf.Max(0, _duration - _age);
            public Vector3 Target { get; private set; }
            public float Gap { get; private set; }
            public float Heading => _yaw;

            public Print(Boot shoe, float side)
            {
                boot = shoe;
                _side = side;
            }

            private Vector3 Neutral(Transform root, float speed)
            {
                float move = Mathf.SmoothStep(0f,1f,speed/.97f);
                return root.position + root.right * (.024f + _side * (.117f - .031f * move)) -
                       root.forward * (_side * .045f * (1f - move));
            }

            public void Reset(Transform root)
            {
                boot.Release();
                _pin = Neutral(root, 0f);
                _yaw = root.eulerAngles.y + _side * 9f;
                _age = _duration = _pitch = _attack = _divert = Gap = _stopTime = 0f;
                _pinVelocity = Vector3.zero;
                _contact = .5f;
            }

            public float Behind(Transform root, Vector3 velocity)
            {
                var offset = Neutral(root, velocity.magnitude) - _pin;
                return Vector3.Dot(offset, velocity.normalized);
            }

            public float Error(Transform root)
            {
                float turn = Mathf.Abs(Mathf.DeltaAngle(_yaw, root.eulerAngles.y + _side * 9f));
                return Mathf.Max(Vector3.ProjectOnPlane(Neutral(root, 0) - _pin, Vector3.up).magnitude, turn * .003f);
            }

            public void Leave(float duration, float style, float speed)
            {
                boot.Release();
                _age = 0f;
                _duration = duration;
                _from = _pin;
                _fromYaw = _yaw;
                _depart = _pitch;
                _attack = Mathf.SmoothStep(0f,1f,speed/1.1f) * Mathf.Lerp(-6f, -2f, style);
                _rise = Mathf.Lerp(.034f,.096f,Mathf.Clamp01(speed/1.8f)) + .060f * style;
            }

            public float Need(Transform root, Vector3 velocity)
            {
                if (Flying) return 0f;
                Vector3 v = Neutral(root,velocity.magnitude) - _pin;
                return Mathf.Max(Vector3.Dot(v,velocity.normalized), v.magnitude - .085f);
            }

            // If a sharp command arrives just before heel strike, put the
            // inside shoe down *in* the bend. The body otherwise pivots
            // across a fixed shin. Never redirect a foot already on the ground.
            private bool Redirect(Approach route, float dt)
            {
                if (_divert <= 0f)
                {
                    if (route.Cut < .78f || route.Bend * _side <= 0f || Gap <= .006f ||
                        _age < _duration*.70f || _age >= _duration) return false;
                    var aim = route.Land(0f,.097f,_side,out _);
                    if ((aim-_pin).sqrMagnitude <= .0144f) return false;
                    // On a reversal keep travelling very briefly along the
                    // incoming tangent; a flat lerp flips a moving heel.
                    bool reverse = Vector3.Dot(_pinVelocity,aim-_pin) < 0f;
                    _divert = _redirectTime = reverse ? .132f : .103f;
                    _inertia = Vector3.ClampMagnitude(_pinVelocity * _redirectTime, .43f);
                    _from = _pin;
                    _fromYaw = _yaw;
                    _depart = _pitch;
                    _divertHeight = Gap;
                    _to = Vector3.MoveTowards(_pin,aim,.340f);
                    route.Land(.066f,.075f,_side,out _toYaw);
                    _age = _duration;
                }
                _divert = Mathf.Max(0f,_divert-dt);
                float t = 1f-_divert/_redirectTime;
                float mix = t*t*(3f-2f*t);
                _pin = Vector3.Lerp(_from,_to,mix)+_inertia*(t*(1f-t)*(1f-t));
                _yaw = Mathf.LerpAngle(_fromYaw,_toYaw,mix);
                _pitch = Mathf.Lerp(_depart,_attack,mix);
                Gap = _divertHeight*(1f-t*t);
                _contact = 0f;
                return true;
            }

            // The controller can stop immediately (for example, on a stun).
            // Preserve the ankle's current momentum, not the pre-stop goal.
            private Vector3 _pinVelocity;
            private float _stopTime, _glide, _stopRise, _settle;
            private bool Brake(Transform root, float dt)
            {
                if (_stopTime <= 0f)
                {
                    if (!Flying || Gap < .001f || _age <= 0f) return false;
                    _from = _pin;
                    _to = Neutral(root,0f);
                    Vector3 stride = _to - _from;
                    _stopRise = Gap;
                    _settle = Mathf.Lerp(.11f,.195f,Mathf.Clamp01(Gap / .12f));
                    if (Gap < .02f && _age > _duration * .65f)
                    {
                        _settle = Mathf.Clamp(Remaining,.045f,.105f);
                        _to = _from + Vector3.ClampMagnitude(_pinVelocity * (_settle*.35f),.049f);
                        stride = _to - _from;
                    }
                    _glide = Mathf.Clamp(Vector3.Dot(_pinVelocity,stride)*_settle /
                        Mathf.Max(.000001f,stride.sqrMagnitude),0f,3f);
                    _stopTime = _settle;
                    _depart = _pitch;
                    _fromYaw = _yaw;
                    _toYaw = Mathf.MoveTowardsAngle(_yaw,root.eulerAngles.y + _side*9f,_settle*250f);
                    _age = _duration;
                    _attack = 0f;
                }
                _stopTime = Mathf.Max(0f,_stopTime-dt);
                float t = 1f-_stopTime/_settle;
                float mix = t*t*(3f-2f*t);
                _pin = Vector3.Lerp(_from,_to,mix+_glide*t*(1f-t)*(1f-t));
                _yaw = Mathf.LerpAngle(_fromYaw,_toYaw,mix);
                _pitch = _depart*(1f-mix);
                Gap = _stopRise*(1f-mix);
                float carry = (_to-_from).magnitude;
                Gap += Mathf.Min(.028f,carry * .24f) * (4f*t*(1f-t)) * (4f*t*(1f-t));
                _contact = 0f;
                return true;
            }

            public void Drive(Transform root, Vector3 velocity, float dt, float rate, float half,
                float style, float phase, bool braking, Approach route, Print other)
            {
                float speed = velocity.magnitude;
                float cycle = Mathf.Repeat(phase + (_side > 0f ? .5f : 0f), 1f);
                bool wantsStep = !braking && cycle > half && cycle < 1f - half;
                float amount = Mathf.InverseLerp(half,1f-half,cycle);
                if (!Flying && wantsStep && amount < .53f)
                    Leave((1f-2f*half)/rate,style,speed);
                var previous = _pin;
                bool divert = Flying && (_divert > 0f || !braking) && Redirect(route,dt);
                if (!divert && (braking || _stopTime > 0f)) divert = Brake(root,dt);
                if (Flying && !divert)
                {
                    bool fresh = _age == 0f;
                    float prior = _age / _duration;
                    if (braking)
                        _age = Mathf.Min(_duration, _age + dt * Mathf.Clamp(Remaining/.16f,1f,2.4f));
                    else if (!wantsStep || amount < .13f && _age > .7f*_duration)
                        _age = _duration;
                    else
                    {
                        _duration = (1f-2f*half)/rate;
                        _age = _duration * Mathf.Max(amount, prior);
                    }
                    // When a change of heading arrives in the final part of
                    // a stride, there is still time to redirect the heel.
                    float maxRate = route.Cut > .28f ? 3.2f : 5.3f;
                    if (fresh || prior > (route.Cut > .28f ? .60f : .72f))
                        _age = Mathf.Min(_age,_duration * (prior+dt*maxRate));
                    var heading = root.eulerAngles.y + _side * Mathf.Lerp(9,3,Mathf.Clamp01(speed));
                    float t = Mathf.Clamp01(_age / _duration);
                    float u = t*t*(3f-2f*t);
                    float bend = 4f * t * (1f-t);
                    var centre = Neutral(root, speed);
                    float cut = route.Cut;
                    float hold = Mathf.Min(half / rate, Mathf.Lerp(.278f,.163f,cut) / Mathf.Max(.2f,speed));
                    Vector3 destination = braking ? centre : route.Land(Remaining,hold,_side,out heading);
                    var oldPin = _pin;
                    if (fresh)
                    {
                        _to = destination;
                        _toYaw = heading;
                    }
                    else
                    {
                        // Set the heel before taking weight. No final-frame
                        // translation on a slow step or a late input reversal.
                        float follow = (1f - Mathf.Exp(-dt*(22f + 32f*cut))) *
                                       (1f-Mathf.SmoothStep(0f,1f,(t-.63f-.089f*cut)/.22f));
                        var p = Vector3.Lerp(_to,destination,follow);
                        if (t < .85f)
                            p = centre + Vector3.ClampMagnitude(p-centre, Remaining*speed+.341f);
                        if (t < .98f && (p-destination).sqrMagnitude > Mathf.Lerp(.018f,.002f,cut))
                            p = Vector3.MoveTowards(p,destination,dt*(1.9f+cut*1.3f));
                        if (cut > .15f && t > .63f && prior < .97f)
                        {
                            float ease = Mathf.SmoothStep(0f,1f,(cut-.15f)/.72f);
                            p = Vector3.Lerp(p,Vector3.MoveTowards(_to,destination,dt*5.2f),ease);
                            follow = Mathf.Max(follow,.37f*ease);
                        }
                        _to = p;
                        _toYaw = Mathf.LerpAngle(_toYaw, heading, follow);
                    }
                    _pin = Vector3.Lerp(_from,_to,u) + root.right * (_side*.032f * bend*bend);
                    float twist = Mathf.SmoothStep(0,1,(t-.015f)/.809f);
                    _yaw = Mathf.MoveTowardsAngle(_yaw,Mathf.LerpAngle(_fromYaw,_toYaw,twist),dt*650f);
                    float fold = Mathf.SmoothStep(0f,1f,t/.35f);
                    float extend = Mathf.SmoothStep(0f,1f,(t-.35f)/.58f);
                    float tuck = Mathf.Lerp(18f,46f,Mathf.Clamp01(speed/2.5f));
                    _pitch = Mathf.Lerp(Mathf.Lerp(_depart,tuck,fold),_attack,extend);
                    Gap = _rise * bend * bend * (1.19f - .38f*t);
                    _contact = 0f;
                    if (Gap < .0008f && t > .9f && !braking) _pin = _to;
                    var relative = Vector3.ProjectOnPlane(_pin-centre, Vector3.up);
                    // Keep the outside knee clear of the supporting leg during a pivot.
                    float sideLimit = Mathf.Lerp(-.039f,-.015f, cut);
                    float outside = Vector3.Dot(relative,root.right)*_side;
                    float lift = Mathf.SmoothStep(0f,1f,t/.31f);
                    if (outside < sideLimit)
                        relative += root.right * (_side*(sideLimit-outside)*lift);
                    if (!other.Flying)
                    {
                        Vector3 stance = other._pin;
                        Vector3 clear = centre + relative - stance;
                        float between = _side * Vector3.Dot(clear,root.right);
                        float near = 1f-Mathf.SmoothStep(0f,1f,(Mathf.Abs(Vector3.Dot(clear,root.forward))-.14f)/.12f);
                        float width = .140f + .011f*cut;
                        relative += root.right*(_side * Mathf.Max(0f,width-between) * lift * near);
                    }
                    float arcLimit = Mathf.Lerp(.326f,.403f,bend);
                    Vector3 clamped = centre + Vector3.ClampMagnitude(relative,arcLimit);
                    _pin = Vector3.Lerp(_pin, clamped, Mathf.SmoothStep(0f, 1f, t/.19f));
                    if (t <= .036f) _pin = _from;
                    // Keep the path continuous even when the ankle has to
                    // move round the other shoe in a single tight turn.
                    float limit = Mathf.Lerp(4.4f,8.4f,Mathf.Clamp01(speed/3.1f));
                    float nearFloor = Mathf.Max(Gap, _rise*4f*prior*(1f-prior));
                    _pin = Vector3.MoveTowards(oldPin,_pin,dt*limit*Mathf.Lerp(.29f,1f,
                        Mathf.SmoothStep(0f,1f,nearFloor/.069f)));
                    // Replanning a lifted foot must not flip its velocity in
                    // one rendered frame when the runner doubles back.
                    if (cut > .28f && !fresh && t < .74f && Gap > .055f)
                    {
                        Vector3 incoming = _pinVelocity * dt;
                        _pin = oldPin + Vector3.MoveTowards(incoming,_pin-oldPin,dt*dt*139f);
                    }
                }
                else if (!divert)
                {
                    _contact += dt;
                    float back = Behind(root, velocity);
                    float roll = Mathf.SmoothStep(0f,1f,(back-.16f)/.247f);
                    float heel = Mathf.SmoothStep(0f, 1f, _contact/.087f);
                    float want = Mathf.Lerp(_attack, Mathf.Lerp(21f,29f,style) * roll, heel);
                    _pitch = Mathf.MoveTowards(_pitch, want, dt * 210f);
                    Gap = 0f;
                }

                if (dt > .00001f) _pinVelocity = (_pin - previous) / dt;
                float rad = _pitch * Mathf.Deg2Rad;
                float lever = _pitch > 0 ? .149f : -.068f;
                float baseHeight = _pitch > 0 ? .088f : .115f;
                float travel = lever*(1f-Mathf.Cos(rad)) + baseHeight*Mathf.Sin(rad);
                float y = .124f + lever*Mathf.Sin(rad) + baseHeight*(Mathf.Cos(rad)-1f);
                Target = new Vector3(_pin.x, FinishAt(_pin.x,_pin.z) + y + Gap, _pin.z) +
                    (Quaternion.Euler(0,_yaw,0) * Vector3.forward) * travel;
            }

            public float VerticalLimit()
            {
                var delta = Target - boot.hip.position;
                float reach = boot.reach - .024f;
                float max = Mathf.Sqrt(Mathf.Max(.22f, reach*reach - delta.x*delta.x - delta.z*delta.z));
                return delta.y + max;
            }

            public void Apply(VibeCoderNPC owner)
            {
                float toe = Mathf.Min(34f, Mathf.Max(0f, _pitch)) * (1f-Mathf.Clamp01(Gap * 12f));
                _pin += boot.Put(owner, Target, Quaternion.Euler(_pitch, _yaw, 0f), toe, Gap);
            }
        }

        private sealed class Footwork
        {
            private readonly Print _left, _right;
            private bool _moving;
            private Vector3 _next;
            private float _plant;
            public void Plan(Vector3 heading) => _next = heading;
            private Vector3 _last;
            private float _rate, _beat, _style, _pelvisHeight;
            private bool _ready;
            internal bool Valid => _ready;
            public Footwork(Boot left, Boot right)
            {
                _left = new Print(left,-1f);
                _right = new Print(right,1f);
            }

            public void Release() => _ready = false;

            public void Sit(VibeCoderNPC owner, bool second)
            {
                var root = owner.transform;
                Plant(_left.boot,second ? -.162f : -.143f,second ? .43f : .357f,-6f);
                Plant(_right.boot,second ? .176f : .195f,.48f,16f);

                void Plant(Boot foot, float x, float z, float yaw)
                {
                    foot.Release();
                    var pin = root.TransformPoint(x,.127f,z);
                    pin.y = FinishAt(pin.x,pin.z) + .124f;
                    foot.Put(owner,pin,root.rotation * Quaternion.Euler(0f,yaw,0f),0f,.0003f);
                }
            }

            public void Step(VibeCoderNPC owner, bool crouch)
            {
                var root = owner.transform;
                float dt = Time.deltaTime;
                var pelvis = owner._jogPelvis;
                Vector3 travel = Vector3.ProjectOnPlane(root.position - _last, Vector3.up);
                if (!_ready || travel.sqrMagnitude > .45f)
                {
                    _ready = true;
                    _left.Reset(root);
                    _right.Reset(root);
                    _moving = false;
                    _rate = .83f;
                    _style = 0f;
                    _pelvisHeight = pelvis.position.y;
                    travel = Vector3.zero;
                }
                _last = root.position;
                var velocity = dt > .00001f ? Vector3.ClampMagnitude(travel/dt, 4.65f) : Vector3.zero;
                float speed = velocity.magnitude;
                _style = Mathf.MoveTowards(_style, Mathf.SmoothStep(0f,1f,(speed-1.90f)/.47f), dt * 5.3f);
                var w = owner._officeWalk;
                var r = owner._officeJog;
                bool walking = w != null && w.enabled;
                bool running = r != null && r.enabled;
                float mix = walking && running ? r.weight / Mathf.Max(.001f, r.weight+w.weight) : running ? 1f : 0f;
                bool brake = speed < .23f || crouch;
                Approach route = default;
                route.Start(root,velocity,brake ? Vector3.zero : _next);
                _next = Vector3.zero;
                float cut = route.Cut;
                _plant = Mathf.MoveTowards(_plant,cut,dt*4.77f);
                float half = Mathf.Lerp(Mathf.Lerp(.255f,.177f,_style),.242f,_plant);
                if (!brake)
                {
                    float walk = walking ? w.normalizedTime-.24f : _beat;
                    float jog = running ? r.normalizedTime-.11f : _beat;
                    float reference = walk + mix * Mathf.DeltaAngle(walk*360f,jog*360f)/360f;
                    float rate = Mathf.Lerp(walking ? w.speed/w.length : .83f, running ? r.speed/r.length : 1.4f, mix);
                    if (!_moving) { _beat = -.25f; _rate = Mathf.Max(rate,.67f); }
                    else
                    {
                        float difference = Mathf.DeltaAngle(_beat*360f,reference*360f)/360f;
                        float motion = dt*rate;
                        if (walking || running)
                            motion = Mathf.Clamp(difference,motion*.78f,motion*1.22f);
                        motion = Mathf.Max(motion, dt * cut * 2.42f);
                        float impending = Mathf.Max(_left.Need(root,velocity),_right.Need(root,velocity));
                        if (impending > .197f)
                        {
                            float lift = _left.Need(root,velocity) > _right.Need(root,velocity) ? half : half+.5f;
                            float wait = Mathf.Repeat(lift-_beat,1f);
                            if (wait < .41f)
                            {
                                float seconds = Mathf.Max(dt,(.318f-impending)/speed+dt);
                                motion = Mathf.Max(motion, Mathf.Min(.105f, (wait+.012f)*dt/seconds));
                            }
                        }
                        _beat = Mathf.Repeat(_beat+motion,1f);
                        if (dt > .00001f) _rate = Mathf.MoveTowards(_rate,Mathf.Clamp(motion/dt,.67f,2.52f), dt*(cut > .23f ? 36f : 7f));
                    }
                    _moving = true;
                }
                else
                {
                    _moving = false;
                    if (!_left.Flying && !_right.Flying)
                    {
                        float l = _left.Error(root), rError = _right.Error(root);
                        if (Mathf.Max(l,rError) > (crouch ? .132f : .103f))
                            (l>rError ? _left : _right).Leave(.204f,0f,.32f);
                    }
                }
                _left.Drive(root,velocity,dt,_rate,half,_style,_beat,brake,route,_right);
                _right.Drive(root,velocity,dt,_rate,half,_style,_beat,brake,route,_left);
                float surface = FinishAt(root.position.x,root.position.z);
                float limit = pelvis.position.y + Mathf.Min(_left.VerticalLimit(),_right.VerticalLimit());
                float desired = pelvis.position.y + surface - root.position.y;
                if (!crouch)
                {
                    float baseY = Mathf.Lerp(.900f,.842f,_style) - .036f * cut;
                    float wave = Mathf.Min(.060f, Mathf.Max(_left.Gap,_right.Gap) * .32f);
                    float run = Mathf.Lerp(baseY + wave, baseY + .057f - wave, _style);
                    desired = Mathf.Lerp(desired,run+surface,Mathf.Clamp01(speed/.62f));
                }
                if (crouch && owner._crouchAge < .18f)
                    desired = Mathf.Min(desired,_pelvisHeight);
                float destination = Mathf.Min(desired,limit);
                float shift = Mathf.MoveTowards(_pelvisHeight, destination, dt * (crouch ? 1.8f : .84f));
                _pelvisHeight = Mathf.Min(shift, limit+.003f);
                pelvis.position += Vector3.up * (_pelvisHeight - pelvis.position.y);
                _left.Apply(owner);
                _right.Apply(owner);
            }

            public float Clearance(bool left) => (left ? _left : _right).boot.Clearance();
        }
    }
}
