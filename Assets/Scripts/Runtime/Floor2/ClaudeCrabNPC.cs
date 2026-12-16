using System;
using System.Collections.Generic;
using HowToVibeCoder.Audio;
using HowToVibeCoder.Core;
using HowToVibeCoder.Player;
using HowToVibeCoder.VFX;
using UnityEngine;

namespace HowToVibeCoder.Floor2
{
    /// <summary>
    /// Terracotta Claude-inspired mutant crab bursting out of the Floor 2 toilet bowl after 3 plunger pumps.
    /// Chases and lunges at the player across the restroom tiles, takes hits from any weapon or the 3D plunger,
    /// and yields +1 rare bug-frog into the player's pocket for real Floor 2 onboarding turn-in.
    /// </summary>
    public sealed class ClaudeCrabNPC : MonoBehaviour, IDamageable
    {
        public event Action OnDefeated;

        private const int FullHealth = 3;
        public int Health { get; private set; } = FullHealth;
        public bool IsDefeated { get; private set; }
        public bool HasLanded { get; private set; }

        private Transform _visualRoot;
        private Transform _bodyShell, _eyeL, _eyeR, _tailCable;
        private Transform _clawArmL, _clawTopL, _clawBotL;
        private Transform _clawArmR, _clawTopR, _clawBotR;
        private readonly Leg[] _legs = new Leg[6];
        private float _tileTop = .028f;
        private readonly Transform[] _legsL = new Transform[3];
        private readonly Transform[] _legsR = new Transform[3];

        private Quaternion _armLRest, _armRRest, _topLRest, _topRRest, _botLRest, _botRRest;
        private readonly Quaternion[] _legLRest = new Quaternion[3];
        private readonly Quaternion[] _legRRest = new Quaternion[3];
        private Quaternion _eyeLRest, _eyeRRest, _tailRest;

        private readonly List<Renderer> _renderers = new List<Renderer>();
        private MaterialPropertyBlock _flashBlock;
        private static readonly int EmissionId = Shader.PropertyToID("_EmissionColor");
        private static readonly int ContactTint = Shader.PropertyToID("_BaseColor");
        private MeshRenderer _contactShadow;
        private MaterialPropertyBlock _contactBlock;
        private float _contactY, _contactOpacity = -1f;
        private CharacterController _playerCapsule;

        private Vector3 _launchStart, _launchLand;
        private float _launchTimer = -1f;
        private const float LaunchDuration = 0.46f;
        private bool _releasePending;
        private const float FirstStepTime = .75f;

        private float _scuttleTime;
        private float _strafeDir = 1f;
        private float _strafeTimer = 1.15f;
        private float _lungeCooldown = 1.35f;
        private float _lungeWindup;
        private float _lungeActive;
        private Vector3 _lungeDir;
        private bool _lungeHitApplied;
        private float _hitCooldown;
        private float _flashTimer;
        private float _defeatSpinTimer = -1f;
        private float _bubbleCooldown = 0.25f;
        private int _bubbleIndex;
        private GameObject _activeBubble;
        private Vector3 _knockVel;
        private SphereCollider _hitCollider;

        private static readonly (string ru, string en, string zh)[] BarkLines =
        {
            ("НЕ СМЫВАЙ! Я ПОЧИНЮ ПРОД!", "DON'T FLUSH! I'LL FIX PROD!", "别冲我！我还能修线上问题！"),
            ("429: СЛИШКОМ МНОГО ВАНТУЗА!", "429: TOO MANY PLUNGERS!", "429：皮搋子请求过多！"),
            ("Я НЕ БАГ — Я КЛОД-КРАБ!", "NOT A BUG — I'M CLAUDE-CRAB!", "我不是 Bug —— 我是克劳德蟹！"),
        };

        [Serializable]
        public sealed class Snapshot
        {
            public int Health;
            public Vector3 Position, LungeDirection, Knockback;
            public float Yaw, LaunchTime, StrafeDirection, StrafeTime, HitCooldown, FlashTime;
            public float LungeCooldown, Windup, ActiveTime, ScuttleTime;
            public bool Landed, LungeHitApplied;
        }

        internal Snapshot CaptureState() => new Snapshot
        {
            Health = Health, Position = transform.position, Yaw = transform.eulerAngles.y,
            LaunchTime = _launchTimer, Landed = HasLanded, ScuttleTime = _scuttleTime,
            StrafeDirection = _strafeDir, StrafeTime = _strafeTimer,
            HitCooldown = _hitCooldown, FlashTime = _flashTimer, Knockback = _knockVel,
            LungeCooldown = _lungeCooldown, Windup = _lungeWindup, ActiveTime = _lungeActive,
            LungeDirection = _lungeDir, LungeHitApplied = _lungeHitApplied
        };

