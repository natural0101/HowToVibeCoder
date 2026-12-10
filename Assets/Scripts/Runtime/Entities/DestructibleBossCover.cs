using System.Collections.Generic;
using HowToVibeCoder.Audio;
using HowToVibeCoder.Core;
using HowToVibeCoder.Player;
using HowToVibeCoder.VFX;
using UnityEngine;

namespace HowToVibeCoder.Entities
{
    /// <summary>
    /// Modern-2026 architectural office cover islands spawned in the North Boss Arena
    /// (dark-walnut acoustic slat core, brushed-steel plinth & posts, smoked privacy glass, LED status strip).
    /// Takes damage from Boss missiles, Boss charge, Boss shockwave slams, and heavy shotgun fire:
    /// displays progressive crack/tilt/scorch damage states before shattering into flying debris + OfficePropChaos blast.
    /// </summary>
    public sealed class DestructibleBossCover : MonoBehaviour, IDamageable
    {
        public static readonly Vector3[] ArenaCoverPositions =
        {
            new Vector3(-4.2f, 0f, -13.5f),
            new Vector3( 4.2f, 0f, -13.5f),
            new Vector3(-3.6f, 0f, -19.2f),
            new Vector3( 3.6f, 0f, -19.2f)
        };

        private static readonly float[] ArenaCoverYaws = { 14f, -14f, -10f, 10f };

        private static readonly List<DestructibleBossCover> _activeCovers = new List<DestructibleBossCover>(4);
        public static IReadOnlyList<DestructibleBossCover> ActiveCovers => _activeCovers;

        public float MaxHp = 120f;
        public float Hp = 120f;
        public bool IsDestroyed { get; private set; }

        private Transform _visualPivot;
        private GameObject _glassPanel;
        private GameObject _crackOverlayA;
        private GameObject _crackOverlayB;
        private Renderer _ledStripRenderer;
        private Material _ledStripMat;
        private Material _walnutMat;
        private Material _steelMat;
        private Material _glassMat;
        private Material _slatMat;
        private Material _crackMat;
        private Mesh _splinterMesh;

        private int _damageStage; // 0 = pristine, 1 = fractured, 2 = critical
        private const float HitKickDuration = 0.18f;
        private const float StripWidth = 2.22f;
        private float _hitShakeTimer;
        private Vector3 _kickDirection;
        private Color _stripEmission;
        private static readonly int StripEmissionId = Shader.PropertyToID("_EmissionColor");
        private static readonly Color HealthyStrip = new Color(1.6f, 0.92f, 0.28f);
        private static readonly Color DamagedStrip = new Color(2.2f, 0.52f, 0.1f);
        private static readonly Color CriticalStrip = new Color(2.5f, 0.12f, 0.06f);
        private static readonly Color SlamStrip = new Color(3.2f, 2.1f, 0.8f);
        private float _tiltAngle;
        private Vector3 _tiltAxis = Vector3.right;
        private float _smokeTickTimer;

        /// <summary>
        /// Ensures the 4 North Boss Arena destructible cover islands exist for the current boss fight.
        /// Idempotent while intact covers are already present.
        /// </summary>
        public static void SpawnArenaCovers()
        {
            _activeCovers.RemoveAll(c => c == null || c.IsDestroyed);
            if (_activeCovers.Count > 0) return;

            for (int i = 0; i < ArenaCoverPositions.Length; i++)
            {
                var go = new GameObject($"DestructibleBossCover_{i}");
                go.transform.position = ArenaCoverPositions[i];
                go.transform.rotation = Quaternion.Euler(0f, ArenaCoverYaws[i], 0f);
                var cover = go.AddComponent<DestructibleBossCover>();
                cover.BuildVisuals();
                _activeCovers.Add(cover);
            }
        }

        /// <summary>
        /// Clears all spawned arena covers (used on Knockout reset or boss restart).
        /// </summary>
        public static void ClearArenaCovers()
        {
            for (int i = 0; i < _activeCovers.Count; i++)
            {
                if (_activeCovers[i] != null)
                {
                    Destroy(_activeCovers[i].gameObject);
                }
            }
            _activeCovers.Clear();
        }

