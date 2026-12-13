using HowToVibeCoder.Core;
using HowToVibeCoder.Entities;
using HowToVibeCoder.Player;
using UnityEngine;

namespace HowToVibeCoder.Floor4
{
    public sealed class F4LaserHazard : MonoBehaviour
    {
        public int Index;
        public Transform BeamStart, BeamEnd;
        public Renderer EmitterLens, ReceiverLens;
        public LineRenderer Line;
        public float Damage = 10f;

        // A bank stays dark for 2.75s; the three staggered banks share a 1.75s crossing window.
        private const float WarningSeconds = 1.25f, LiveSeconds = 1.5f, SafeSeconds = 2.75f;
        private const float NodeStagger = .5f, LiveWidth = .06f;
        // A bank can hit once per red pulse, even if several beams touch the capsule.
        private static readonly int[] LastNodeHitFrame = new int[3];
        private static int _enabledBeams;
        private static PlayerFPSController _damagePlayer;
        private static CharacterController _damageCapsule;
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int ColorId = Shader.PropertyToID("_Color");
        private static readonly int EmissionId = Shader.PropertyToID("_EmissionColor");
        private static readonly Color UnlitGlass = new Color(.09f, .045f, .04f);
        private static readonly Color AmberGlass = new Color(1f, .52f, .065f);
        private static Material _fallbackGlass;
        private MaterialPropertyBlock _lensFinish;
        private static readonly int RibbonStart = Shader.PropertyToID("_RibbonStart");
        private static readonly int RibbonEnd = Shader.PropertyToID("_RibbonEnd");
        private MaterialPropertyBlock _ribbon;
        private Vector3 _drawStart, _drawEnd;
        private Color _lastLensColor;
        private float _lastEmission = -1f;
        private LineRenderer _receiverSpark;
        private int _lastWarningFrame;
        private float _cycle;
        private bool _armed;

        private void Start()
        {
            if (!Line && !TryGetComponent(out Line))
            {
                Line = gameObject.AddComponent<LineRenderer>();
                Line.sharedMaterial = AttackWindupCue.Material;
            }
            Line.useWorldSpace = true;
            Line.positionCount = 2;
            Line.textureMode = LineTextureMode.Stretch;
            if (Line.sharedMaterial && Line.sharedMaterial.HasProperty(RibbonStart))
            {
                _ribbon = new MaterialPropertyBlock();
                Line.GetPropertyBlock(_ribbon);
            }
            EmitterLens = ResolveLens(EmitterLens, BeamStart, BeamEnd);
            ReceiverLens = ResolveLens(ReceiverLens, BeamEnd, BeamStart);
            DarkenBeam();
        }

        private static Renderer ResolveLens(Renderer lens, Transform socket, Transform opposite)
        {
            if (lens || !socket || !opposite) return lens;
            if (socket.TryGetComponent(out MeshRenderer existing)) return existing;

            // Older gates contain only bare endpoint transforms. Fit the same domed optic
            // without moving the endpoint or introducing a collider into the opening.
            Vector3 axis = opposite.position - socket.position;
            if (!float.IsFinite(axis.sqrMagnitude) || axis.sqrMagnitude < .000001f) return null;
            var dome = new GameObject("Gate optic");
            dome.layer = socket.gameObject.layer;
            dome.transform.SetParent(socket, false);
            dome.transform.rotation = Quaternion.FromToRotation(Vector3.forward, axis.normalized);
            dome.transform.localScale = new Vector3(.16f, .16f, .07f);
            dome.AddComponent<MeshFilter>().sharedMesh = Resources.GetBuiltinResource<Mesh>("Sphere.fbx");
            var surface = dome.AddComponent<MeshRenderer>();
            if (!_fallbackGlass)
                _fallbackGlass = RuntimeModelLoader.CreateUrpLitMaterial(UnlitGlass, .15f, .85f, Color.black);
            surface.sharedMaterial = _fallbackGlass;
            return surface;
        }

        private void OnEnable() => _enabledBeams++;

