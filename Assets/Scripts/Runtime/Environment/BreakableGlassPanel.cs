using System.Collections;
using HowToVibeCoder.Core;
using HowToVibeCoder.VFX;
using UnityEngine;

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
        private float _health;
        private bool broken;

        private void Awake()
        {
            _health = Mathf.Max(1f, MaxHealth);
        }

        public bool ApplyDamage(DamageInfo info)
        {
            if (broken || info.Amount <= 0f) return false;
            if (_health <= 0f) _health = Mathf.Max(1f, MaxHealth);

            // Low glass HP (~22) so any weapon shatters it crisply in 1-2 hits
            float dmg = Mathf.Max(info.Amount, 12f);
            _health -= dmg;

            Vector3 hitDir = info.HitDirection.sqrMagnitude > 0.0001f ? info.HitDirection.normalized : transform.forward;

            if (_health > 0f)
            {
                Vector3 hitPt = PaneHitPoint(info.HitPoint);
                var audio = HowToVibeCoder.Audio.StudioAudioSystem.Instance;
                audio?.PlaySfxAtPoint("glass_break", hitPt, 0.60f, UnityEngine.Random.Range(1.25f, 1.42f));
                var pane = Intact ? Intact.GetComponentInChildren<Renderer>() : GetComponentInChildren<Renderer>();
                EmitGlints(hitPt, -hitDir, pane ? pane.sharedMaterial : null, false);
                return true;
            }

            Shatter(info.HitPoint, hitDir, 6.8f);
            return true;
        }

        private Vector3 PaneHitPoint(Vector3 worldPoint)
        {
            var pane = Intact ? Intact.GetComponentInChildren<BoxCollider>() : null;
            if (!pane) pane = GetComponent<BoxCollider>();
            return pane && pane.enabled ? pane.ClosestPoint(worldPoint) : worldPoint;
        }

        public void Shatter(Vector3 hitWorldPoint, Vector3 impactDirection, float impulse = 6.8f)
        {
            if (broken) return;
            hitWorldPoint = PaneHitPoint(hitWorldPoint);
            broken = true;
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
                    if (!mesh.name.StartsWith("Shard_Dynamic_", System.StringComparison.Ordinal)) continue;
                    dynamicShardCount++;
                    var shard = mesh.transform;
                    shard.SetParent(null, true);
                    var hull = shard.gameObject.AddComponent<MeshCollider>();
                    hull.sharedMesh = mesh.sharedMesh;
                    hull.convex = true;
                    var body = shard.gameObject.AddComponent<Rigidbody>();
                    body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
                    Vector3 offset = shard.position - hitWorldPoint;
                    var outward = offset.normalized;
                    if (outward.sqrMagnitude < 0.001f) outward = dir;
                    // The impact punches through locally; the far edge falls close to the frame.
                    float shardImpulse = impulse * Mathf.Lerp(1f, 0.23f, Mathf.InverseLerp(0.12f, 1.6f, offset.magnitude));
                    Vector3 scatter = outward * 0.75f + dir * 1.15f + Vector3.up * UnityEngine.Random.Range(0.18f, 0.55f);
                    body.AddForce(scatter * shardImpulse, ForceMode.VelocityChange);
                    body.AddTorque(UnityEngine.Random.insideUnitSphere * (shardImpulse * 3.2f), ForceMode.VelocityChange);
                    if (Application.isPlaying)
                        RetireShard(body);
                }
            }

            // Always spawn extra juicy physical shards if Fracture mesh wasn't authored on this panel
            if (dynamicShardCount < 6 && Application.isPlaying)
            {
                SpawnProceduralGlassShards(hitWorldPoint, dir, impulse, glassMat);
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

        private static void EmitGlints(Vector3 point, Vector3 direction, Material glassMat, bool shattered)
        {
            var burst = new GameObject("Glass glints").AddComponent<ParticleSystem>();
            burst.transform.SetPositionAndRotation(point, Quaternion.FromToRotation(Vector3.forward, direction));
            burst.Stop();
            var main = burst.main;
            main.loop = false;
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
        }

        private void SpawnProceduralGlassShards(Vector3 hitWorldPoint, Vector3 dir, float impulse, Material glassMat)
        {
            for (int i = 0; i < 14; i++)
            {
                var shardGo = GameObject.CreatePrimitive(PrimitiveType.Cube);
                shardGo.name = $"GlassShard_{i}";
                Vector3 jitter = UnityEngine.Random.insideUnitSphere * 0.35f;
                shardGo.transform.position = hitWorldPoint + jitter;
                shardGo.transform.rotation = UnityEngine.Random.rotation;
                shardGo.transform.localScale = new Vector3(
                    UnityEngine.Random.Range(0.06f, 0.16f),
                    UnityEngine.Random.Range(0.05f, 0.14f),
                    0.012f);

                var rend = shardGo.GetComponent<Renderer>();
                if (rend != null && glassMat != null) rend.sharedMaterial = glassMat;

                var body = shardGo.AddComponent<Rigidbody>();
                body.mass = 0.12f;
                body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
                Vector3 vel = (dir * UnityEngine.Random.Range(0.8f, 1.4f) + jitter.normalized * 0.65f + Vector3.up * UnityEngine.Random.Range(0.2f, 0.7f)) * (impulse * 0.85f);
                body.AddForce(vel, ForceMode.VelocityChange);
                body.AddTorque(UnityEngine.Random.insideUnitSphere * 16f, ForceMode.VelocityChange);

                RetireShard(body);
            }
        }

        private void RetireShard(Rigidbody body)
        {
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
