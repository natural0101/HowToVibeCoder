using System.Collections;
using System.Collections.Generic;
using HowToVibeCoder.Core;
using HowToVibeCoder.VFX;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace HowToVibeCoder.EnvironmentFX
{
    public sealed class BreakableGlassPanel : MonoBehaviour, IDamageable
    {
        public GameObject Intact;
        public GameObject Fracture;
        public AudioClip ShatterSound;
        public float MaxHealth = 22f;

        private const float ShardHoldTime = 3.8f;
        private const float ShardShrinkTime = 0.4f;
        private const int MaxImpactSites = 3;
        private const int MaxDynamicShards = 24;
        private const int MaxLiveShards = 72;
        private const float GlassIndex = 1.52f;
        private static readonly Queue<GameObject> liveShards = new Queue<GameObject>(MaxLiveShards);
        private static readonly int BaseMap = Shader.PropertyToID("_BaseMap");
        private static readonly int BaseColor = Shader.PropertyToID("_BaseColor");
        private static readonly int Smoothness = Shader.PropertyToID("_Smoothness");
        private Texture2D _veinProfile;
        private Material _crackGlass;
        private Material _faceGlass;
        private BoxCollider _opticalPane;
        private MeshRenderer _faceRenderer;
        private int _faceSlot, _thinAxis;
        private Color _faceTint;
        private MaterialPropertyBlock _faceFinish;
        private float _lastIncidence = -1f;
        private float _health;
        private int _crackStage;
        private Transform _cracks;
        private bool broken;

        private void Awake()
        {
            _health = Mathf.Max(1f, MaxHealth);
        }

        private void Start()
        {
            _opticalPane = PaneCollider();
            if (!_opticalPane || broken) return;
            Vector3 size = Vector3.Scale(_opticalPane.size, _opticalPane.transform.lossyScale);
            _thinAxis = Mathf.Abs(size.x) < Mathf.Abs(size.y) ? 0 : 1;
            if (Mathf.Abs(size.z) < Mathf.Abs(size[_thinAxis])) _thinAxis = 2;

            var root = Intact ? Intact.transform : transform;
            foreach (var renderer in root.GetComponentsInChildren<MeshRenderer>())
            {
                if (renderer.sortingOrder != 0) continue; // Keep the applied safety film as authored.
                var slots = renderer.sharedMaterials;
                for (int i = 0; i < slots.Length; i++)
                {
                    var mat = slots[i];
                    if (!mat || mat.renderQueue < 3000 || !mat.HasProperty(BaseColor)) continue;
                    var color = mat.GetColor(BaseColor);
                    if (_faceRenderer && color.a >= _faceTint.a) continue;
                    _faceRenderer = renderer;
                    _faceGlass = mat;
                    _faceSlot = i;
                    _faceTint = color;
                }
            }
            if (_faceRenderer) _faceFinish = new MaterialPropertyBlock();
        }

        private void LateUpdate()
        {
            if (broken || !_opticalPane || !_faceRenderer || !_faceRenderer.isVisible) return;
            var camera = Camera.main;
            if (!camera) return;
            var pane = _opticalPane.transform;
            Vector3 view = camera.orthographic ? -camera.transform.forward
                : (camera.transform.position - pane.TransformPoint(_opticalPane.center)).normalized;
            float cosine = Mathf.Clamp01(Mathf.Abs(pane.InverseTransformDirection(view)[_thinAxis]));
            if (Mathf.Abs(cosine - _lastIncidence) < .008f) return;
            _lastIncidence = cosine;

            // Thin dielectric sheet: keep the transmitted scene clear head-on and pick up
            // the green edge at grazing angles. The authored Lit material supplies reflections.
            float grazing = Mathf.Pow(1f - cosine, 5f);
            float damage = _crackStage == 0 ? 0f : _crackStage == 1 ? .05f : .12f;
            Color tint = _faceTint;
            tint.a = Mathf.Lerp(tint.a, 1f, damage + .24f * grazing);
            _faceRenderer.GetPropertyBlock(_faceFinish, _faceSlot);
            if (_faceFinish.isEmpty) _faceRenderer.GetPropertyBlock(_faceFinish);
            _faceFinish.SetColor(BaseColor, tint);
            _faceRenderer.SetPropertyBlock(_faceFinish, _faceSlot);

            if (!_cracks) return;
            // Snell's law: apparent depth / normal-incidence depth for a parallel sheet.
            float depthScale = GlassIndex * cosine / Mathf.Sqrt(GlassIndex * GlassIndex - 1f + cosine * cosine);
            var scale = Vector3.one;
            scale[_thinAxis] = Mathf.Max(.01f, depthScale);
            for (int i = 0; i < _cracks.childCount; i++) _cracks.GetChild(i).localScale = scale;
        }

        public bool ApplyDamage(DamageInfo info)
        {
            if (broken || info.Amount <= 0f) return false;
            if (_health <= 0f) _health = Mathf.Max(1f, MaxHealth);

            // A bare-hand tap chips the pane; full-strength weapon strikes still punch through.
            float dmg = Mathf.Max(info.Amount, 8f);
            _health -= dmg;

            Vector3 hitDir = info.HitDirection.sqrMagnitude > 0.0001f ? info.HitDirection.normalized : transform.forward;

            if (_health > 0f)
            {
                Vector3 hitPt = PaneHitPoint(info.HitPoint);
                var audio = HowToVibeCoder.Audio.StudioAudioSystem.Instance;
                audio?.PlaySfxAtPoint("glass_break", hitPt, 0.60f, UnityEngine.Random.Range(1.25f, 1.42f));
                var glass = _faceGlass;
                if (!glass)
                {
                    var pane = Intact ? Intact.GetComponentInChildren<MeshRenderer>() : GetComponentInChildren<MeshRenderer>();
                    glass = pane ? pane.sharedMaterial : null;
                }
                int stage = _health > MaxHealth * 0.45f ? 1 : 2;
                ShowCracks(hitPt, hitDir, glass, stage);
                EmitGlints(hitPt, -hitDir, glass, false);
                return true;
            }

            Shatter(info.HitPoint, hitDir, 6.8f);
            return true;
        }

        private BoxCollider PaneCollider()
        {
            var pane = Intact ? Intact.GetComponentInChildren<BoxCollider>() : null;
            return pane ? pane : GetComponent<BoxCollider>();
        }

        private Vector3 PaneHitPoint(Vector3 worldPoint)
        {
            var pane = PaneCollider();
            return pane && pane.enabled ? pane.ClosestPoint(worldPoint) : worldPoint;
        }

        private Texture2D VeinProfile()
        {
            if (_veinProfile) return _veinProfile;
            // Across the cut: a light-absorbing flank touching a narrow, polished lip.
            // Both are in one ribbon, so contrast survives either a bright or a dark office.
            _veinProfile = new Texture2D(1, 8, TextureFormat.RGBA32, false)
            {
                name = "Glass cut profile",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };
            _veinProfile.SetPixels32(new[]
            {
                new Color32(18, 50, 49, 0), new Color32(18, 50, 49, 210),
                new Color32(22, 61, 58, 244), new Color32(43, 95, 88, 245),
                new Color32(177, 229, 217, 240), new Color32(237, 255, 249, 253),
                new Color32(186, 230, 219, 180), new Color32(186, 230, 219, 0)
            });
            _veinProfile.Apply(false, true);
            return _veinProfile;
        }

        private void OnDestroy()
        {
            if (Application.isPlaying)
            {
                if (_veinProfile) Destroy(_veinProfile);
                if (_crackGlass) Destroy(_crackGlass);
            }
            else
            {
                if (_veinProfile) DestroyImmediate(_veinProfile);
                if (_crackGlass) DestroyImmediate(_crackGlass);
            }
        }

        private void ShowCracks(Vector3 hit, Vector3 hitDir, Material glass, int stage)
        {
            var intactRoot = Intact ? Intact.transform : transform;
            var block = new MaterialPropertyBlock();
            _crackStage = stage;
            _lastIncidence = -1f;
            var pane = PaneCollider();
            if (!pane || !glass) return;
            if (!_crackGlass)
            {
                _crackGlass = new Material(glass) { name = "Glass cut faces" };
                if (_crackGlass.HasProperty(BaseMap))
                {
                    _crackGlass.SetTexture(BaseMap, VeinProfile());
                    _crackGlass.SetTextureScale(BaseMap, Vector2.one);
                    _crackGlass.SetTextureOffset(BaseMap, Vector2.zero);
                }
                if (_crackGlass.HasProperty(Smoothness)) _crackGlass.SetFloat(Smoothness, .92f);
                // A zero-thickness fracture ribbon is visible from either side of the partition.
                if (_crackGlass.HasProperty("_Cull")) _crackGlass.SetFloat("_Cull", (float)UnityEngine.Rendering.CullMode.Off);
            }
            if (!_cracks)
            {
                _cracks = new GameObject("Impact cracks").transform;
                // Keep stroke widths in metres even on an atrium cube scaled to the entire bay.
                _cracks.SetPositionAndRotation(pane.transform.position, pane.transform.rotation);
                _cracks.SetParent(intactRoot, true);
            }

            // Work in metres on the two broad axes, including quarter-turned and scaled panes.
            Vector3 scale = pane.transform.lossyScale;
            Vector3 size = Vector3.Scale(pane.size, new Vector3(Mathf.Abs(scale.x), Mathf.Abs(scale.y), Mathf.Abs(scale.z)));
            int thin = size.x < size.y ? 0 : 1;
            if (size.z < size[thin]) thin = 2;
            int u = (thin + 1) % 3, v = (thin + 2) % 3;
            if (size[u] < 0.01f || size[v] < 0.01f) return;
            Vector3 paneNormal = Vector3.zero, paneUp = Vector3.zero;
            paneNormal[thin] = 1f;
            paneUp[v] = 1f;
            Quaternion ribbonRotation = Quaternion.LookRotation(paneNormal, paneUp);
            Quaternion intoRibbon = Quaternion.Inverse(ribbonRotation);
            Vector3 origin = pane.transform.InverseTransformPoint(hit) - pane.center;
            Vector3 half = pane.size * .5f;
            float approach = pane.transform.InverseTransformVector(hitDir)[thin];
            float face = approach > 0f ? -1f : 1f;
            float thicknessScale = Mathf.Max(.001f, Mathf.Abs(scale[thin]));
            origin[thin] = face * (half[thin] + .001f / thicknessScale);
            // Reuse the oldest impact site on high-health panes rather than growing line objects.
            Transform site;
            if (_cracks.childCount < MaxImpactSites)
            {
                site = new GameObject("Impact site").transform;
                site.SetParent(_cracks, false);
            }
            else
            {
                site = _cracks.GetChild(0);
                site.SetAsLastSibling();
            }
            site.localPosition = _cracks.InverseTransformPoint(pane.transform.TransformPoint(pane.center + origin));
            int strokeIndex = 0;
            Vector3 OnPane(Vector2 offset, float depth)
            {
                Vector3 p = origin;
                p[thin] -= face * depth / thicknessScale;
                p[u] = Mathf.Clamp(p[u] + offset.x / Mathf.Abs(scale[u]), -half[u], half[u]);
                p[v] = Mathf.Clamp(p[v] + offset.y / Mathf.Abs(scale[v]), -half[v], half[v]);
                return _cracks.InverseTransformPoint(pane.transform.TransformPoint(pane.center + p)) - site.localPosition;
            }

            void Stroke(Vector2 start, Vector2 bend, Vector2 end, float width, float depth = 0f)
            {
                LineRenderer line;
                if (strokeIndex < site.childCount)
                    line = site.GetChild(strokeIndex).GetComponent<LineRenderer>();
                else
                {
                    line = new GameObject("Fracture vein").AddComponent<LineRenderer>();
                    line.transform.SetParent(site, false);
                    line.sharedMaterial = _crackGlass;
                    line.useWorldSpace = false;
                    // Keep the ribbon in the pane instead of turning it like a billboard.
                    line.transform.localRotation = ribbonRotation;
                    line.alignment = LineAlignment.TransformZ;
                    line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    line.receiveShadows = false;
                    line.generateLightingData = true;
                    line.positionCount = 3;
                }
                strokeIndex++;
                bool buried = depth > 0f;
                line.sortingOrder = buried ? 2 : 3;
                block.SetColor(BaseColor, buried ? new Color(.28f, .66f, .57f, .54f) : Color.white);
                line.SetPropertyBlock(block);
                line.startWidth = width;
                line.endWidth = width * .18f;
                line.SetPosition(0, intoRibbon * OnPane(start, depth));
                line.SetPosition(1, intoRibbon * OnPane(bend, depth));
                line.SetPosition(2, intoRibbon * OnPane(end, depth));
            }

            int rays = stage == 1 ? 4 : 6;
            float phase = UnityEngine.Random.Range(0f, Mathf.PI * 2f);
            Vector2 previousKink = Vector2.zero;
            for (int i = 0; i < rays; i++)
            {
                float angle = phase + i * (2f * Mathf.PI / rays) + .13f * Mathf.Sin(i * 3f);
                Vector2 along = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
                Vector2 across = new Vector2(-along.y, along.x);
                float reach = (stage == 1 ? .24f : .52f) * (.8f + .2f * Mathf.Cos(i * 3f));
                Vector2 kink = (along * .52f + across * .08f) * reach;
                Stroke(Vector2.zero, kink, along * reach, stage == 1 ? .012f : .017f);
                if (i % 2 == 0)
                {
                    // A second split inside the laminate sits at its apparent optical depth.
                    // Head-on the lips coincide; a moving observer separates them by parallax.
                    float apparentDepth = Mathf.Min(size[thin] * .72f, .035f) / GlassIndex;
                    Stroke(kink * .28f, kink, along * reach * .93f, .009f, apparentDepth);
                }
                if (stage == 2 && i % 2 == 0)
                    Stroke(kink, kink + across * reach * .14f, kink + (along + across) * reach * .26f, .006f);
                if (stage == 2 && i % 2 == 1)
                    Stroke(previousKink, (previousKink + kink) * .55f, kink, .005f);
                previousKink = kink;
            }
        }

        public void Shatter(Vector3 hitWorldPoint, Vector3 impactDirection, float impulse = 6.8f)
        {
            if (broken) return;
            hitWorldPoint = PaneHitPoint(hitWorldPoint);
            broken = true;
            if (_cracks)
            {
                _cracks.gameObject.SetActive(false);
                if (Application.isPlaying) Destroy(_cracks.gameObject);
                else DestroyImmediate(_cracks.gameObject);
            }
            Vector3 dir = impactDirection.sqrMagnitude > 0.0001f ? impactDirection.normalized : transform.forward;

            Material glassMat = null;
            if (Intact != null)
            {
                var intactRend = Intact.GetComponentInChildren<Renderer>(true);
                if (intactRend != null) glassMat = intactRend.sharedMaterial;
                Intact.SetActive(false);
                // MeetingGlass can keep its solid pane collider on the panel root.
                if (TryGetComponent<BoxCollider>(out var rootPane) && !rootPane.isTrigger)
                    rootPane.enabled = false;
            }
            else
            {
                var fractureRoot = Fracture ? Fracture.transform : null;
                foreach (var col in GetComponentsInChildren<Collider>(true))
                    if (!fractureRoot || !col.transform.IsChildOf(fractureRoot)) col.enabled = false;
                foreach (var rend in GetComponentsInChildren<Renderer>(true))
                {
                    if (fractureRoot && rend.transform.IsChildOf(fractureRoot)) continue;
                    if (glassMat == null) glassMat = rend.sharedMaterial;
                    rend.enabled = false;
                }
            }

            int dynamicShardCount = 0;
            if (Fracture != null)
            {
                Fracture.SetActive(true);
                foreach (var mesh in Fracture.GetComponentsInChildren<MeshFilter>())
                {
                    if (!mesh.sharedMesh || !mesh.name.StartsWith("Shard_Dynamic_", System.StringComparison.Ordinal)) continue;
                    if (dynamicShardCount >= MaxDynamicShards)
                    {
                        mesh.gameObject.SetActive(false);
                        continue;
                    }
                    dynamicShardCount++;
                    var shard = mesh.transform;
                    shard.SetParent(null, true);
                    var hull = shard.gameObject.AddComponent<MeshCollider>();
                    hull.sharedMesh = mesh.sharedMesh;
                    hull.convex = true;
                    var body = shard.gameObject.AddComponent<Rigidbody>();
                    body.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
                    Vector3 size = Vector3.Scale(mesh.sharedMesh.bounds.size, shard.lossyScale);
                    // Irregular slivers rotate faster than a broad, heavy piece of the pane.
                    body.mass = Mathf.Clamp(Mathf.Abs(size.x * size.y * size.z) * 1250f, .025f, 3f);
                    float spin = Mathf.Lerp(4.5f, 1.3f, Mathf.InverseLerp(.08f, .85f, size.magnitude));
                    body.maxAngularVelocity = 16f;
                    Vector3 offset = shard.TransformPoint(mesh.sharedMesh.bounds.center) - hitWorldPoint;
                    var outward = offset.normalized;
                    if (outward.sqrMagnitude < 0.001f) outward = dir;
                    // The impact punches through locally; the far edge falls close to the frame.
                    float shardImpulse = impulse * Mathf.Lerp(1f, 0.23f, Mathf.InverseLerp(0.12f, 1.6f, offset.magnitude));
                    Vector3 scatter = outward * 0.75f + dir * 1.15f + Vector3.up * UnityEngine.Random.Range(0.18f, 0.55f);
                    body.AddForce(scatter * shardImpulse, ForceMode.VelocityChange);
                    Vector3 tumble = Vector3.Cross(outward, dir) + UnityEngine.Random.onUnitSphere * .45f;
                    body.angularVelocity = Vector3.ClampMagnitude(tumble * (shardImpulse * spin), body.maxAngularVelocity);
                    if (Application.isPlaying)
                        RetireShard(body);
                }
            }

            // Fill sparse or missing authored fractures without duplicating their pieces.
            if (dynamicShardCount < 6 && Application.isPlaying)
            {
                SpawnProceduralGlassShards(hitWorldPoint, dir, impulse, glassMat, 14 - dynamicShardCount);
            }

            var audio = HowToVibeCoder.Audio.StudioAudioSystem.Instance;
            if (audio != null)
            {
                if (ShatterSound) audio.PlaySfxAtPoint(ShatterSound, hitWorldPoint, 1.0f, UnityEngine.Random.Range(0.94f, 1.06f));
                else audio.PlaySfx("glass_break", 0.98f, UnityEngine.Random.Range(0.94f, 1.06f));
            }

            CombatJuiceVFX.Instance?.SpawnGlassShatterBurst(hitWorldPoint, -dir, dir);
            EmitGlints(hitWorldPoint, dir, glassMat, true);
        }

        private void PlaceInPanelScene(GameObject effect)
        {
            var scene = gameObject.scene;
            if (scene.IsValid() && scene.isLoaded && scene != effect.scene)
                SceneManager.MoveGameObjectToScene(effect, scene);
        }

        private void EmitGlints(Vector3 point, Vector3 direction, Material glassMat, bool shattered)
        {
            var burst = new GameObject("Glass glints").AddComponent<ParticleSystem>();
            PlaceInPanelScene(burst.gameObject);
            burst.transform.SetPositionAndRotation(point, Quaternion.FromToRotation(Vector3.forward, direction));
            burst.Stop();
            var main = burst.main;
            main.loop = false;
            main.cullingMode = ParticleSystemCullingMode.AlwaysSimulate;
            main.maxParticles = shattered ? 24 : 6;
            main.duration = 0.1f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.28f, 0.72f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.016f, 0.048f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(1.2f, shattered ? 5.4f : 2.1f);
            main.gravityModifier = 1.15f;
            main.stopAction = ParticleSystemStopAction.Destroy;
            var emission = burst.emission;
            emission.enabled = false;
            var shape = burst.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = shattered ? 48f : 28f;
            shape.radius = shattered ? 0.10f : 0.015f;
            if (glassMat != null)
            {
                burst.GetComponent<ParticleSystemRenderer>().sharedMaterial = glassMat;
            }
            burst.Play();
            burst.Emit(shattered ? 24 : 6);
            if (Application.isPlaying) Destroy(burst.gameObject, 1f);
        }

        private void SpawnProceduralGlassShards(Vector3 hitWorldPoint, Vector3 dir, float impulse, Material glassMat, int count)
        {
            for (int i = 0; i < count; i++)
            {
                var shardGo = GameObject.CreatePrimitive(PrimitiveType.Cube);
                PlaceInPanelScene(shardGo);
                shardGo.name = $"GlassShard_{i}";
                Vector3 jitter = Vector3.ProjectOnPlane(UnityEngine.Random.insideUnitSphere, dir) * 0.32f;
                shardGo.transform.position = hitWorldPoint + jitter;
                shardGo.transform.rotation = UnityEngine.Random.rotation;
                shardGo.transform.localScale = new Vector3(
                    UnityEngine.Random.Range(0.06f, 0.16f),
                    UnityEngine.Random.Range(0.05f, 0.14f),
                    0.012f);

                var rend = shardGo.GetComponent<Renderer>();
                if (rend != null && glassMat != null) rend.sharedMaterial = glassMat;

                var body = shardGo.AddComponent<Rigidbody>();
                Vector3 sliver = shardGo.transform.localScale;
                body.mass = sliver.x * sliver.y * sliver.z * 1250f;
                body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
                Vector3 vel = (dir * UnityEngine.Random.Range(0.8f, 1.4f) + jitter.normalized * 0.65f + Vector3.up * UnityEngine.Random.Range(0.2f, 0.7f)) * (impulse * 0.85f);
                body.AddForce(vel, ForceMode.VelocityChange);
                body.maxAngularVelocity = 18f;
                body.angularVelocity = UnityEngine.Random.onUnitSphere * Mathf.Lerp(17f, 7f, Mathf.InverseLerp(.06f, .16f, sliver.x));

                RetireShard(body);
            }
        }

        private void RetireShard(Rigidbody body)
        {
            // A blast can break several panels in one frame. Give the newest impact its share.
            while (liveShards.Count > 0 && !liveShards.Peek()) liveShards.Dequeue();
            if (liveShards.Count >= MaxLiveShards)
            {
                var oldest = liveShards.Dequeue();
                oldest.SetActive(false);
                Destroy(oldest);
            }
            liveShards.Enqueue(body.gameObject);
            // Only the visual shrinks. Both deadlines survive deactivation of the panel.
            foreach (var col in body.GetComponentsInChildren<Collider>())
                Destroy(col, ShardHoldTime);
            Destroy(body, ShardHoldTime);
            Destroy(body.gameObject, ShardHoldTime + ShardShrinkTime);
            if (gameObject.activeInHierarchy)
                StartCoroutine(ShrinkShard(body.transform));
        }

        private static IEnumerator ShrinkShard(Transform shard)
        {
            yield return new WaitForSeconds(ShardHoldTime);
            if (!shard) yield break;
            var size = shard.localScale;
            for (float t = 0; t < ShardShrinkTime; t += Time.deltaTime)
            {
                if (!shard) yield break;
                shard.localScale = size * Mathf.Max(.01f, 1f - t / ShardShrinkTime);
                yield return null;
            }
        }
    }
}