        private void OnDisable()
        {
            _armed = false;
            DarkenBeam();
            // Sibling beams still share their hit history until the last beam is disabled.
            if (--_enabledBeams == 0)
            {
                _damagePlayer = null;
                _damageCapsule = null;
            }
        }

        // Test contact after the player's movement and crouch updates for this frame.
        private void LateUpdate()
        {
            var director = Floor4Director.Instance;
            if (!director || Index < 0 || Index >= LastNodeHitFrame.Length || (director.LaserMask & (1 << Index)) != 0 ||
                !BeamStart || !BeamEnd || !Line)
            {
                _armed = false;
                DarkenBeam();
                return;
            }

            var game = GameStateManager.Instance;
            if (!game || game.CurrentScreen != GameScreen.Playing || Time.deltaTime <= 0f) return;
            if (!_armed)
            {
                // Stagger the banks BEFORE the warning, never into an already live beam.
                _cycle = -Index * NodeStagger;
                _armed = true;
            }
            else
            {
                // Carry the remainder so frame jitter cannot pull the banks out of formation.
                // A hitch may stretch the cycle, but cannot skip the amber pulses.
                const float period = WarningSeconds + LiveSeconds + SafeSeconds;
                _cycle += Mathf.Min(Time.deltaTime, WarningSeconds / 4f);
                if (_cycle >= period) _cycle -= period;
            }

            if (_cycle < 0f || _cycle >= WarningSeconds + LiveSeconds)
            {
                DarkenBeam();
                return;
            }

            Vector3 start = BeamStart.position, end = BeamEnd.position;
            float lengthSquared = (end - start).sqrMagnitude;
            if (!float.IsFinite(lengthSquared) || lengthSquared <= 0f)
            {
                _armed = false;
                DarkenBeam();
                return;
            }
            Line.enabled = true;
            Line.SetPosition(0, start);
            Line.SetPosition(1, end);
            // The optical falloff is camera-facing, but its source stays fixed to
            // the two lenses. Static gates upload their endpoints only once.
            if (_ribbon != null && (_drawStart != start || _drawEnd != end))
            {
                _ribbon.SetVector(RibbonStart, _drawStart = start);
                _ribbon.SetVector(RibbonEnd, _drawEnd = end);
                Line.SetPropertyBlock(_ribbon);
            }
            bool live = _cycle >= WarningSeconds;
            if (!live)
            {
                _lastWarningFrame = Time.frameCount;
                // Two amber pulses build in thickness; the live beam is wider and steady.
                float progress = _cycle / WarningSeconds;
                float pulse = .5f - .5f * Mathf.Cos(progress * 4f * Mathf.PI);
                Line.startWidth = Line.endWidth = .016f + .012f * progress + .010f * pulse;
                Line.startColor = Line.endColor = Color.Lerp(new Color(.88f, .43f, .08f), new Color(1f, .82f, .24f), pulse);
                // The glass warms out of black. Each amber crest leaves a brighter afterglow.
                float glow = Mathf.SmoothStep(0f, 1f, progress * 5f) * (.28f + .38f * pulse + .34f * progress);
                SetLensColor(Color.Lerp(UnlitGlass, AmberGlass, glow), 2.8f * glow);
                if (_receiverSpark) _receiverSpark.enabled = false;
                return;
            }

            Line.startWidth = Line.endWidth = LiveWidth;
            Line.startColor = Line.endColor = new Color(1f, .10f, .08f);
            SetLensColor(Line.startColor, 2f);
            ShowReceiverSpark(start, end);
            var player = PlayerFPSController.Instance;
            if (!player || player.IsDowned || !player.gameObject.activeInHierarchy ||
                !float.IsFinite(Damage) || Damage <= 0f) return;
            if (_damagePlayer != player)
            {
                System.Array.Clear(LastNodeHitFrame, 0, LastNodeHitFrame.Length);
                _damagePlayer = player;
                _damageCapsule = player.GetComponent<CharacterController>();
            }
            if (LastNodeHitFrame[Index] > _lastWarningFrame || !_damageCapsule || !_damageCapsule.enabled ||
                !TouchesCapsule(start, end, _damageCapsule)) return;

            LastNodeHitFrame[Index] = Time.frameCount;
            player.TakeDamage(Damage, start);
        }

