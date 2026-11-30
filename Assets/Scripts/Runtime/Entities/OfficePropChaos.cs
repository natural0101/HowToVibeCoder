using System;
using System.Collections.Generic;
using HowToVibeCoder.Audio;
using HowToVibeCoder.Core;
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
    ///   then wakes a Rigidbody + BoxCollider for spinning scatter physics + clatter SFX, and puts them
    ///   back to sleep after 4 seconds so frame rate stays locked at 60+ FPS.
    /// - Automatically subscribes to WeaponSystem.Instance.OnWeaponFired (SawedOff, Belt, MicroUzi)
    ///   without requiring edits to WeaponSystem.cs.
    /// </summary>
    public sealed class OfficePropChaos : MonoBehaviour
    {
        public static OfficePropChaos Instance { get; private set; }
        public int TrackedPropCount => _props.Count;
        public int AwakePropCount
        {
            get
            {
                int n = 0;
                for (int i = 0; i < _props.Count; i++) if (_props[i] != null && _props[i].IsAwake) n++;
                return n;
            }
        }

        private const float SleepDelaySeconds = 4.0f;
        private const float MinClatterInterval = 0.09f;

        private static readonly string[] AllowedPropTokens =
        {
            "prop_office_chair",
            "prop_reception_chair",
            "prop_pizza_stack",
            "proj_coffee_cup",
            "prop_node_modules_crate",
            "prop_trash_bin",
            "prop_extinguisher",
            "prop_coat_rack",
            "prop_server_cart",
            // Scene-builder Prop_{i}_{kind} naming variants for matching small items
            "officechair",
            "receptionchair",
            "pizzastack",
            "coffeecup",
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

        private sealed class ChaosPropEntry
        {
            public GameObject Go;
            public Transform Tr;
            public Rigidbody Rb;
            public float Mass;
            public float SleepTimer;
            public bool IsAwake;
        }

        private readonly List<ChaosPropEntry> _props = new List<ChaosPropEntry>(64);
        private readonly HashSet<int> _registeredIds = new HashSet<int>();
        private WeaponSystem _subscribedWeaponSystem;
        private float _lastClatterTime = -10f;
        private float _rescanRetryTimer;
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
            ScanSceneProps();
            TrySubscribeWeaponSystem();
        }

        private void OnDestroy()
        {
            SceneManager.sceneLoaded -= HandleSceneLoaded;
            UnsubscribeWeaponSystem();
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
            if (!_sceneScanned) ScanSceneProps();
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

                case WeaponType.SolderingIron:
                    ApplyBlastInternal(origin + fwd * 1.8f, 2.0f, 3.4f, origin, fwd, 70f);
                    break;
            }
        }

        public void ScanSceneProps()
        {
            _props.Clear();
            _registeredIds.Clear();

            var allTransforms = FindObjectsByType<Transform>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            for (int i = 0; i < allTransforms.Length; i++)
            {
                Transform t = allTransforms[i];
                if (t == null) continue;
                GameObject go = t.gameObject;
                if (!go.activeInHierarchy) continue;
                if (go.scene.name == null) continue;

                HowToVibeCoder.EnvironmentFX.DestructibleOfficeProp.Bind(t);
                if (go.GetComponentInParent<HowToVibeCoder.EnvironmentFX.DestructibleOfficeProp>()) continue;
                if (!MatchesAllowedToken(go.name)) continue;
                if (IsExcludedHierarchy(t)) continue;
                if (HasRegisteredAncestor(t)) continue;

                // Must have visible geometry and small/medium prop dimensions
                if (!TryComputeCombinedBounds(go, out Bounds bounds)) continue;
                if (bounds.size.x > 2.5f || bounds.size.y > 2.6f || bounds.size.z > 2.5f) continue;
                if (bounds.size.sqrMagnitude < 0.004f) continue;

                var entry = new ChaosPropEntry
                {
                    Go = go,
                    Tr = t,
                    Rb = go.GetComponent<Rigidbody>(),
                    Mass = EstimatePropMass(go.name),
                    SleepTimer = 0f,
                    IsAwake = false
                };

                // Keep existing rigidbodies sleeping/kinematic until struck
                if (entry.Rb != null)
                {
                    entry.Rb.isKinematic = true;
                    entry.Rb.Sleep();
                }

                _props.Add(entry);
                _registeredIds.Add(go.GetInstanceID());
            }

            _sceneScanned = true;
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

            float dt = Time.deltaTime;
            if (dt <= 0f) return;

            for (int i = _props.Count - 1; i >= 0; i--)
            {
                var entry = _props[i];
                if (entry.Tr == null || entry.Go == null)
                {
                    _props.RemoveAt(i);
                    continue;
                }

                if (!entry.IsAwake) continue;

                // Keep scattered props safely inside Floor 1 bounds so none fall into the void
                Vector3 p = entry.Tr.position;
                bool clamped = false;
                if (p.x < -36.5f || p.x > 36.5f) { p.x = Mathf.Clamp(p.x, -36.5f, 36.5f); clamped = true; }
                if (p.z < -36.5f || p.z > 36.5f) { p.z = Mathf.Clamp(p.z, -36.5f, 36.5f); clamped = true; }
                if (p.y < 0.01f) { p.y = 0.02f; clamped = true; }
                if (clamped)
                {
                    entry.Tr.position = p;
                    if (entry.Rb != null && !entry.Rb.isKinematic)
                    {
                        Vector3 v = entry.Rb.linearVelocity;
                        if (v.y < 0f && p.y <= 0.03f) v.y = 0f;
                        entry.Rb.linearVelocity = v * 0.65f;
                    }
                }

                entry.SleepTimer -= dt;
                if (entry.SleepTimer <= 0f)
                {
                    PutEntryToSleep(entry);
                }
            }
        }

        private void ApplyBlastInternal(Vector3 center, float radius, float force, Vector3 coneOrigin, Vector3 coneForward, float coneHalfAngleDeg)
        {
            if (radius <= 0.05f || force <= 0.05f) return;
            if (!_sceneScanned || _props.Count == 0) ScanSceneProps();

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

                Vector3 pos = entry.Tr.position + Vector3.up * 0.25f;
                Vector3 delta = pos - center;
                float distSq = delta.sqrMagnitude;
                if (distSq > rSq) continue;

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
                float falloff = Mathf.Clamp01(1f - (dist / radius) * 0.68f);

                WakeAndLaunchEntry(entry, center, coneOrigin, coneForward, useCone, force * falloff);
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

        private void WakeAndLaunchEntry(ChaosPropEntry entry, Vector3 blastCenter, Vector3 coneOrigin, Vector3 coneForward, bool useCone, float impulseStrength)
        {
            GameObject go = entry.Go;
            Transform tr = entry.Tr;

            // Detach tabletop props (like coffee cups on desks) so they launch cleanly
            if (tr.parent != null && IsDesktopParent(tr.parent.name))
            {
                tr.SetParent(null, true);
            }

            // Ensure a solid BoxCollider exists (ignoring triggers)
            EnsurePropCollider(go);

            // Dynamically attach/wake Rigidbody only when struck
            if (entry.Rb == null)
            {
                entry.Rb = go.GetComponent<Rigidbody>();
                if (entry.Rb == null) entry.Rb = go.AddComponent<Rigidbody>();
            }

            Rigidbody rb = entry.Rb;
            rb.mass = entry.Mass;
            rb.linearDamping = 0.42f;
            rb.angularDamping = 0.50f;
            rb.useGravity = true;
            rb.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
            rb.interpolation = RigidbodyInterpolation.Interpolate;
            rb.isKinematic = false;
            rb.WakeUp();

            Vector3 pushOrigin = useCone ? coneOrigin : blastCenter;
            Vector3 pushDir = (tr.position + Vector3.up * 0.25f) - pushOrigin;
            pushDir.y = 0f;
            if (pushDir.sqrMagnitude < 0.01f)
            {
                pushDir = useCone ? coneForward : UnityEngine.Random.insideUnitSphere;
                pushDir.y = 0f;
            }
            pushDir = pushDir.sqrMagnitude > 0.0001f ? pushDir.normalized : Vector3.forward;

            // Scale impulse appropriately for prop mass so chairs spin across carpet and cups fly briskly
            float massScale = Mathf.Clamp(entry.Mass * 0.65f, 0.65f, 3.6f);
            Vector3 velocityImpulse = (pushDir + Vector3.up * UnityEngine.Random.Range(0.32f, 0.58f)).normalized * (impulseStrength * massScale);
            rb.AddForce(velocityImpulse, ForceMode.Impulse);

            Vector3 spinAxis = new Vector3(
                UnityEngine.Random.Range(-0.7f, 0.7f),
                UnityEngine.Random.Range(-1.4f, 1.4f),
                UnityEngine.Random.Range(-0.7f, 0.7f));
            rb.AddTorque(spinAxis * (impulseStrength * massScale * 0.48f), ForceMode.Impulse);

            entry.IsAwake = true;
            entry.SleepTimer = SleepDelaySeconds;
        }

        private static void PutEntryToSleep(ChaosPropEntry entry)
        {
            entry.IsAwake = false;
            entry.SleepTimer = 0f;
            if (entry.Rb != null)
            {
                if (!entry.Rb.isKinematic)
                {
                    entry.Rb.linearVelocity = Vector3.zero;
                    entry.Rb.angularVelocity = Vector3.zero;
                }
                entry.Rb.isKinematic = true;
                entry.Rb.Sleep();
            }
        }

        private static void EnsurePropCollider(GameObject go)
        {
            var existing = go.GetComponentsInChildren<Collider>(false);
            for (int i = 0; i < existing.Length; i++)
            {
                if (existing[i] != null && !existing[i].isTrigger)
                {
                    // MeshColliders on non-kinematic rigidbodies must be convex
                    if (existing[i] is MeshCollider mc && !mc.convex)
                    {
                        mc.convex = true;
                    }
                    return;
                }
            }

            var box = go.AddComponent<BoxCollider>();
            if (TryComputeCombinedBounds(go, out Bounds worldBounds))
            {
                Vector3 localCenter = go.transform.InverseTransformPoint(worldBounds.center);
                Vector3 lossy = go.transform.lossyScale;
                Vector3 localSize = new Vector3(
                    Mathf.Clamp(worldBounds.size.x / Mathf.Max(0.05f, Mathf.Abs(lossy.x)), 0.14f, 1.6f),
                    Mathf.Clamp(worldBounds.size.y / Mathf.Max(0.05f, Mathf.Abs(lossy.y)), 0.14f, 1.8f),
                    Mathf.Clamp(worldBounds.size.z / Mathf.Max(0.05f, Mathf.Abs(lossy.z)), 0.14f, 1.6f));
                box.center = localCenter;
                box.size = localSize;
            }
            else
            {
                box.center = new Vector3(0f, 0.35f, 0f);
                box.size = new Vector3(0.55f, 0.70f, 0.55f);
            }
        }

        private static bool MatchesAllowedToken(string objName)
        {
            if (string.IsNullOrEmpty(objName)) return false;
            string lower = objName.ToLowerInvariant();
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

        private static bool IsExcludedHierarchy(Transform t)
        {
            // Never touch live projectiles, stations, booths, NPCs, Boss, Player, or Boss Cover
            if (t.GetComponentInParent<InteractableStation>() != null) return true;
            if (t.GetComponentInChildren<InteractableStation>(true) != null) return true;
            if (t.GetComponentInParent<VeronikaBoothController>() != null) return true;
            if (t.GetComponentInParent<VibeCoderNPC>() != null) return true;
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

            // Check immediate parents (allow coffee cups sitting on DualMonitorDesk, exclude walls/elevators/quarantine)
            bool isCup = selfLower.Contains("coffee_cup") || selfLower.Contains("coffeecup");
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
                if (!isCup && (pl.Contains("desk") || pl.Contains("workstation") || pl.Contains("galley")))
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

        private static float EstimatePropMass(string objName)
        {
            string lower = objName.ToLowerInvariant();
            if (lower.Contains("coffee_cup") || lower.Contains("coffeecup")) return 0.7f;
            if (lower.Contains("pizza")) return 1.1f;
            if (lower.Contains("trash")) return 1.8f;
            if (lower.Contains("extinguisher")) return 3.2f;
            if (lower.Contains("crate") || lower.Contains("node_modules")) return 3.8f;
            if (lower.Contains("chair")) return 4.2f;
            if (lower.Contains("coat_rack") || lower.Contains("coatrack")) return 4.5f;
            if (lower.Contains("server_cart") || lower.Contains("servercart")) return 6.0f;
            return 3.0f;
        }

        private static bool TryComputeCombinedBounds(GameObject go, out Bounds combined)
        {
            var renderers = go.GetComponentsInChildren<Renderer>(false);
            bool hasAny = false;
            combined = default;
            for (int i = 0; i < renderers.Length; i++)
            {
                var r = renderers[i];
                if (r == null || r is ParticleSystemRenderer || r is TrailRenderer || r is LineRenderer) continue;
                if (!hasAny)
                {
                    combined = r.bounds;
                    hasAny = true;
                }
                else
                {
                    combined.Encapsulate(r.bounds);
                }
            }
            return hasAny;
        }
    }
}