        private void OnDestroy()
        {
            _activeCovers.Remove(this);
            ReleaseOwnedResource(_glassMat);
            ReleaseOwnedResource(_ledStripMat);
            ReleaseOwnedResource(_steelMat);
            ReleaseOwnedResource(_walnutMat);
            ReleaseOwnedResource(_slatMat);
            ReleaseOwnedResource(_crackMat);
            ReleaseOwnedResource(_splinterMesh);
        }

        private static void ReleaseOwnedResource(Object resource)
        {
            if (!resource) return;
            if (Application.isPlaying) Destroy(resource);
            else DestroyImmediate(resource);
        }

        private void BuildVisuals()
        {
            Hp = MaxHp;
            IsDestroyed = false;
            _damageStage = 0;

            _walnutMat = RuntimeModelLoader.CreateUrpLitMaterial(new Color32(74, 48, 34, 255), 0.08f, 0.38f);
            _steelMat = RuntimeModelLoader.CreateUrpLitMaterial(new Color32(44, 48, 56, 255), 0.78f, 0.62f);
            _stripEmission = HealthyStrip;
            _ledStripMat = RuntimeModelLoader.CreateUrpLitMaterial(
                new Color32(235, 168, 74, 255), 0.25f, 0.85f, _stripEmission);

            // Smoked architectural privacy glass
            _glassMat = new Material(RuntimeModelLoader.UrpLitShader);
            _glassMat.SetOverrideTag("RenderType", "Transparent");
            _glassMat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            if (_glassMat.HasProperty("_Surface")) _glassMat.SetFloat("_Surface", 1f);
            if (_glassMat.HasProperty("_SrcBlend")) _glassMat.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            if (_glassMat.HasProperty("_DstBlend")) _glassMat.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            if (_glassMat.HasProperty("_ZWrite")) _glassMat.SetFloat("_ZWrite", 0f);
            if (_glassMat.HasProperty("_BaseColor")) _glassMat.SetColor("_BaseColor", new Color(0.14f, 0.22f, 0.28f, 0.56f));
            if (_glassMat.HasProperty("_Smoothness")) _glassMat.SetFloat("_Smoothness", 0.94f);
            if (_glassMat.HasProperty("_Metallic")) _glassMat.SetFloat("_Metallic", 0.25f);
            _glassMat.renderQueue = 3000;

            var pivotGo = new GameObject("CoverVisualPivot");
            pivotGo.transform.SetParent(transform, false);
            _visualPivot = pivotGo.transform;

            // 1. Heavy brushed-steel floor plinth
            CreatePart(_visualPivot, "SteelPlinth", new Vector3(0f, 0.07f, 0f), new Vector3(2.42f, 0.14f, 0.46f), _steelMat);

            // 2. Dark-walnut executive barrier core
            CreatePart(_visualPivot, "WalnutCore", new Vector3(0f, 0.64f, 0f), new Vector3(2.26f, 1.00f, 0.34f), _walnutMat);

            // 3. Architectural vertical walnut acoustic slats (front & back detail)
            _slatMat = RuntimeModelLoader.CreateUrpLitMaterial(new Color32(52, 33, 23, 255), 0.06f, 0.30f);
            for (int s = -4; s <= 4; s++)
            {
                float sx = s * 0.24f;
                CreatePart(_visualPivot, $"SlatF_{s}", new Vector3(sx, 0.64f, 0.18f), new Vector3(0.055f, 0.94f, 0.03f), _slatMat);
                CreatePart(_visualPivot, $"SlatB_{s}", new Vector3(sx, 0.64f, -0.18f), new Vector3(0.055f, 0.94f, 0.03f), _slatMat);
            }

            // 4. Brushed-steel side structural frame posts & top rail
            CreatePart(_visualPivot, "PostLeft", new Vector3(-1.16f, 0.78f, 0f), new Vector3(0.09f, 1.48f, 0.38f), _steelMat, keepCollider: true);
            CreatePart(_visualPivot, "PostRight", new Vector3(1.16f, 0.78f, 0f), new Vector3(0.09f, 1.48f, 0.38f), _steelMat, keepCollider: true);
            CreatePart(_visualPivot, "TopRail", new Vector3(0f, 1.15f, 0f), new Vector3(2.38f, 0.06f, 0.40f), _steelMat);

            // 5. Smoked glass upper shield (can see Boss silhouettes over cover!)
            _glassPanel = CreatePart(_visualPivot, "SmokedGlassUpper", new Vector3(0f, 1.35f, 0f), new Vector3(2.18f, 0.34f, 0.05f), _glassMat, keepCollider: true);

            // 6. Subtle executive LED accent strip
            var led = CreatePart(_visualPivot, "LedAccentStrip", new Vector3(0f, 1.10f, 0f), new Vector3(StripWidth, 0.04f, 0.408f), _ledStripMat);
            _ledStripRenderer = led.GetComponent<Renderer>();

            // 7. Hidden damage crack / scorch plates activated at Stage 1 & 2
            _crackMat = RuntimeModelLoader.CreateUrpLitMaterial(new Color32(18, 16, 15, 255), 0.1f, 0.12f);
            _crackOverlayA = CreatePart(_visualPivot, "DamageCrackA", new Vector3(-0.35f, 0.72f, 0f), new Vector3(0.68f, 0.08f, 0.41f), _crackMat);
            _crackOverlayA.transform.localRotation = Quaternion.Euler(0f, 0f, 24f);
            _crackOverlayA.SetActive(false);

            _crackOverlayB = CreatePart(_visualPivot, "DamageCrackB", new Vector3(0.42f, 0.56f, 0f), new Vector3(0.84f, 0.10f, 0.41f), _crackMat);
            _crackOverlayB.transform.localRotation = Quaternion.Euler(0f, 0f, -31f);
            _crackOverlayB.SetActive(false);

            // Only the pane and posts block fire above the top rail. All follow the visible lean.
            var body = _visualPivot.gameObject.AddComponent<BoxCollider>();
            body.center = new Vector3(0f, 0.59f, 0f);
            body.size = new Vector3(2.42f, 1.18f, 0.46f);
        }