        private void DarkenBeam()
        {
            if (Line) Line.enabled = false;
            if (_receiverSpark) _receiverSpark.enabled = false;
            SetLensColor(UnlitGlass, 0f);
        }

        private void ShowReceiverSpark(Vector3 start, Vector3 end)
        {
            if (!_receiverSpark)
            {
                var spark = new GameObject("Receiver contact spark");
                spark.layer = BeamEnd.gameObject.layer;
                spark.transform.SetParent(transform, false);
                _receiverSpark = spark.AddComponent<LineRenderer>();
                _receiverSpark.sharedMaterial = AttackWindupCue.Material;
                _receiverSpark.useWorldSpace = true;
                _receiverSpark.positionCount = 2;
                _receiverSpark.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                _receiverSpark.receiveShadows = false;
                _receiverSpark.startColor = new Color(1f, .76f, .48f, .9f);
                _receiverSpark.endColor = new Color(1f, .27f, .09f, 0f);
                _receiverSpark.endWidth = 0f;
            }

            // One tapered glint at a time, just in front of the cap. Row height offsets
            // the individual contacts without adding another clock or flickering the beam.
            float ticks = (_cycle - WarningSeconds) * 3.2f + end.y;
            float age = Mathf.Repeat(ticks, 1f);
            float angle = Mathf.Floor(ticks) * 2.4f + end.y;
            Vector3 normal = (start - end).normalized;
            Vector3 contact = end + normal * .04f;
            Vector3 spread = Quaternion.FromToRotation(Vector3.forward, normal) *
                new Vector3(Mathf.Cos(angle), Mathf.Sin(angle), .6f);
            _receiverSpark.SetPosition(0, contact);
            _receiverSpark.SetPosition(1, contact + spread * Mathf.Lerp(.025f, .13f, age));
            _receiverSpark.startWidth = .028f * Mathf.Sin(Mathf.PI * age);
            _receiverSpark.enabled = true;
        }

        private void SetLensColor(Color tint, float emission)
        {
            if ((_lastLensColor == tint && _lastEmission == emission) || (!EmitterLens && !ReceiverLens)) return;
            _lastLensColor = tint;
            _lastEmission = emission;
            _lensFinish ??= new MaterialPropertyBlock();
            _lensFinish.SetColor(BaseColorId, tint);
            _lensFinish.SetColor(ColorId, tint);
            _lensFinish.SetColor(EmissionId, tint * emission);
            if (EmitterLens) EmitterLens.SetPropertyBlock(_lensFinish);
            if (ReceiverLens) ReceiverLens.SetPropertyBlock(_lensFinish);
        }

        private static bool TouchesCapsule(Vector3 start, Vector3 end, CharacterController capsule)
        {
            Transform body = capsule.transform;
            Vector3 center = body.TransformPoint(capsule.center), axis = body.up, scale = body.lossyScale;
            float radius = capsule.radius * Mathf.Max(Mathf.Abs(scale.x), Mathf.Abs(scale.z));
            float halfSpine = Mathf.Max(0f, capsule.height * Mathf.Abs(scale.y) * .5f - radius);

            // Closest approach to the infinite spine, then clamp to the two rounded ends.
            Vector3 beam = end - start;
            Vector3 lateral = Vector3.ProjectOnPlane(beam, axis);
            float t = lateral.sqrMagnitude > 0f ? Mathf.Clamp01(Vector3.Dot(center - start, lateral) / lateral.sqrMagnitude) : 0f;
            float alongSpine = Mathf.Clamp(Vector3.Dot(start + beam * t - center, axis), -halfSpine, halfSpine);
            Vector3 spinePoint = center + axis * alongSpine;
            t = beam.sqrMagnitude > 0f ? Mathf.Clamp01(Vector3.Dot(spinePoint - start, beam) / beam.sqrMagnitude) : 0f;
            float contactRadius = radius + LiveWidth * .5f;
            return (start + beam * t - spinePoint).sqrMagnitude <= contactRadius * contactRadius;
        }
    }
}