        private static ClaudeCrabNPC Create(Vector3 position)
        {
            var go = new GameObject("Floor2_ClaudeCrabNPC");
            go.transform.position = position;
            return go.AddComponent<ClaudeCrabNPC>();
        }

        internal static ClaudeCrabNPC Resume(Snapshot saved, Vector3 launch, Vector3 landing)
        {
            // Build the live actor, not a second eruption. In flight, Update will
            // continue the same parabola. A lunge that already hit cannot hit twice.
            var npc = Create(saved.Landed ? FloorPosition(saved.Position) : saved.Position);
            npc.transform.rotation = Quaternion.Euler(0, saved.Yaw, 0);
            npc.Health = Mathf.Clamp(saved.Health, 1, FullHealth);
            npc.HasLanded = saved.Landed;
            npc._launchStart = launch;
            npc._launchLand = landing;
            npc._launchTimer = Mathf.Clamp(saved.LaunchTime, 0f, LaunchDuration);
            npc._releasePending = !saved.Landed;
            npc._scuttleTime = Mathf.Max(0, saved.ScuttleTime);
            npc._strafeDir = saved.StrafeDirection < 0f ? -1f : 1f;
            npc._strafeTimer = saved.StrafeTime;
            npc._hitCooldown = saved.HitCooldown;
            npc._flashTimer = saved.FlashTime;
            npc._knockVel = saved.Knockback;
            npc._lungeCooldown = saved.LungeCooldown;
            npc._lungeWindup = saved.Windup;
            npc._lungeActive = saved.ActiveTime;
            npc._lungeDir = saved.LungeDirection;
            npc._lungeHitApplied = saved.LungeHitApplied;
            if (npc.HasLanded) npc.AnimateLimbs(npc._scuttleTime, false);
            else npc.AnimateLimbs(npc._launchTimer / LaunchDuration, true);
            return npc;
        }

        public static ClaudeCrabNPC SpawnFromBowl(Vector3 bowlRimPos, Vector3 landingFloorPos)
        {
            var npc = Create(bowlRimPos);
            npc.BeginEruption(bowlRimPos, landingFloorPos);
            return npc;
        }

        private void Awake()
        {
            _flashBlock = new MaterialPropertyBlock();
            _hitCollider = gameObject.AddComponent<SphereCollider>();
            _hitCollider.center = new Vector3(0f, 0.36f, 0f);
            _hitCollider.radius = 0.56f;
            _hitCollider.isTrigger = false;

            BuildVisualRig();
            BuildContactShadow();
        }

        private void BuildContactShadow()
        {
            // The authored tile surface sits above the gameplay floor and has no collider.
            var tile = GameObject.Find("WC_FloorTile")?.GetComponent<MeshRenderer>();
            if (tile) _tileTop = tile.bounds.max.y;
            var contacts = GameObject.Find("Floor2FixtureContacts")?.GetComponent<MeshRenderer>();
            if (!tile || !contacts || !contacts.sharedMaterial) return;
            var quad = Resources.GetBuiltinResource<Mesh>("Quad.fbx");
            if (!quad) return;

            _contactY = tile.bounds.max.y + 0.0025f;
            var shadow = new GameObject("CrabContactShadow", typeof(MeshFilter), typeof(MeshRenderer));
            shadow.transform.SetParent(transform, false);
            shadow.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            shadow.GetComponent<MeshFilter>().sharedMesh = quad;
            _contactShadow = shadow.GetComponent<MeshRenderer>();
            _contactShadow.sharedMaterial = contacts.sharedMaterial;
            _contactShadow.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            _contactShadow.receiveShadows = false;
            _contactShadow.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
            _contactShadow.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
            _contactShadow.enabled = false;
            _contactBlock = new MaterialPropertyBlock();
        }

        private void LateUpdate()
        {
            if (!_contactShadow || !_visualRoot) return;
            Vector3 p = _visualRoot.position;
            float lift = Mathf.Max(0f, p.y - _launchLand.y);
            float opacity = Mathf.SmoothStep(0.84f, 0f, (transform.position.y - _launchLand.y) / 0.65f);
            if (!HasLanded && _launchTimer < LaunchDuration * 0.5f) opacity = 0f;
            if (IsDefeated) opacity *= Mathf.SmoothStep(1f, 0f, _defeatSpinTimer / 0.9f);
            _contactShadow.enabled = opacity > 0.001f;
            if (!_contactShadow.enabled) return;

            p.y = _contactY;
            _contactShadow.transform.position = p;
            float spread = 1f + lift * 0.35f;
            _contactShadow.transform.localScale = new Vector3(1.45f * spread, 1.08f * spread, 1f);
            if (Mathf.Approximately(_contactOpacity, opacity)) return;
            _contactOpacity = opacity;
            _contactBlock.SetColor(ContactTint, new Color(1f, 1f, 1f, opacity));
            _contactShadow.SetPropertyBlock(_contactBlock);
        }