        private static GameObject CreatePart(Transform parent, string name, Vector3 localPos, Vector3 localScale, Material mat, bool keepCollider = false)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = localScale;
            var col = go.GetComponent<Collider>();
            if (!keepCollider && col)
            {
                col.enabled = false;
                Destroy(col);
            }
            var rend = go.GetComponent<Renderer>();
            if (rend != null) rend.sharedMaterial = mat;
            return go;
        }

        private void Update()
        {
            if (IsDestroyed || _visualPivot == null) return;

            float dt = Time.deltaTime;
            if (_hitShakeTimer > 0f)
            {
                _hitShakeTimer = Mathf.Max(0f, _hitShakeTimer - dt);
                float kick = _hitShakeTimer / HitKickDuration;
                _visualPivot.localPosition = _kickDirection * (0.055f * kick * kick);
            }

            Quaternion targetTilt = Quaternion.AngleAxis(_tiltAngle, _tiltAxis);
            _visualPivot.localRotation = Quaternion.Slerp(_visualPivot.localRotation, targetTilt, 1f - Mathf.Exp(-10f * dt));
            UpdateStripSignal();

            if (_damageStage >= 2)
            {
                _smokeTickTimer -= dt;
                if (_smokeTickTimer <= 0f)
                {
                    _smokeTickTimer = 0.65f;
                    CombatJuiceVFX.Instance?.SpawnImpactSparks(
                        transform.position + Vector3.up * 0.95f + transform.right * UnityEngine.Random.Range(-0.7f, 0.7f),
                        Vector3.up, 6, new Color(1f, 0.52f, 0.16f));
                }
            }
        }

        private void UpdateStripSignal()
        {
            Color emission = _damageStage == 0 ? HealthyStrip : DamagedStrip;
            if (_damageStage == 2)
            {
                // Slow heartbeat keeps the red rail readable between peaks.
                float beat = Mathf.Clamp01(1f - Mathf.Repeat(Time.time, 0.8f) / 0.22f);
                emission = CriticalStrip * (0.65f + 0.55f * beat);
            }
            var boss = ElevatorBossController.Instance;
            float warning = boss ? boss.CoverSlamWarning(transform.position) : 0f;
            float flash = Mathf.Max(warning, _hitShakeTimer / HitKickDuration);
            emission = Color.Lerp(emission, SlamStrip, flash);
            if (_ledStripMat && emission != _stripEmission)
            {
                _ledStripMat.SetColor(StripEmissionId, emission);
                _stripEmission = emission;
            }
        }

