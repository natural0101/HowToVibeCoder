using System.Collections.Generic;
using HowToVibeCoder.Audio;
using HowToVibeCoder.Core;
using HowToVibeCoder.VFX;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace HowToVibeCoder.Entities
{
    public enum BugFrogTier
    {
        Hopper1Dollar = 0,
        Syntax2Dollar = 1,
        Crash4Dollar = 2,
        Hotfix8Dollar = 3
    }

    /// <summary>
    /// Hopping wind-up Jaba-frog NPC strictly capped at 3 on Floor 1 by BugFrogManager.
    /// Spawns real prop_bug_frog.glb (or prop_frog_jaba fallback) scaled cleanly on the marble floor
    /// with tier pigment tinting and lively squash-and-stretch hopping!
    /// Common frogs are hand-catchable via [E]; rare/epic frogs require CaptureNet strike!
    /// </summary>
    public sealed class BugFrogNPC : MonoBehaviour, IInteractable, IDamageable
    {
        public BugFrogTier Tier = BugFrogTier.Hopper1Dollar;
        public int DollarValue => EconomyProgressionConfig.FrogUnitValue;
        public bool RequiresNet = false;

        private Transform _visualRoot;
        private FrogClockwork _clockwork;
        private Transform _casting;
        private const float PerchScale = .645f;
        internal Vector3 MarkerTip => _clockwork ? _clockwork.Mark(transform, _airborne, _onCounter)
            : transform.position + Vector3.up*.15f;

        internal void PlaceEcho(Vector3 offset, float phase = 0f)
        {
            if (_caught || !_visualRoot) return;
            if (_clockwork) _clockwork.Nudge(transform.TransformDirection(offset), phase);
            else _visualRoot.localPosition = offset;
        }
        private float _hopCooldown;
        private bool _airborne;
        private bool _onCounter;
        internal bool InFlight => _airborne;

        internal void Perch(Vector3 at)
        {
            _onCounter = true;
            if (_casting) _casting.localScale = Vector3.one * PerchScale;
            transform.position = at;
            // The display model has a key on top. Let E reach it without stealing
            // the gaze ray through Veronika's face or blocking movement.
            var hit = GetComponent<SphereCollider>();
            hit.center = Vector3.up * .136f;
            hit.radius = .226f;
            FinishDisplayToy();
            var contact = GameObject.Find("ContactShadowAO");
            if (contact) _counterShade = contact.GetComponent<MeshRenderer>()?.sharedMaterial;
            _patch = Resources.GetBuiltinResource<Mesh>("Quad.fbx");
            _shelf = at - Vector3.up * .0024f;
        }

        private void FinishDisplayToy()
        {
            // Keep the eye highlights soft under the shelf lights. Link this receiver
            // to the much softer centre key and the room sun. The rest of the desk
            // keeps all its lamps. Layer 7 belongs to the first-person view model.
            const uint displayLayer = 1u << 6;
            var booth = VeronikaBoothController.Instance;
            if (booth && booth.CrystalBallLight && UniversalRenderPipeline.asset is { useRenderingLayers: true })
            {
                void Include(Light light)
                {
                    var data = light.GetUniversalAdditionalLightData();
                    data.renderingLayers = (uint)data.renderingLayers | displayLayer;
                }
                Include(booth.CrystalBallLight);
                if (RenderSettings.sun) Include(RenderSettings.sun);
                foreach (var renderer in _visualRoot.GetComponentsInChildren<Renderer>(true))
                    renderer.renderingLayerMask = displayLayer;
            }

            // Only the private copies made for this instance. Never repaint the shared
            // pupils, LEDs or brass key, and keep the PCB and belly distinct from the shell.
            foreach (var m in _ownedMaterials)
            {
                string name = m.name.ToLowerInvariant();
                Color paint;
                if (name.Contains("frog_shell")) paint = new Color32(89, 190, 85, 255);
                else if (name.Contains("frog_belly")) paint = new Color32(227, 213, 155, 255);
                else if (name.Contains("frog_metal")) paint = new Color32(42, 48, 56, 255);
                else if (name.Contains("frog_pcb")) paint = new Color32(16, 86, 45, 255);
                else continue;
                if (m.HasProperty("baseColorFactor")) m.SetVector("baseColorFactor", paint);
                if (m.HasProperty("diffuseFactor")) m.SetVector("diffuseFactor", paint);
                if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", paint);
                if (m.HasProperty("_Color")) m.SetColor("_Color", paint);
            }
        }

        internal void WindUp()
        {
            if (!_onCounter || _caught) return;
            if (_clockwork) _clockwork.Reply();
            if (!_airborne) _hopCooldown = WindupDuration;
        }
        private Vector3 _hopStart;
        private Vector3 _hopEnd;
        private float _hopElapsed;
        private const float HopDuration = 0.46f;
        private const float LandingSettle = 0.16f;
        private const float WindupDuration = 0.30f;
        private float _takeoffHeight = 1f;
        private Quaternion _takeoffPitch = Quaternion.identity;
        private float _landingTimeLeft;
        private bool _caught;
        internal bool IsCaught => _caught;
        internal Vector3 SaveLanding => _airborne ? _hopEnd : transform.position;
        private Vector3 _spawnAnchor;
        private bool _departmentWander;
        private List<Material> _ownedMaterials = new();
        private Color _shellTint;
        private readonly List<(Material material, int emission, Color rest, Color glint)> _windupAccents = new();
        private float _idlePhase;
        private float _windupGlint;
        private static readonly RaycastHit[] HopHits = new RaycastHit[24];

        public void Initialize(BugFrogTier tier, Vector3 spawnPos)
        {
            Tier = tier;
            _spawnAnchor = spawnPos;
            _departmentWander = GameStateManager.Instance && GameStateManager.Instance.CurrentFloor > 1;
            transform.position = new Vector3(spawnPos.x, 0.01f, spawnPos.z);

            Color32 tint;
            switch (tier)
            {
                case BugFrogTier.Syntax2Dollar:
                    RequiresNet = false;
                    tint = new Color32(48, 224, 245, 255);
                    break;
                case BugFrogTier.Crash4Dollar:
                    RequiresNet = true;
                    tint = new Color32(246, 74, 58, 255);
                    break;
                case BugFrogTier.Hotfix8Dollar:
                    RequiresNet = true;
                    tint = new Color32(255, 212, 62, 255);
                    break;
                default:
                    RequiresNet = false;
                    tint = new Color32(96, 232, 78, 255);
                    break;
            }

            _shellTint = tint;
            BuildVisual(tint);
            _hopCooldown = UnityEngine.Random.Range(0.4f, 1.3f);
            _idlePhase = _hopCooldown * 5f;
        }

        private void BuildVisual(Color32 tint)
        {
            var vr = new GameObject("FrogVisualRoot");
            vr.transform.SetParent(transform, false);
            _visualRoot = vr.transform;

            GameObject model = RuntimeModelLoader.TryInstantiateModel("Characters", "prop_bug_frog", _visualRoot)
                ?? RuntimeModelLoader.TryInstantiateModel("Characters", "prop_frog_jaba", _visualRoot)
                ?? RuntimeModelLoader.TryInstantiateModel("Environment", "prop_frog_jaba", _visualRoot);

            if (model != null)
            {
                foreach (var c in model.GetComponentsInChildren<Collider>(true))
                {
                    Destroy(c);
                }
                model.transform.localPosition = Vector3.zero;
                model.transform.localRotation = Quaternion.identity;
                // The catch volume and reach are independent of the visible shell.
                // A 171 mm original is palm sized on the counter; a little larger on tile.
                _casting = model.transform;
                _casting.localScale = Vector3.one * (Tier == BugFrogTier.Hotfix8Dollar ? .843f : .76f);
                ApplyTierTint(model, tint, Tier == BugFrogTier.Hotfix8Dollar);
                _clockwork = FrogClockwork.Fit(model,Tier);
            }
            else
            {
                var body = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                body.name = "FrogBody";
                body.transform.SetParent(_visualRoot, false);
                body.transform.localPosition = new Vector3(0f, .056f, 0f);
                body.transform.localScale = new Vector3(.143f, .11f, .15f);
                Destroy(body.GetComponent<Collider>());
                var bodyMaterial = RuntimeModelLoader.CreateUrpLitMaterial(tint, 0.25f, 0.6f, (Color)tint * 0.25f);
                body.GetComponent<Renderer>().sharedMaterial = bodyMaterial;
                if (bodyMaterial) _ownedMaterials.Add(bodyMaterial);
            }

            if (GetComponent<SphereCollider>() == null)
            {
                var col = gameObject.AddComponent<SphereCollider>();
                col.center = new Vector3(0f, 0.18f, 0f);
                col.radius = 0.36f;
            }
        }

        private void ApplyTierTint(GameObject model, Color32 tint, bool goldGlow)
        {
            Color blended = Color.Lerp(Color.white, tint, 0.72f);
            foreach (var r in model.GetComponentsInChildren<Renderer>(true))
            {
                var mats = r.sharedMaterials;
                for (int i = 0; i < mats.Length; i++)
                {
                    var source = mats[i];
                    if (!source) continue;
                    string mn = source.name.ToLowerInvariant();
                    if (mn.Contains("pupil") || mn.Contains("led") ||
                        (goldGlow && (mn.Contains("metal") || mn.Contains("pcb")))) continue;
                    var m = mats[i] = new Material(source);
                    _ownedMaterials.Add(m);
                    bool eye = mn.Contains("eye");
                    if (eye || mn.Contains("brass") || mn.Contains("key") || mn.Contains("coil"))
                    {
                        bool gltf = m.HasProperty("emissiveFactor");
                        int emission = Shader.PropertyToID(gltf ? "emissiveFactor" : "_EmissionColor");
                        if (m.HasProperty(emission))
                        {
                            string keyword = gltf ? "_EMISSIVE" : "_EMISSION";
                            Color rest = m.IsKeywordEnabled(keyword) ? m.GetColor(emission) : Color.black;
                            m.EnableKeyword(keyword);
                            m.SetColor(emission, rest);
                            _windupAccents.Add((m, emission, rest, eye
                                ? new Color(0.45f, 0.62f, 0.66f) : new Color(0.95f, 0.45f, 0.075f)));
                        }
                        continue;
                    }
                    // Keep the ivory belly, winding key and dark fittings legible.
                    // A strong uniform emissive made the rare frog a flat yellow silhouette.
                    bool belly = mn.Contains("belly");
                    Color paint = !goldGlow ? blended : belly
                        ? new Color(1f, .88f, .54f) : new Color(1f, .63f, .09f);
                    if (m.HasProperty("baseColorFactor")) m.SetVector("baseColorFactor", paint);
                    if (m.HasProperty("diffuseFactor")) m.SetVector("diffuseFactor", paint);
                    if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", paint);
                    if (m.HasProperty("_Color")) m.SetColor("_Color", paint);
                    if (goldGlow)
                    {
                        var goldEm = belly ? new Color(.055f, .034f, .009f) : new Color(.17f, .079f, .006f);
                        if (m.HasProperty("emissiveFactor"))
                        {
                            m.EnableKeyword("_EMISSIVE");
                            m.SetVector("emissiveFactor", goldEm);
                        }
                        if (m.HasProperty("_EmissionColor"))
                        {
                            m.EnableKeyword("_EMISSION");
                            m.SetColor("_EmissionColor", goldEm);
                        }
                    }
                }
                r.sharedMaterials = mats;
            }
        }

        private void OnDestroy()
        {
            if (_ownedMaterials == null) return; // The detached catch visual now owns these.
            foreach (var material in _ownedMaterials)
            {
                if (!material) continue;
                if (Application.isPlaying) Destroy(material);
                else DestroyImmediate(material);
            }
        }

        private void SetWindupGlint(float strength)
        {
            if (strength == _windupGlint) return;
            _windupGlint = strength;
            foreach (var accent in _windupAccents)
                accent.material.SetColor(accent.emission, accent.rest + accent.glint * strength);
        }

        private Vector3 _shelf;
        private Material _counterShade;
        private Mesh _patch;

        // Support plane of the winding toy at 1.55 scale. Mirror each pair
        // of toes; a roll bears on one foot, a nod transfers to the next.
        // Never displace the interaction target or the actual hop trajectory.
        private void SupportToy(float weight)
        {
            Vector3 axis = Vector3.Scale(Quaternion.Inverse(_visualRoot.localRotation)
                * Vector3.up, _visualRoot.localScale);
            float roll = Mathf.Abs(axis.x);
            float Sole(float x, float y, float z) => x * roll - y * axis.y - z * axis.z;
            float front = Mathf.Max(Sole(.07750f, 0, .10540f), Sole(.08225f, .00094f, .11567f));
            front = Mathf.Max(front, Sole(.07750f, .00094f, .11726f));
            float back = Mathf.Max(Sole(.12090f, 0, -.00620f), Sole(.12640f, .00106f, -.02312f));
            back = Mathf.Max(back, Sole(.13950f, .00078f, .03410f));
            _visualRoot.localPosition = Vector3.up * ((Mathf.Max(front, back) * PerchScale / 1.55f - .0024f) * weight);
        }

        private void LateUpdate()
        {
            if (_caught) return;
            if (_clockwork && GameStateManager.Instance is { CurrentScreen: GameScreen.Playing } game && Time.deltaTime > 0f)
            {
                _clockwork.Animate(transform, _onCounter, _airborne, Mathf.Clamp01(_hopElapsed / HopDuration),
                    Mathf.Clamp01(1f - _hopCooldown / WindupDuration), 1f - _landingTimeLeft / LandingSettle,
                    game.CurrentFloor, Time.deltaTime);
            }
            if (!_onCounter)
            {
                if (_clockwork && GameStateManager.Instance) _clockwork.DrawContact(GameStateManager.Instance.CurrentFloor);
                return;
            }
            if (!_counterShade || !_patch) return;
            float size = Mathf.Clamp01(1f - (transform.position.y - _shelf.y - .0024f) * 11f);
            if (size <= 0f) return;
            Graphics.RenderMesh(new RenderParams(_counterShade), _patch, 0,
                Matrix4x4.TRS(_shelf, Quaternion.Euler(90f, 0, 0), new Vector3(.295f * PerchScale * size, .209f * PerchScale * size, 1)));
        }

        private void Update()
        {
            var gsm = GameStateManager.Instance;
            if (_caught || gsm == null || gsm.CurrentScreen != GameScreen.Playing) return;

            float dt = Time.deltaTime;
            if (_airborne)
            {
                _hopElapsed += dt;
                float t = Mathf.Clamp01(_hopElapsed / HopDuration);
                Vector3 pos = Vector3.Lerp(_hopStart, _hopEnd, t);
                float arc = Mathf.Sin(t * Mathf.PI);
                pos.y = _onCounter ? _hopStart.y + arc * .145f : .01f + arc * .62f;
                transform.position = pos;

                if (_visualRoot != null)
                {
                    SetWindupGlint(Mathf.MoveTowards(_windupGlint, 0f, dt * 7f));
                    if (!_clockwork) AirFallback(t);
                }

                if (t >= 1f)
                {
                    _airborne = false;
                    _hopCooldown = _onCounter ? UnityEngine.Random.Range(3.2f, 5f) :
                        UnityEngine.Random.Range(0.65f, 1.65f);
                    if (_visualRoot != null)
                    {
                        _landingTimeLeft = LandingSettle;
                        if (!_clockwork)
                        {
                            _visualRoot.localScale = new Vector3(1.09f, 0.84f, 1.09f);
                            _visualRoot.localRotation = Quaternion.identity;
                            if (_onCounter) SupportToy(1f);
                        }
                    }
                }
            }
            else
            {
                _hopCooldown -= dt;
                if (_visualRoot != null)
                {
                    _idlePhase += dt * 6.5f;
                    _landingTimeLeft = Mathf.Max(0f, _landingTimeLeft - dt);
                    float windup = Mathf.Clamp01(1f - _hopCooldown / WindupDuration);
                    float crouch = Mathf.SmoothStep(0f, 1f, (windup - 0.25f) / 0.53f);
                    float coilRock = Mathf.Sin(windup * Mathf.PI * 3f) * crouch;
                    SetWindupGlint(crouch * (0.76f + 0.24f * coilRock) * (_onCounter ? .35f : 1f));
                    if (!_clockwork) IdleFallback(windup, crouch, coilRock);
                }
                if (_hopCooldown <= 0f) StartHop();
            }
        }

        // The small geometric fallback has no hinges or separate paws.
        private void AirFallback(float t)
        {
            float pushOff = Mathf.SmoothStep(0f, 1f, t / 0.20f);
            float stretch = Mathf.Lerp(_takeoffHeight, 1f + Mathf.Sin(t * Mathf.PI) * 0.22f, pushOff);
            Quaternion pitch = Quaternion.Euler(-14f * Mathf.Sin(t * 2f * Mathf.PI), 0f, 0f);
            _visualRoot.localRotation = Quaternion.Slerp(_takeoffPitch, pitch, pushOff);
            float inv = 1f / Mathf.Sqrt(stretch);
            _visualRoot.localScale = new Vector3(inv, stretch, inv);
            if (_onCounter) SupportToy(1f - pushOff);
        }

        private void IdleFallback(float windup, float crouch, float coilRock)
        {
            float idleSquash = 1f + Mathf.Sin(_idlePhase) * 0.04f;
            float rise = Mathf.SmoothStep(0f, 1f, windup / 0.25f);
            idleSquash = Mathf.Lerp(Mathf.Lerp(idleSquash, 1.09f, rise), _onCounter ? .78f : .67f, crouch);
            _visualRoot.localRotation = Quaternion.Euler(Mathf.Lerp(-5f * rise, 9f, crouch), 0f, 2.4f * coilRock);
            idleSquash = Mathf.Lerp(idleSquash, 0.84f, _landingTimeLeft / LandingSettle);
            _visualRoot.localScale = new Vector3(1f / Mathf.Sqrt(idleSquash), idleSquash, 1f / Mathf.Sqrt(idleSquash));
            if (_onCounter) SupportToy(1f);
        }

        private void StartHop()
        {
            if (_clockwork) _clockwork.Takeoff(_airborne && !_onCounter ? transform.position.y - .01f : 0f);
            _airborne = true;
            _hopElapsed = 0f;
            if (_visualRoot != null)
            {
                _takeoffHeight = _visualRoot.localScale.y;
                _takeoffPitch = _visualRoot.localRotation;
            }
            _hopStart = transform.position;
            if (_onCounter)
            {
                _hopEnd = _hopStart;
                return;
            }
            float angle = UnityEngine.Random.Range(0f, Mathf.PI * 2f);
            float dist = UnityEngine.Random.Range(1.2f, 2.6f);
            Vector3 target = _hopStart + new Vector3(Mathf.Cos(angle) * dist, 0f, Mathf.Sin(angle) * dist);
            if (_departmentWander)
            {
                // Later departments have different room plans: stay near this physical nest.
                target.x = Mathf.Clamp(target.x, _spawnAnchor.x - 3.2f, _spawnAnchor.x + 3.2f);
                target.z = Mathf.Clamp(target.z, _spawnAnchor.z - 3.2f, _spawnAnchor.z + 3.2f);
            }
            else
            {
                // A free landing doesn't guarantee a clear arc: never hop
                // through a partition, past the reception desk or into the stairwell.
                target.x = Mathf.Clamp(target.x, -8.2f, 8.2f);
                target.z = Mathf.Clamp(target.z, 2.2f, 13.4f);
                if (!Physics.Raycast(target + Vector3.up * .07f, Vector3.down, .16f, ~0, QueryTriggerInteraction.Ignore))
                    target = _hopStart;
            }
            Vector3 travel = target - _hopStart; travel.y = 0;
            if (travel.sqrMagnitude > .0001f)
            {
                int count = Physics.SphereCastNonAlloc(_hopStart + Vector3.up * .4f, .26f,
                    travel.normalized, HopHits, travel.magnitude, ~0, QueryTriggerInteraction.Ignore);
                for (int i = 0; i < count; i++)
                    if (HopHits[i].collider && !HopHits[i].transform.IsChildOf(transform)) { target = _hopStart; break; }
            }
            target.y = 0.01f;
            if (Physics.CheckSphere(target + Vector3.up*.39f,.30f,~0,QueryTriggerInteraction.Ignore))
                target = _hopStart;
            _hopEnd = target;

            Vector3 dir = _hopEnd - _hopStart;
            dir.y = 0f;
            if (dir.sqrMagnitude > 0.01f) transform.rotation = Quaternion.LookRotation(dir.normalized);
        }

        public bool CanInteract()
        {
            var gsm = GameStateManager.Instance;
            return !_caught && gsm != null && gsm.CurrentScreen == GameScreen.Playing;
        }

        public string GetPromptText()
        {
            if (_onCounter)
                return LocalizationDB.T("[E] Поймать жабыча", "[E] Catch bug-frog", "[E] 抓住漏洞蛙");
            int value = DollarValue;
            string label = Tier switch
            {
                BugFrogTier.Syntax2Dollar => LocalizationDB.FormatT("Кэш-жабыч (${0})", "Cache-Frog (${0})", value),
                BugFrogTier.Crash4Dollar => LocalizationDB.FormatT("Краш-жабыч 500 (${0} — Сачок!)", "Crash-Frog 500 (${0} — Net!)", value),
                BugFrogTier.Hotfix8Dollar => LocalizationDB.FormatT("Золотой Хотфикс-жабыч (${0} — Сачок!)", "Golden Hotfix-Frog (${0} — Net!)", value),
                _ => LocalizationDB.FormatT("Жабыч-баг (${0})", "Bug-Frog (${0})", value)
            };
            return $"[E] {label}";
        }

        public void Interact(GameObject interactor)
        {
            if (_caught) return;
            if (RequiresNet && (GameStateManager.Instance == null || !GameStateManager.Instance.HasWeapon(WeaponType.CaptureNet)))
            {
                GameStateManager.Instance?.RequestBanner(
                    GameStateManager.Instance && !GameStateManager.Instance.MetVeronika
                        ? LocalizationDB.T("Выскальзывает! Вероника на стойке выдаёт сачок.",
                            "Too slippery! Get a free net at the HR desk.", "太滑了！去人事部前台免费领捕网。")
                        : LocalizationDB.T("Выскальзывает из голых рук — купи сачок за $15 у Вероники!",
                            "Too slippery for bare hands — buy the Capture Net ($15) from Veronika!", "太滑了，找维罗妮卡花 $15 买捕网！"),
                    2.6f);
                StartHop();
                return;
            }
            CatchFrog();
        }

        public bool ApplyDamage(DamageInfo info)
        {
            if (_caught) return false;
            if (info.Kind == DamageKind.Net || !RequiresNet)
            {
                CatchFrog();
                return true;
            }
            return false;
        }

        private void CatchFrog()
        {
            if (_caught) return;
            _caught = true;
            GameStateManager.Instance?.AddPocketFrog();
            StudioAudioSystem.Instance?.PlaySfx("case_tick", 0.85f, 1.35f);
            // End interaction/ownership immediately, even during the last hop. Only the
            // collider-free painted toy finishes the motion; never clone the live NPC.
            if (_visualRoot && FrogCatchFlight.TryLaunch(_visualRoot, _shellTint, _ownedMaterials))
                _ownedMaterials = null;
            Destroy(gameObject);
        }
    }


}