        private void BuildVisualRig()
        {
            var vr = new GameObject("CrabVisualRoot");
            vr.transform.SetParent(transform, false);
            _visualRoot = vr.transform;

            var model = RuntimeModelLoader.TryInstantiateModel("Characters", "char_claude_crab", _visualRoot);
            if (model == null)
            {
                var fallback = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                fallback.transform.SetParent(_visualRoot, false);
                fallback.transform.localScale = new Vector3(0.65f, 0.34f, 0.48f);
                fallback.transform.localPosition = new Vector3(0f, 0.22f, 0f);
                Destroy(fallback.GetComponent<Collider>());
                _renderers.AddRange(fallback.GetComponentsInChildren<Renderer>());
                return;
            }

            model.transform.localPosition = Vector3.zero;
            model.transform.localRotation = Quaternion.identity;
            model.transform.localScale = Vector3.one * 1.65f;

            _renderers.AddRange(model.GetComponentsInChildren<Renderer>(true));

            _bodyShell = FindNode(model.transform, "Body_Shell");
            _eyeL = FindNode(model.transform, "Eye_L");
            _eyeR = FindNode(model.transform, "Eye_R");
            _tailCable = FindNode(model.transform, "Tail_Cable");
            _clawArmL = FindNode(model.transform, "ClawArm_L");
            _clawTopL = FindNode(model.transform, "ClawPincer_L_Top");
            _clawBotL = FindNode(model.transform, "ClawPincer_L_Bot");
            _clawArmR = FindNode(model.transform, "ClawArm_R");
            _clawTopR = FindNode(model.transform, "ClawPincer_R_Top");
            _clawBotR = FindNode(model.transform, "ClawPincer_R_Bot");

            for (int i = 0; i < 3; i++)
            {
                _legsL[i] = FindNode(model.transform, "Leg_L" + (i + 1));
                _legsR[i] = FindNode(model.transform, "Leg_R" + (i + 1));
                _legs[i] = Leg.Bind(_legsL[i], transform, i);
                _legs[i + 3] = Leg.Bind(_legsR[i], transform, i);
                if (_legsL[i]) _legLRest[i] = _legsL[i].localRotation;
                if (_legsR[i]) _legRRest[i] = _legsR[i].localRotation;
            }

            if (_clawArmL) _armLRest = _clawArmL.localRotation;
            if (_clawArmR) _armRRest = _clawArmR.localRotation;
            if (_clawTopL) _topLRest = _clawTopL.localRotation;
            if (_clawTopR) _topRRest = _clawTopR.localRotation;
            if (_clawBotL) _botLRest = _clawBotL.localRotation;
            if (_clawBotR) _botRRest = _clawBotR.localRotation;
            if (_eyeL) _eyeLRest = _eyeL.localRotation;
            if (_eyeR) _eyeRRest = _eyeR.localRotation;
            if (_tailCable) _tailRest = _tailCable.localRotation;
        }

        private static Transform FindNode(Transform root, string exactName)
        {
            foreach (var t in root.GetComponentsInChildren<Transform>(true))
            {
                if (t.name == exactName || t.name.StartsWith(exactName + " ", StringComparison.Ordinal))
                    return t;
            }
            return null;
        }

        private void BeginEruption(Vector3 bowlRimPos, Vector3 landingFloorPos)
        {
            _launchStart = bowlRimPos;
            _launchLand = new Vector3(landingFloorPos.x, 0.01f, landingFloorPos.z);
            _launchTimer = 0f;
            HasLanded = false;

            _releasePending = true;
            transform.rotation = Quaternion.LookRotation(LaunchAxis, Vector3.up);

            CombatJuiceVFX.Instance?.SpawnBowlSpray(bowlRimPos, 1.32f);
            StudioAudioSystem.Instance?.PlaySfx("toilet_flush", 0.9f, 1.12f);
        }

        private Vector3 LaunchAxis => Vector3.ProjectOnPlane(_launchLand - _launchStart, Vector3.up).normalized;

        // The plunger comes loose toward the aisle. Keep the landing in front
        // of the player instead of sending the crab through their capsule.
        // On load the player's pose is restored after the NPC, so measure the
        // remaining clearance on the first live frame rather than in Awake.
        private void ReleasePlunger()
        {
            _releasePending = false;
            var player = PlayerFPSController.Instance;
            if (!player) return;
            Vector3 fromLanding = player.transform.position - _launchLand;
            if (fromLanding.sqrMagnitude > 2.5f * 2.5f) return;
            Vector3 axis = LaunchAxis;
            float clearance = Vector3.Dot(fromLanding, axis);
            if (clearance < 1.6f) player.ApplyReleaseRecoil(axis * (1.6f - clearance));
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f) return;