        public bool ApplyDamage(DamageInfo info)
        {
            if (IsDestroyed) return false;

            float mult = info.Kind switch
            {
                DamageKind.Explosion => 1.35f,
                DamageKind.Shotgun => 1.15f,
                DamageKind.Bullet => 0.65f,
                DamageKind.SolderingIron => 0.75f,
                _ => 0.55f
            };

            float dmg = Mathf.Max(1f, info.Amount * mult);
            Hp = Mathf.Max(0f, Hp - dmg);
            _hitShakeTimer = HitKickDuration;

            Vector3 hitPos = HasUsableMagnitude(info.HitPoint, 0.01f) ? info.HitPoint : (transform.position + Vector3.up * 0.9f);
            Vector3 hitDir = HasUsableMagnitude(info.HitDirection, 0.01f) ? info.HitDirection.normalized : transform.forward;

            // Tilt slightly away from the incoming blast/shot
            Vector3 localDir = transform.InverseTransformDirection(hitDir);
            _kickDirection = Vector3.ProjectOnPlane(localDir, Vector3.up).normalized;
            if (_visualPivot) _visualPivot.localPosition = _kickDirection * 0.055f;
            _tiltAxis = localDir.z >= 0f ? Vector3.right : Vector3.left;

            CombatJuiceVFX.Instance?.SpawnImpactSparks(hitPos, -hitDir, 12, new Color(1f, 0.68f, 0.28f));

            if (Hp <= 0.01f)
            {
                ShatterImmediate(hitDir);
                return true;
            }

            float frac = Hp / Mathf.Max(1f, MaxHp);
            if (_ledStripRenderer)
            {
                // Length encodes remaining cover even without colour or bloom.
                var strip = _ledStripRenderer.transform;
                Vector3 scale = strip.localScale;
                scale.x = StripWidth * Mathf.Lerp(0.18f, 1f, frac);
                strip.localScale = scale;
            }
            int nextStage = frac <= 0.33f ? 2 : frac <= 0.66f ? 1 : 0;
            if (nextStage > _damageStage)
            {
                _damageStage = nextStage;
                bool critical = nextStage == 2;
                if (_crackMat) _crackMat.color = critical ? new Color32(250, 72, 39, 255) : new Color32(244, 182, 91, 255);
                if (_walnutMat) _walnutMat.color = critical ? new Color32(49, 31, 28, 255) : new Color32(113, 71, 44, 255);
                if (_crackOverlayA != null) _crackOverlayA.SetActive(true);
                BreakGlass(hitDir);
                if (nextStage == 2)
                {
                    _tiltAngle = 8.5f;
                    if (_crackOverlayB != null) _crackOverlayB.SetActive(true);
                    StudioAudioSystem.Instance?.PlaySfxAtPoint("land_thud", hitPos, 0.90f, 0.85f);
                }
                else
                {
                    _tiltAngle = 3.8f;
                    StudioAudioSystem.Instance?.PlaySfxAtPoint("galley_whack", hitPos, 0.85f, 1.18f);
                }
            }
            UpdateStripSignal();
            return true;
        }

        /// <summary>
        /// Instantly shatters the cover island into flying walnut/steel debris + explosion burst + prop chaos blast.
        /// Used when HP reaches 0 or when the Boss plows straight through cover during Charge.
        /// </summary>
        public void ShatterImmediate(Vector3 blastDir)
        {
            if (IsDestroyed) return;
            IsDestroyed = true;
            Hp = 0f;

            Vector3 center = transform.position + Vector3.up * 0.85f;
            Vector3 dir = HasUsableMagnitude(blastDir, 0.001f) ? blastDir.normalized : Vector3.forward;

            BreakGlass(dir);
            if (_visualPivot != null) _visualPivot.gameObject.SetActive(false);

            if (_glassPanel)
            {
                Mesh cube = _glassPanel.GetComponent<MeshFilter>().sharedMesh;
                _splinterMesh = CreateSplinterMesh();
                EmitFragments(_splinterMesh, _walnutMat, dir, false);
                EmitFragments(cube, _steelMat, dir, true);
            }

            CombatJuiceVFX.Instance?.SpawnExplosionBurst(center, 0.95f);
            CombatJuiceVFX.Instance?.SpawnImpactSparks(center, dir, 28, new Color(1f, 0.62f, 0.22f));
            OfficePropChaos.TriggerBlast(center, 5.8f, 9.0f);

            StudioAudioSystem.Instance?.PlaySfxAtPoint("boss_impact", center, 0.60f, 1f);
            StudioAudioSystem.Instance?.PlaySfxAtPoint("land_thud", center, 0.35f, 0.95f);

            var player = PlayerFPSController.Instance;
            if (player != null && Vector3.Distance(player.transform.position, center) < 9.5f)
            {
                player.AddCameraShake(0.32f);
            }

            // Debris uses this cover's materials but never participates in gameplay physics.
            Destroy(gameObject, 2.6f);
        }

