using System.Collections.Generic;
using HowToVibeCoder.Audio;
using HowToVibeCoder.Core;
using HowToVibeCoder.EnvironmentFX;
using HowToVibeCoder.Player;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace HowToVibeCoder.Entities
{
    /// <summary>
    /// Lightweight Floor 1 Office Prop Chaos Physics manager.
    /// - Auto-initializes after scene load and scans ONLY small decorative non-station office props
    ///   (chairs, pizza stacks, coffee cups, node_modules crates, trash bins, extinguishers, coat racks, server carts).
    /// - Keeps props zero-cost kinematic/unattached until struck by TriggerBlast(center, radius, force),
    ///   then wakes a Rigidbody for scatter physics and clatter SFX. PhysX sleeps each body at rest.
    /// - Automatically subscribes to WeaponSystem.Instance.OnWeaponFired (SawedOff, Belt, MicroUzi)
    ///   without requiring edits to WeaponSystem.cs.
    /// </summary>
    public sealed class OfficePropChaos : MonoBehaviour
    {
        public static OfficePropChaos Instance { get; private set; }
        Material _sheet;
        internal Material Sheet
        {
            get
            {
                if (!_sheet)
                {
                    _sheet = RuntimeModelLoader.CreateUrpLitMaterial(new Color32(239, 235, 222, 255), 0f, .18f);
                    if (_sheet) _sheet.name = "Loose A4 stock";
                }
                return _sheet;
            }
        }
        public int TrackedPropCount => _props.Count;
        public int AwakePropCount
        {
            get
            {
                int n = 0;
                for (int i = 0; i < _props.Count; i++) if (_props[i].Rb != null && !_props[i].Rb.isKinematic && !_props[i].Rb.IsSleeping()) n++;
                return n;
            }
        }

        private const float MaxScatterSpeed = 7f;
        private const float MaxSpinSpeed = 5f;
        private const float MinClatterInterval = 0.09f;
        private const float EmptyScanInterval = 1f;

        private static readonly string[] AllowedPropTokens =
        {
            "prop_office_chair",
            "prop_reception_chair",
            "prop_pizza_stack",
            "prop_node_modules_crate",
            "prop_trash_bin",
            "prop_extinguisher",
            "prop_coat_rack",
            "prop_server_cart",
            // Scene-builder Prop_{i}_{kind} naming variants for matching small items
            "officechair",
            "receptionchair",
            "pizzastack",
            "nodemodules",
            "trashbin",
            "extinguisher",
            "coatrack",
            "servercart"
        };

        private static readonly string[] ExcludedNameTokens =
        {
            "kyc_barricade",
            "prop_kyc_barricade",
            "elevator",
            "quarantine",
            "wall",
            "marblefloor",
            "groundplane",
            "bench",
            "veronika",
            "destructibleboss",
            "boss",
            "player",
            "hero",
            "galley",
            "watercooler",
            "water_cooler",
            "coffee_machine",
            "bug_tracker",
            "contract_board",
            "workstation",
            "dualmonitordesk",
            "meetingdesk",
            "leathersofa",
            "pottedficus",
            "vendingmachine",
            "xerox",
            "filingcabinet",
            "whiteboard",
            "pendant",
            "ceiling"
        };

        private enum Deskware { None, Mug, Folder }

        private sealed class ChaosPropEntry
        {
            public GameObject Go;
            public Transform Tr;
            public Rigidbody Rb;
            public float Mass;
            public Deskware Item;
            public Vector3 LocalCenter;
            public Vector3 RestPosition;
            public Quaternion RestRotation;
            public bool PhysicsReady;
        }

        private readonly List<ChaosPropEntry> _props = new List<ChaosPropEntry>(64);
        private readonly HashSet<int> _registeredIds = new HashSet<int>();
        private WeaponSystem _subscribedWeaponSystem;
        private float _lastClatterTime = -10f;
        private float _rescanRetryTimer;
        private float _nextEmptyScanAt;
        private bool _sceneScanned;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void AutoBootstrap()
        {
            EnsureInstance();
        }

        public static OfficePropChaos EnsureInstance()
        {
            if (Instance != null) return Instance;
            var existing = FindFirstObjectByType<OfficePropChaos>();
            if (existing != null)
            {
                Instance = existing;
                return existing;
            }
            var go = new GameObject("OfficePropChaosManager");
            var mgr = go.AddComponent<OfficePropChaos>();
            if (Application.isPlaying) DontDestroyOnLoad(go);
            return mgr;
        }

        /// <summary>
        /// Public API contract: scatters small nearby office props around center within radius.
        /// Safe to call from Boss attacks, DestructibleBossCover shatters, Weapons, or VFX.
        /// </summary>
        public static void TriggerBlast(Vector3 center, float radius, float force)
        {
            var inst = Instance != null ? Instance : EnsureInstance();
            if (inst == null) return;
            inst.ApplyBlastInternal(center, radius, force, center, Vector3.zero, 180f);
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
            SceneManager.sceneLoaded += HandleSceneLoaded;
        }

        private void Start()
        {
            if (!_sceneScanned) ScanSceneProps();
            TrySubscribeWeaponSystem();
        }

        private void OnDestroy()
        {
            SceneManager.sceneLoaded -= HandleSceneLoaded;
            UnsubscribeWeaponSystem();
            if (_sheet) Destroy(_sheet);
            if (Instance == this) Instance = null;
        }

        private void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            _sceneScanned = false;
            _rescanRetryTimer = 0.25f;
            ScanSceneProps();
            TrySubscribeWeaponSystem();
        }

        private void TrySubscribeWeaponSystem()
        {
            var ws = WeaponSystem.Instance;
            if (ws == null) return;
            if (_subscribedWeaponSystem == ws) return;

            UnsubscribeWeaponSystem();
            ws.OnWeaponFired += HandleWeaponFired;
            _subscribedWeaponSystem = ws;
        }

        private void UnsubscribeWeaponSystem()
        {
            if (_subscribedWeaponSystem != null)
            {
                _subscribedWeaponSystem.OnWeaponFired -= HandleWeaponFired;
                _subscribedWeaponSystem = null;
            }
        }

        private void HandleWeaponFired(WeaponType weapon, Vector3 origin, Vector3 dir)
        {
            // A hot contact tool has no blast impulse on nearby office props.
            if (weapon == WeaponType.SolderingIron) return;
            Vector3 fwd = dir.sqrMagnitude > 0.0001f ? dir.normalized : Vector3.forward;

            switch (weapon)
            {
                case WeaponType.SawedOff:
                    // Big cone blast right in front of the double-barrel scattergun
                    ApplyBlastInternal(origin + fwd * 2.4f, 6.5f, 11.0f, origin, fwd, 68f);
                    break;

                case WeaponType.Belt:
                    // Close-range whip scatter
                    ApplyBlastInternal(origin + fwd * 1.55f, 2.8f, 6.0f, origin, fwd, 85f);
                    break;

                case WeaponType.MicroUzi:
                {
                    // Impact pop at bullet strike point
                    Vector3 impactPoint = origin + fwd * 4.5f;
                    var player = PlayerFPSController.Instance;
                    if (player != null && player.WorldRay(new Ray(origin, fwd), 46f, out RaycastHit hit, QueryTriggerInteraction.Ignore))
                    {
                        impactPoint = hit.point;
                    }
                    else if (Physics.Raycast(origin + fwd * 0.45f, fwd, out RaycastHit rawHit, 46f, ~0, QueryTriggerInteraction.Ignore))
                    {
                        impactPoint = rawHit.point;
                    }
                    ApplyBlastInternal(impactPoint, 2.0f, 4.5f, impactPoint, Vector3.zero, 180f);
                    break;
                }

            }
        }

        public void ScanSceneProps()
        {
            _registeredIds.Clear();
            for (int i = _props.Count - 1; i >= 0; i--)
            {
                var entry = _props[i];
                if (entry.Go == null || !entry.Go.activeInHierarchy)
                    _props.RemoveAt(i);
                else
                    _registeredIds.Add(entry.Go.GetInstanceID());
            }

            int previousCount = _props.Count;
            var allTransforms = FindObjectsByType<Transform>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            for (int i = 0; i < allTransforms.Length; i++)
            {
                Transform t = allTransforms[i];
                if (t == null) continue;
                GameObject go = t.gameObject;
                if (!go.activeInHierarchy) continue;
                if (go.scene.name == null) continue;

                DestructibleOfficeProp.Bind(t);
                string lower = go.name.ToLowerInvariant();
                Deskware item = ClassifyDeskware(lower);
                if (item == Deskware.None && !MatchesAllowedToken(lower)) continue;
                if (go.GetComponentInParent<DestructibleOfficeProp>() || DestructibleOfficeProp.IsLooseDebris(go)) continue;
                if (IsExcludedHierarchy(t, item)) continue;
                if (_registeredIds.Contains(go.GetInstanceID()) || HasRegisteredAncestor(t)) continue;

                // Must have visible geometry and small/medium prop dimensions
                if (!TryComputeCombinedBounds(go, out Bounds bounds)) continue;
                if (bounds.size.x > 2.5f || bounds.size.y > 2.6f || bounds.size.z > 2.5f) continue;
                if (bounds.size.sqrMagnitude < 0.004f) continue;

                var entry = new ChaosPropEntry
                {
                    Go = go,
                    Tr = t,
                    Rb = go.GetComponent<Rigidbody>(),
                    Mass = EstimatePropMass(lower, item),
                    Item = item,
                    LocalCenter = t.InverseTransformPoint(bounds.center),
                    RestPosition = t.position,
                    RestRotation = t.rotation
                };

                _props.Add(entry);
                _registeredIds.Add(go.GetInstanceID());
            }

            // Scene queries are unsorted: an imported mesh can match before its prop root.
            // Only the outer prop gets a body, otherwise two colliders fight on the first hit.
            for (int i = _props.Count - 1; i >= previousCount; i--)
            {
                var entry = _props[i];
                if (HasRegisteredAncestor(entry.Tr))
                {
                    _props.RemoveAt(i);
                    continue;
                }
                // Small deskware often ships without colliders. A direct shot must hit it
                // rather than the wall behind it, even before its first physics impulse.
                if (entry.Item != Deskware.None) EnsurePropCollider(entry.Go);
                if (entry.Rb != null)
                {
                    entry.Rb.isKinematic = true;
                    entry.Rb.Sleep();
                }
            }

            _sceneScanned = true;
            _nextEmptyScanAt = Time.time + EmptyScanInterval;
        }

        private void Update()
        {
            if (_subscribedWeaponSystem == null)
            {
                TrySubscribeWeaponSystem();
            }

            if (_rescanRetryTimer > 0f)
            {
                _rescanRetryTimer -= Time.deltaTime;
                if (_rescanRetryTimer <= 0f && _props.Count == 0)
                {
                    ScanSceneProps();
                }
            }
        }

        private void FixedUpdate()
        {
            for (int i = _props.Count - 1; i >= 0; i--)
            {
                var entry = _props[i];
                if (entry.Go == null)
                {
                    _props.RemoveAt(i);
                    continue;
                }

                Rigidbody rb = entry.Rb;
                if (rb == null || rb.isKinematic || rb.IsSleeping()) continue;

                // Only recover genuinely lost props. Normal contact with desks, steps and floors
                // belongs to PhysX, not a world-space clamp on the model's (often offset) pivot.
                if (rb.position.y >= entry.RestPosition.y - 8f) continue;
                rb.linearVelocity = Vector3.zero;
                rb.angularVelocity = Vector3.zero;
                rb.isKinematic = true;
                rb.position = entry.RestPosition;
                rb.rotation = entry.RestRotation;
            }
        }

        private void ApplyBlastInternal(Vector3 center, float radius, float force, Vector3 coneOrigin, Vector3 coneForward, float coneHalfAngleDeg)
        {
            if (radius <= 0.05f || force <= 0.05f) return;
            // Still discover late props, but don't traverse the whole scene for every Uzi shot.
            if (!_sceneScanned || (_props.Count == 0 && Time.time >= _nextEmptyScanAt)) ScanSceneProps();

            float rSq = radius * radius;
            bool useCone = coneForward.sqrMagnitude > 0.5f && coneHalfAngleDeg < 175f;
            float cosThresh = useCone ? Mathf.Cos(coneHalfAngleDeg * Mathf.Deg2Rad) : -1f;
            int affectedCount = 0;
            Vector3 firstHitPos = center;

            for (int i = _props.Count - 1; i >= 0; i--)
            {
                var entry = _props[i];
                if (entry.Tr == null || entry.Go == null)
                {
                    _props.RemoveAt(i);
                    continue;
                }
                if (!entry.Go.activeInHierarchy) continue;

                Vector3 pos = entry.Tr.TransformPoint(entry.LocalCenter);
                Vector3 delta = pos - center;
                float distSq = delta.sqrMagnitude;
                if (distSq > rSq) continue;
                if (entry.Item != Deskware.None && DestructibleOfficeProp.IsLooseDebris(entry.Go)) continue;

                if (useCone)
                {
                    Vector3 fromOrigin = pos - coneOrigin;
                    if (fromOrigin.sqrMagnitude > 0.36f)
                    {
                        float dot = Vector3.Dot(coneForward, fromOrigin.normalized);
                        if (dot < cosThresh) continue;
                    }
                }

                float dist = Mathf.Sqrt(distSq);
                float falloff = 1f - Mathf.SmoothStep(0f, 1f, dist / radius);

                if (falloff <= 0f) continue;
                WakeAndLaunchEntry(entry, pos - (useCone ? coneOrigin : center), coneForward, force * falloff);
                if (affectedCount == 0) firstHitPos = pos;
                affectedCount++;
            }

            if (affectedCount > 0 && Time.time - _lastClatterTime >= MinClatterInterval)
            {
                _lastClatterTime = Time.time;
                float vol = Mathf.Clamp(0.42f + affectedCount * 0.09f, 0.45f, 0.85f);
                float pitch = UnityEngine.Random.Range(0.90f, 1.24f);
                string sfx = affectedCount >= 3 ? "galley_whack" : "land_thud";
                StudioAudioSystem.Instance?.PlaySfxAtPoint(sfx, firstHitPos, vol, pitch);
            }
        }

        private void WakeAndLaunchEntry(ChaosPropEntry entry, Vector3 pushDir, Vector3 coneForward, float impulseStrength)
        {
            GameObject go = entry.Go;
            Transform tr = entry.Tr;

            // Detach tabletop props (like coffee cups on desks) so they launch cleanly
            bool deskware = entry.Item != Deskware.None;
            if (tr.parent != null && (deskware || IsDesktopParent(tr.parent.name)))
            {
                tr.SetParent(null, true);
            }

            bool firstHit = !entry.PhysicsReady;
            if (firstHit)
            {
                if (!deskware) EnsurePropCollider(go);
                if (entry.Rb == null) entry.Rb = go.AddComponent<Rigidbody>();
                entry.Rb.mass = entry.Mass;
                entry.Rb.linearDamping = 0.55f;
                entry.Rb.angularDamping = deskware ? .6f : 1.15f;
                entry.Rb.maxLinearVelocity = MaxScatterSpeed;
                entry.Rb.maxAngularVelocity = deskware ? 12f : MaxSpinSpeed;
                entry.Rb.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
                entry.Rb.interpolation = RigidbodyInterpolation.Interpolate;
                entry.Rb.useGravity = true;
                entry.PhysicsReady = true;
            }

            Rigidbody rb = entry.Rb;
            rb.isKinematic = false;
            rb.WakeUp();

            pushDir.y = 0f;
            if (pushDir.sqrMagnitude < 0.01f)
            {
                pushDir = coneForward.sqrMagnitude > .01f ? coneForward : UnityEngine.Random.insideUnitSphere;
                pushDir.y = 0f;
            }
            pushDir = pushDir.sqrMagnitude > 0.0001f ? pushDir.normalized : Vector3.forward;

            // Heavy furniture mostly skids; lighter clutter hops and tumbles. Bounded
            // velocity changes keep repeated hits from catapulting a prop through a wall.
            float speed = Mathf.Min(MaxScatterSpeed, impulseStrength / Mathf.Sqrt(entry.Mass));
            float lift = UnityEngine.Random.Range(0.28f, 0.42f) / Mathf.Sqrt(entry.Mass);
            Vector3 kick = (pushDir + Vector3.up * lift).normalized * speed;
            rb.linearVelocity = Vector3.ClampMagnitude(rb.linearVelocity + kick, MaxScatterSpeed);
            Vector3 tumble = Vector3.Cross(Vector3.up, pushDir) + Vector3.up * UnityEngine.Random.Range(-0.65f, 0.65f);
            float spin = speed * (deskware ? 1.6f : .65f);
            rb.angularVelocity = Vector3.ClampMagnitude(rb.angularVelocity + tumble * spin, rb.maxAngularVelocity);
            if (firstHit && entry.Item == Deskware.Folder)
                DestructibleOfficeProp.SpillFolderSheets(go, pushDir, speed);
        }

        private static void EnsurePropCollider(GameObject go)
        {
            bool hasSolid = false;
            foreach (var collider in go.GetComponentsInChildren<Collider>(false))
            {
                if (!collider.enabled || collider.isTrigger) continue;
                Rigidbody owner = collider.attachedRigidbody;
                if (owner != null && owner.gameObject != go && owner.transform.IsChildOf(go.transform)) continue;
                if (collider is MeshCollider mesh && !mesh.convex) mesh.convex = true;
                hasSolid = true;
            }
            if (hasSolid) return;

            // Fit the invisible fallback shape in the prop's frame, not its world AABB.
            // A rotated chair or a scaled cup then keeps the same footprint on its way down.
            if (TryComputeCombinedBounds(go, out Bounds bounds, local: true))
            {
                var box = go.AddComponent<BoxCollider>();
                box.center = bounds.center;
                box.size = bounds.size;
            }
        }

        private static Deskware ClassifyDeskware(string lower)
        {
            if (lower == "intake_folders" || lower == "meeting_folders" || lower == "archive_paperstack") return Deskware.Folder;
            if (lower == "porcelain_cup" || lower.StartsWith("kitchen_mug_", System.StringComparison.Ordinal) ||
                lower.Contains("proj_coffee_cup") || lower.Contains("coffeecup")) return Deskware.Mug;
            return Deskware.None;
        }

        private static bool MatchesAllowedToken(string lower)
        {
            for (int i = 0; i < AllowedPropTokens.Length; i++)
            {
                if (lower.Contains(AllowedPropTokens[i])) return true;
            }
            return false;
        }

        private bool HasRegisteredAncestor(Transform t)
        {
            Transform p = t.parent;
            while (p != null)
            {
                if (_registeredIds.Contains(p.gameObject.GetInstanceID())) return true;
                p = p.parent;
            }
            return false;
        }

        private static bool IsExcludedHierarchy(Transform t, Deskware item)
        {
            // Never touch live projectiles, stations, booths, NPCs, Boss, Player, or Boss Cover
            if (t.GetComponentInParent<InteractableStation>() != null) return true;
            if (t.GetComponentInChildren<InteractableStation>(true) != null) return true;
            if (t.GetComponentInParent<VeronikaBoothController>() != null) return true;
            if (t.GetComponentInParent<VibeCoderNPC>() != null) return true;
            if (t.GetComponentInParent<HowToVibeCoder.Floor2.Floor2Employee>() != null) return true;
            if (t.GetComponentInParent<BugFrogNPC>() != null) return true;
            if (t.GetComponentInParent<ElevatorBossController>() != null) return true;
            if (t.GetComponentInParent<PlayerFPSController>() != null) return true;
            if (t.GetComponentInParent<DestructibleBossCover>() != null) return true;
            if (t.GetComponent<OfficeProjectile3D>() != null) return true;
            if (t.GetComponentInParent<OfficeProjectile3D>() != null) return true;

            // Check self name against excluded structural tokens
            string selfLower = t.name.ToLowerInvariant();
            for (int i = 0; i < ExcludedNameTokens.Length; i++)
            {
                if (selfLower.Contains(ExcludedNameTokens[i])) return true;
            }

            // Loose deskware can move, but its desk or workstation never follows it.
            Transform p = t.parent;
            while (p != null)
            {
                string pl = p.name.ToLowerInvariant();
                if (pl.Contains("kyc_barricade") || pl.Contains("elevator") || pl.Contains("quarantine") ||
                    pl.Contains("veronika") || pl.Contains("boss") || pl.Contains("bench") ||
                    pl.Contains("wall") || pl.Contains("marblefloor") || pl.Contains("groundplane"))
                {
                    return true;
                }
                if (item == Deskware.None && (pl.Contains("desk") || pl.Contains("workstation") || pl.Contains("galley")))
                {
                    return true;
                }
                p = p.parent;
            }

            return false;
        }

        private static bool IsDesktopParent(string parentName)
        {
            if (string.IsNullOrEmpty(parentName)) return false;
            string lower = parentName.ToLowerInvariant();
            return lower.Contains("desk") || lower.Contains("table") || lower.Contains("workstation");
        }

        private static float EstimatePropMass(string lower, Deskware item)
        {
            if (item == Deskware.Folder) return .18f;
            if (item == Deskware.Mug) return .31f;
            if (lower.Contains("pizza")) return 1.1f;
            if (lower.Contains("trash")) return 1.8f;
            if (lower.Contains("extinguisher")) return 3.2f;
            if (lower.Contains("crate") || lower.Contains("node_modules")) return 3.8f;
            if (lower.Contains("chair")) return 4.2f;
            if (lower.Contains("coat_rack") || lower.Contains("coatrack")) return 4.5f;
            if (lower.Contains("server_cart") || lower.Contains("servercart")) return 6.0f;
            return 3.0f;
        }

        private static bool TryComputeCombinedBounds(GameObject go, out Bounds combined, bool local = false)
        {
            var renderers = go.GetComponentsInChildren<Renderer>(false);
            bool hasAny = false;
            combined = default;
            for (int i = 0; i < renderers.Length; i++)
            {
                var r = renderers[i];
                if (r == null || r is ParticleSystemRenderer || r is TrailRenderer || r is LineRenderer) continue;
                Bounds bounds = r.bounds;
                if (local)
                {
                    Bounds source = r.localBounds;
                    Matrix4x4 toProp = go.transform.worldToLocalMatrix * r.localToWorldMatrix;
                    bounds = new Bounds(toProp.MultiplyPoint3x4(source.center), Vector3.zero);
                    for (int corner = 0; corner < 8; corner++)
                    {
                        Vector3 point = new Vector3(
                            (corner & 1) == 0 ? source.min.x : source.max.x,
                            (corner & 2) == 0 ? source.min.y : source.max.y,
                            (corner & 4) == 0 ? source.min.z : source.max.z);
                        bounds.Encapsulate(toProp.MultiplyPoint3x4(point));
                    }
                }
                if (!hasAny)
                {
                    combined = bounds;
                    hasAny = true;
                }
                else
                {
                    combined.Encapsulate(bounds);
                }
            }
            return hasAny;
        }
    }
}