            if (_hitCooldown > 0f) _hitCooldown = Mathf.Max(0f, _hitCooldown - dt);
            UpdateHitFlash(dt);

            if (IsDefeated)
            {
                _defeatSpinTimer += dt;
                if (_visualRoot != null)
                {
                    float u = Mathf.Clamp01(_defeatSpinTimer / 1.05f);
                    _visualRoot.localPosition = Vector3.up * (Mathf.Sin(u * Mathf.PI) * 0.52f);
                    _visualRoot.localRotation = Quaternion.Euler(u * 380f, u * 540f, u * 180f);
                    float s = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.72f, 1.0f, u));
                    _visualRoot.localScale = Vector3.one * Mathf.Max(0.01f, s);
                }
                if (_defeatSpinTimer >= 1.05f)
                {
                    ClearActiveBubble();
                    Destroy(gameObject);
                }
                return;
            }

            if (_launchTimer >= 0f && !HasLanded)
            {
                if (_releasePending) ReleasePlunger();
                _launchTimer += dt;
                float u = Mathf.Clamp01(_launchTimer / LaunchDuration);
                Vector3 p = Vector3.Lerp(_launchStart, _launchLand, u);
                p.y += Mathf.Sin(u * Mathf.PI) * 0.42f;
                transform.position = p;
                // One tuck and extension, not 25 oscillations in 460 ms.
                AnimateLimbs(u, furious: true);
                if (u >= 1f)
                {
                    HasLanded = true;
                    transform.position = _launchLand;
                    CombatJuiceVFX.Instance?.SpawnBowlSpray(_launchLand + Vector3.up * .05f, .85f);
                    StudioAudioSystem.Instance?.PlaySfx("water_splash", 0.82f, 0.95f);
                    _bubbleIndex = 1;
                    EmitBark(_bubbleIndex);
                    _bubbleCooldown = 2.6f;
                }
                return;
            }

            _scuttleTime += dt;
            _strafeTimer -= dt;
            if (_strafeTimer <= 0f)
            {
                _strafeDir = -_strafeDir;
                _strafeTimer = 0.95f;
            }

            // Active crab AI: track player, weave, and perform telegraphed claw lunges
            var player = PlayerFPSController.Instance;
            Vector3 moveVec = _knockVel * dt;
            if (player != null)
            {
                Vector3 toPlayer = player.transform.position - transform.position;
                toPlayer.y = 0f;
                float dist = toPlayer.magnitude;
                Vector3 fwd = dist > 0.05f ? toPlayer / dist : transform.forward;
                transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(fwd, Vector3.up), dt * 8f);

                if (_lungeActive > 0f)
                {
                    _lungeActive -= dt;
                    moveVec += _lungeDir * (5.8f * dt);
                    if (!_lungeHitApplied && dist <= 1.25f)
                    {
                        _lungeHitApplied = true;
                        player.TakeDamage(8f, transform.position);
                        player.ApplyComedyKnockback(fwd * 3.6f + Vector3.up * 1.4f, null);
                    }
                }
                else if (_lungeWindup > 0f)
                {
                    _lungeWindup -= dt;
                    if (_visualRoot != null)
                        _visualRoot.localPosition = new Vector3(Mathf.Sin(_scuttleTime * 48f) * 0.025f, 0f, -0.05f);
                    if (_lungeWindup <= 0f)
                    {
                        _lungeDir = fwd;
                        _lungeActive = 0.26f;
                        _lungeHitApplied = false;
                        _lungeCooldown = 1.85f;
                        if (_visualRoot != null) _visualRoot.localPosition = Vector3.zero;
                        StudioAudioSystem.Instance?.PlaySfx("boss_impact", 0.55f, 1.35f);
                    }
                }
                else
                {
                    if (_visualRoot != null) _visualRoot.localPosition = Vector3.zero;
                    _lungeCooldown -= dt;
                    if (_lungeCooldown <= 0f && dist <= 2.5f && dist > 0.5f)
                    {
                        _lungeWindup = 0.42f;
                        _flashTimer = 0.22f;
                        StudioAudioSystem.Instance?.PlaySfx("ui_click", 0.48f, 0.72f);
                    }
                    else
                    {
                        float chaseSpeed = dist > 1.35f ? 2.15f : 0.4f;
                        // Let the player see the landing and read the first tell.
                        // Keep advancing immediately if they have backed away.
                        float step = Mathf.SmoothStep(0f, 1f, (_scuttleTime - FirstStepTime) / .32f);
                        moveVec += (fwd * chaseSpeed * (dist > 2f ? 1f : step)
                            + transform.right * (_strafeDir * 1.25f * step)) * dt;
                    }
                }
                moveVec = LimitApproach(player, moveVec, fwd, dist);
            }
            else
            {
                moveVec += transform.right * (_strafeDir * 1.35f * dt);
            }

            Vector3 nextPos = transform.position + moveVec;
            _knockVel = Vector3.MoveTowards(_knockVel, Vector3.zero, dt * 8f);

            // Clamp safely inside open Floor 2 restroom tile area (well clear of stall doors/dividers)
            transform.position = FloorPosition(nextPos);

            if (_bubbleCooldown > 0f)
            {
                _bubbleCooldown -= dt;
                if (_bubbleCooldown <= 0f)
                {
                    _bubbleIndex = (_bubbleIndex + 1) % BarkLines.Length;
                    EmitBark(_bubbleIndex);
                    _bubbleCooldown = 2.6f;
                }
            }

            AnimateLimbs(_scuttleTime, furious: false);
        }

        private static Vector3 FloorPosition(Vector3 p) =>
            new Vector3(Mathf.Clamp(p.x, -9.45f, -6.25f), .01f, Mathf.Clamp(p.z, -13.25f, -7.45f));

        private void AnimateLimbs(float t, bool furious)
        {
            float flight = furious ? Mathf.Clamp01(t) : 1f;
            float settle = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.58f, 1, flight));
            if (furious) t = .72f * flight * (1f - settle);
            float speed = furious ? 16f : 11f;
            if (_bodyShell)
            {
                float hop = Mathf.Abs(Mathf.Sin(t * speed)) * (furious ? 0.032f : 0.018f);
                _bodyShell.localPosition = new Vector3(0f, 0.165f + hop, 0f);
                _bodyShell.localRotation = Quaternion.Euler(
                    Mathf.Sin(t * 7f) * 3.5f,
                    0f,
                    Mathf.Cos(t * speed) * 4.5f);
            }

            // Snap left/right claws aggressively out of phase
            float snapL = Mathf.Max(0f, Mathf.Sin(t * 7.5f));
            float snapR = Mathf.Max(0f, Mathf.Sin(t * 7.5f + 1.8f));
            if (_clawArmL)
                _clawArmL.localRotation = _armLRest * Quaternion.Euler(-14f - 18f * snapL, 12f * Mathf.Sin(t * 4f), 0f);
            if (_clawArmR)
                _clawArmR.localRotation = _armRRest * Quaternion.Euler(-14f - 18f * snapR, -12f * Mathf.Sin(t * 4f), 0f);
            if (_clawTopL) _clawTopL.localRotation = _topLRest * Quaternion.Euler(-28f * snapL, 0f, 0f);
            if (_clawBotL) _clawBotL.localRotation = _botLRest * Quaternion.Euler(26f * snapL, 0f, 0f);
            if (_clawTopR) _clawTopR.localRotation = _topRRest * Quaternion.Euler(-28f * snapR, 0f, 0f);
            if (_clawBotR) _clawBotR.localRotation = _botRRest * Quaternion.Euler(26f * snapR, 0f, 0f);

            if (!_onTile)
            {
                // A single tuck before the last part of the drop. Straighten
                // the hips before the soles meet the physical tile height.
                float kick = 1f - settle;
                for (int i = 0; i < 3; i++)
                {
                    float lift = kick * (8f + 13f * (2 - i));
                    float curl = kick * (8f + 11f * i);
                    if (_legsL[i]) _legsL[i].localRotation = _legLRest[i] * Quaternion.Euler(lift, 0, curl);
                    if (_legsR[i]) _legsR[i].localRotation = _legRRest[i] * Quaternion.Euler(lift, 0, -curl);
                }
            }
            Step(flight);

            if (_eyeL) _eyeL.localRotation = _eyeLRest * Quaternion.Euler(Mathf.Sin(t * 6f) * 8f, Mathf.Cos(t * 4f) * 10f, 0f);
            if (_eyeR) _eyeR.localRotation = _eyeRRest * Quaternion.Euler(-Mathf.Sin(t * 6f) * 8f, Mathf.Cos(t * 4f) * 10f, 0f);
            if (_tailCable) _tailCable.localRotation = _tailRest * Quaternion.Euler(Mathf.Sin(t * 8f) * 9f, Mathf.Cos(t * 5f) * 12f, 0f);
        }

        // The six legs use one continuous surface each. Its four rings are
        // the attachment, knee, ankle and toe. Keep the two links on either
        // side of the knee rigid; the tiny toe bevel keeps its planted yaw.
        private sealed class Leg
        {
            private const int Ring = 12;
            private readonly Transform hip, joint;
            private readonly Mesh skin;
            private readonly Vector3[] source, points;
            private readonly Vector3[] pivot = new Vector3[4];
            private readonly Vector3 knee, shin, home, pole;
            private readonly float upper, lower, margin;
            private readonly Quaternion neutral;
            private Vector3 previous, toe, takeoff;
            private Quaternion sole, liftYaw;
            internal Vector3 Home { get; private set; }
            internal Vector3 Advance { get; private set; }
            internal float Gap => Vector3.Distance(toe, Home);

            internal static Leg Bind(Transform hip, Transform actor, int pair)
            {
                if (!hip || !hip.TryGetComponent<MeshFilter>(out var filter) ||
                    !filter.sharedMesh || !filter.sharedMesh.isReadable || filter.sharedMesh.vertexCount != 4 * Ring)
                    return null;
                return new Leg(hip, actor, filter, pair);
            }

            private Leg(Transform hip, Transform actor, MeshFilter filter, int pair)
            {
                this.hip = hip;
                joint = hip.childCount == 1 ? hip.GetChild(0) : null;
                var keep = actor.GetComponent<ProfileResources>();
                if (!keep) keep = actor.gameObject.AddComponent<ProfileResources>();
                skin = keep.Own(UnityEngine.Object.Instantiate(filter.sharedMesh));
                skin.MarkDynamic();
                filter.sharedMesh = skin;
                source = skin.vertices;
                points = new Vector3[source.Length];
                for (int i = 0; i < source.Length; i++)
                    pivot[i / Ring] += source[i] / Ring;
                knee = pivot[1] - pivot[0];
                shin = pivot[3] - pivot[1];
                upper = knee.magnitude;
                lower = shin.magnitude;
                var foot = actor.InverseTransformPoint(hip.TransformPoint(pivot[3]));
                // Fan the tips into three distinct lanes, including the
                // inner side of a turn. Guide the knees out of each other.
                float lane = 1 - pair;
                foot.z += .063f * lane;
                float inward = pair == 1 ? .014f : -.068f;
                foot.x += Mathf.Sign(foot.x) * inward;
                home = foot;
                pole = hip.InverseTransformDirection(actor.TransformDirection(
                    new Vector3(Mathf.Sign(foot.x) * .28f, 1f, .29f * lane)));
                neutral = Quaternion.Inverse(actor.rotation) * hip.rotation;
                for (int i = 3 * Ring; i < source.Length; i++)
                    margin = Mathf.Max(margin, -hip.TransformVector(source[i] - pivot[3]).y);
            }

            internal void Locate(Transform actor, float floor, bool start)
            {
                Home = actor.TransformPoint(home);
                Home = new Vector3(Home.x, floor + margin, Home.z);
                Advance = start ? Vector3.zero : Home - previous;
                previous = Home;
                if (start) Land(actor);
            }

            internal void Land(Transform actor)
            {
                toe = Home;
                sole = actor.rotation * neutral;
            }

            internal void Lift()
            {
                takeoff = toe;
                liftYaw = sole;
            }

            internal void Swing(Transform actor, float progress, float prediction)
            {
                float f = Mathf.SmoothStep(0f, 1f, progress);
                Vector3 goal = Home + Vector3.ClampMagnitude(Advance * prediction, .061f);
                toe = Vector3.Lerp(takeoff, goal, f);
                float rise = 4f * progress * (1f - progress);
                toe.y = Home.y + .048f * rise;
                sole = Quaternion.Slerp(liftYaw, actor.rotation * neutral, f);
            }

            internal bool AtLimit()
            {
                float d = Vector3.Distance(hip.InverseTransformPoint(toe), pivot[0]);
                return d > upper + lower - .015f || d < lower - upper + .021f;
            }

            internal void Pose(float weight)
            {
                var target = hip.InverseTransformPoint(toe);
                Vector3 direction = target - pivot[0];
                float length = Mathf.Clamp(direction.magnitude, lower - upper + .0002f, lower + upper - .0002f);
                direction.Normalize();
                // Stay on the upper branch of the solve, even on a pivot.
                var bend = Vector3.ProjectOnPlane(pole, direction);
                if (bend.sqrMagnitude < .0001f) bend = Vector3.ProjectOnPlane(knee, direction);
                float along = .5f * (length + (upper * upper - lower * lower) / length);
                var elbow = pivot[0] + along * direction +
                    Mathf.Sqrt(Mathf.Max(0, upper * upper - along * along)) * bend.normalized;
                var a = Quaternion.FromToRotation(knee, elbow - pivot[0]);
                var b = Quaternion.FromToRotation(shin, target - elbow);
                Put(0, pivot[0], a);
                Put(1, elbow, Quaternion.Slerp(a, b, .5f));
                Put(2, elbow + b * (pivot[2] - pivot[1]), b);
                Put(3, target, Quaternion.Inverse(hip.rotation) * sole);
                if (weight < 1f)
                    for (int i = 0; i < points.Length; i++)
                        points[i] = Vector3.Lerp(source[i], points[i], weight);
                if (joint) joint.localPosition = Vector3.Lerp(pivot[1], elbow, weight);
                skin.vertices = points;
                skin.RecalculateNormals();
                skin.RecalculateBounds();
            }

            private void Put(int ring, Vector3 at, Quaternion rotate)
            {
                for (int i = ring * Ring; i < (ring + 1) * Ring; i++)
                    points[i] = at + rotate * (source[i] - pivot[ring]);
            }
        }

        private bool _onTile;
        private int _swing;
        private bool _sprung;
        private float _transfer;

        private void Step(float flight)
        {
            bool airborne = flight < 1f;
            float dt = Time.deltaTime;
            bool spring = _lungeActive > 0;
            float drift = 0f, gap = 0f;
            foreach (var leg in _legs)
            {
                if (leg == null) continue;
                leg.Locate(transform, _tileTop + (airborne ? transform.position.y - _launchLand.y : 0f), !_onTile);
                drift = Mathf.Max(drift, leg.Advance.magnitude);
                gap = Mathf.Max(gap, leg.Gap);
            }
            if (_sprung && !spring && drift <= .135f)
            {
                foreach (var leg in _legs) leg?.Land(transform);
                _sprung = false;
            }
            else if (airborne || !_onTile)
            {
                _onTile = !airborne;
            }
            else if (spring || drift > .135f)
            {
                _sprung = true;
                // Both tripods clear the floor during the short spring.
                _transfer = 0f;
                foreach (var leg in _legs)
                {
                    if (leg == null) continue;
                    leg.Land(transform);
                    leg.Lift();
                    leg.Swing(transform, spring ? Mathf.Clamp(_lungeActive / .26f, .15f, .85f) : .5f, 0f);
                }
            }
            else if (_transfer > 0 || gap > .033f || drift > .011f)
            {
                if (_transfer <= 0f)
                {
                    for (int i = _swing; i < _legs.Length; i += 2)
                        _legs[i]?.Lift();
                }
                // Speed up the transfer on a sharp turn, or take an early
                // step if the supporting tripod is approaching full reach.
                bool early = false;
                for (int i = 1 - _swing; i < _legs.Length; i += 2)
                    if (_legs[i] != null && _legs[i].AtLimit()) early = true;
                float duration = Mathf.Lerp(.144f, .084f, Mathf.InverseLerp(.55f, 2.22f, drift / Mathf.Max(dt, .001f)));
                float increment = dt / duration;
                _transfer = early || _transfer + 1.28f * increment >= 1f ? 1f : _transfer + increment;
                for (int i = 0; i < _legs.Length; i++)
                {
                    var leg = _legs[i];
                    if (leg == null) continue;
                    if ((i & 1) == _swing)
                        leg.Swing(transform, _transfer, duration * .44f / Mathf.Max(dt, .001f));
                    else if (early)
                    {
                        leg.Lift();
                        leg.Swing(transform, .25f, 0f);
                    }
                }
                if (_transfer >= 1f)
                {
                    _transfer = 0f;
                    _swing = 1 - _swing;
                }
            }
            float extend = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.54f, .97f, flight));
            foreach (var leg in _legs) leg?.Pose(extend);
        }

        private void ClearActiveBubble()
        {
            if (_activeBubble != null)
            {
                Destroy(_activeBubble);
                _activeBubble = null;
            }
        }

        private void OnDestroy()
        {
            ClearActiveBubble();
        }

        // Transform-driven lunges bypass the controller's collision solver. Clip
        // inward travel at contact, keeping sidesteps, knockback and jumps intact.
        private Vector3 LimitApproach(PlayerFPSController player, Vector3 step, Vector3 direction, float distance)
        {
            if (!_playerCapsule || _playerCapsule.transform != player.transform)
                _playerCapsule = player.GetComponent<CharacterController>();
            if (!_playerCapsule || !_playerCapsule.enabled) return step;

            float lowerCap = player.transform.position.y + _playerCapsule.center.y
                - _playerCapsule.height * .5f + _playerCapsule.radius;
            float gap = Mathf.Max(0f, lowerCap - (transform.position.y + _hitCollider.center.y));
            float radius = _playerCapsule.radius + _hitCollider.radius;
            if (gap >= radius) return step;
            float room = Mathf.Max(0f, distance - Mathf.Sqrt(radius * radius - gap * gap));
            return step - direction * Mathf.Max(0f, Vector3.Dot(step, direction) - room);
        }

        private void EmitBark(int idx)
        {
            ClearActiveBubble();
            var b = BarkLines[idx % BarkLines.Length];
            _activeBubble = CombatJuiceVFX.Instance?.SpawnHologramBubble(
                transform.position + Vector3.up * 0.86f,
                LocalizationDB.T(b.ru, b.en, b.zh),
                2.2f,
                0.34f);
            if (_activeBubble != null && _activeBubble.TryGetComponent<HologramSpeechBubbleEffect>(out var fx))
            {
                fx.SetFollowTarget(transform, Vector3.up * 0.86f);
            }
        }

        public bool ApplyDamage(DamageInfo info)
        {
            if (IsDefeated || _hitCooldown > 0f) return false;
            _hitCooldown = 0.24f;
            _lungeWindup = 0f;
            _lungeActive = 0f;
            int step = info.Kind == DamageKind.Net ? 2 : 1;
            Health = Mathf.Max(0, Health - step);
            _flashTimer = 0.16f;

            Vector3 knock = info.HitDirection;
            knock.y = 0f;
            if (knock.sqrMagnitude < 0.01f) knock = -transform.forward;
            _knockVel = knock.normalized * 2.4f;

            Vector3 hp = info.HitPoint.sqrMagnitude > 0.01f ? info.HitPoint : transform.position + Vector3.up * 0.26f;
            CombatJuiceVFX.Instance?.SpawnImpactSparks(hp, Vector3.up, 22, new Color(1f, 0.56f, 0.22f));
            PlayerFPSController.Instance?.AddCameraShake(0.22f);
            if (info.Kind == DamageKind.SolderingIron)
                StudioAudioSystem.Instance?.PlaySfx("solder_zap", 0.72f, 1.05f);
            StudioAudioSystem.Instance?.PlaySfx("hitmarker", 0.78f, 1.05f);

            if (Health <= 0)
            {
                DefeatCrab();
            }
            return true;
        }

        private void DefeatCrab()
        {
            IsDefeated = true;
            _defeatSpinTimer = 0f;
            _knockVel = Vector3.zero;
            if (_hitCollider != null) _hitCollider.enabled = false;
            ClearActiveBubble();

            Vector3 burstPos = transform.position + Vector3.up * 0.32f;
            CombatJuiceVFX.Instance?.SpawnImpactSparks(burstPos, Vector3.up, 38, new Color(0.32f, 0.92f, 1f));
            CombatJuiceVFX.Instance?.SpawnImpactSparks(burstPos + Vector3.up * 0.08f, Vector3.up, 28, new Color(1f, 0.78f, 0.24f));
            StudioAudioSystem.Instance?.PlaySfx("shiny_sparkle", 0.80f, 1.08f);

            var gsm = GameStateManager.Instance;
            if (gsm != null) gsm.AddRareFrog();
            var player = PlayerFPSController.Instance;
            if (player != null) player.Health = Mathf.Min(player.MaxHealth, player.Health + 15f);

            _activeBubble = CombatJuiceVFX.Instance?.SpawnHologramBubble(
                transform.position + Vector3.up * 1.32f,
                LocalizationDB.T("УШЁЛ В БАГ-ТРЕКЕР!", "SENT TO BUG TRACKER!", "已送入漏洞追踪器！"),
                1.05f,
                0.34f);
            if (_activeBubble != null && _activeBubble.TryGetComponent<HologramSpeechBubbleEffect>(out var defeatFx))
            {
                defeatFx.SetFollowTarget(transform, Vector3.up * 1.32f);
            }
            gsm?.RequestBanner(
                string.Format(LocalizationDB.T(
                    "Клод-Краб пойман! Сдай редкого жабыча на стойке онбординга за ${0}.",
                    "Claude-Crab caught! Turn in your rare bug-frog at Onboarding for ${0}.",
                    "抓到克劳德蟹！将稀有漏洞蛙交给入职台，获得 ${0}。"), EconomyProgressionConfig.FrogUnitValue),
                3.4f);

            OnDefeated?.Invoke();
        }

        private void UpdateHitFlash(float dt)
        {
            if (_flashTimer <= 0f) return;
            _flashTimer = Mathf.Max(0f, _flashTimer - dt);
            float w = _flashTimer > 0f ? (_flashTimer / 0.16f) : 0f;
            foreach (var r in _renderers)
            {
                if (!r) continue;
                r.GetPropertyBlock(_flashBlock);
                _flashBlock.SetColor(EmissionId, new Color(1f, 0.65f, 0.35f) * (w * 2.2f));
                r.SetPropertyBlock(_flashBlock);
            }
        }
    }
}