        private static bool HasUsableMagnitude(Vector3 value, float minSquaredMagnitude)
        {
            float squaredMagnitude = value.sqrMagnitude;
            return squaredMagnitude > minSquaredMagnitude && squaredMagnitude < float.PositiveInfinity;
        }

        private void BreakGlass(Vector3 direction)
        {
            if (!_glassPanel || !_glassPanel.activeSelf) return;
            Vector3 center = _glassPanel.transform.position;
            _glassPanel.SetActive(false);
            CombatJuiceVFX.Instance?.SpawnGlassShatterBurst(center, -direction, direction);
        }

        private static Mesh CreateSplinterMesh()
        {
            // Separate triangle vertices give the broken faces hard edges under arena lights.
            Vector3 a = new Vector3(-0.5f, -0.32f, -0.5f);
            Vector3 b = new Vector3(0.48f, -0.5f, -0.35f);
            Vector3 c = new Vector3(-0.1f, -0.28f, 0.5f);
            Vector3 tip = new Vector3(0.22f, 0.5f, 0.12f);
            var mesh = new Mesh { name = "Fractured walnut splinter" };
            mesh.vertices = new[] { a, b, c, a, tip, b, b, tip, c, c, tip, a };
            mesh.triangles = new[] { 0, 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11 };
            mesh.RecalculateNormals();
            return mesh;
        }

        private void EmitFragments(Mesh mesh, Material material, Vector3 direction, bool steel)
        {
            var debris = new GameObject(steel ? "Broken steel frame" : "Walnut splinters");
            debris.transform.SetParent(transform, false);
            var particles = debris.AddComponent<ParticleSystem>();
            particles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var emission = particles.emission;
            emission.enabled = false;
            var main = particles.main;
            main.loop = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.gravityModifier = 1f;
            main.startSize3D = true;
            main.startRotation3D = true;
            var spin = particles.rotationOverLifetime;
            spin.enabled = true;
            spin.separateAxes = true;
            spin.x = new ParticleSystem.MinMaxCurve(-7f, 7f);
            spin.y = new ParticleSystem.MinMaxCurve(2.5f, 6.5f);
            spin.z = new ParticleSystem.MinMaxCurve(-6f, 6f);
            var collision = particles.collision;
            collision.enabled = true;
            collision.type = ParticleSystemCollisionType.World;
            collision.quality = ParticleSystemCollisionQuality.Low;
            collision.bounce = steel ? 0.3f : 0.12f;
            collision.dampen = 0.65f;
            var renderer = debris.GetComponent<ParticleSystemRenderer>();
            renderer.renderMode = ParticleSystemRenderMode.Mesh;
            renderer.alignment = ParticleSystemRenderSpace.World;
            renderer.mesh = mesh;
            renderer.sharedMaterial = material;
            particles.Play();

            int count = steel ? 4 : 8;
            for (int i = 0; i < count; i++)
            {
                // Steel comes from the two posts; splinters span the slatted face.
                float x = steel ? (i % 2 == 0 ? -1.16f : 1.16f) : Mathf.Lerp(-1f, 1f, i / (count - 1f));
                float height = Random.Range(0.35f, steel ? 1.4f : 1.05f);
                Vector3 size = steel
                    ? new Vector3(0.09f, Random.Range(0.16f, 0.38f), Random.Range(0.12f, 0.32f))
                    : new Vector3(Random.Range(0.08f, 0.24f), Random.Range(0.22f, 0.55f), Random.Range(0.06f, 0.15f));
                var piece = new ParticleSystem.EmitParams
                {
                    position = _visualPivot.TransformPoint(x, height, 0f),
                    rotation3D = Random.rotationUniform.eulerAngles,
                    startSize3D = size,
                    velocity = direction * Random.Range(2f, 4f) + Vector3.up * Random.Range(1.4f, 3f) + Random.insideUnitSphere,
                    startLifetime = Random.Range(1.6f, 2.5f)
                };
                particles.Emit(piece, 1);
            }
        }
    }
}
