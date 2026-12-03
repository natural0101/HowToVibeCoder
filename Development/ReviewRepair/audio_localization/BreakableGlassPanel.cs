using System.Collections;
using HowToVibeCoder.Core;
using UnityEngine;

namespace HowToVibeCoder.EnvironmentFX
{
    public sealed class BreakableGlassPanel : MonoBehaviour, IDamageable
    {
        public GameObject Intact;
        public GameObject Fracture;
        public AudioClip ShatterSound;
        bool broken;

        public bool ApplyDamage(DamageInfo info)
        {
            if (broken || info.Amount <= 0f) return false;
            Shatter(info.HitPoint, info.HitDirection);
            return true;
        }

        public void Shatter(Vector3 hitWorldPoint, Vector3 impactDirection, float impulse = 4.5f)
        {
            if (broken) return;
            broken = true;
            Intact.SetActive(false);
            Fracture.SetActive(true);
            foreach (var mesh in Fracture.GetComponentsInChildren<MeshFilter>())
            {
                if (!mesh.name.StartsWith("Shard_Dynamic_", System.StringComparison.Ordinal)) continue;
                var shard = mesh.transform;
                shard.SetParent(null, true);
                var hull = shard.gameObject.AddComponent<MeshCollider>();
                hull.sharedMesh = mesh.sharedMesh;
                hull.convex = true;
                var body = shard.gameObject.AddComponent<Rigidbody>();
                body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
                var outward = (shard.position - hitWorldPoint).normalized;
                body.AddForce((outward * .65f + impactDirection.normalized) * impulse, ForceMode.VelocityChange);
                body.AddTorque(Vector3.Cross(outward, impactDirection.normalized) * impulse * 2f, ForceMode.VelocityChange);
                if (Application.isPlaying)
                {
                    Destroy(shard.gameObject, 8f);
                    StartCoroutine(Retire(shard));
                }
            }
            var audio = HowToVibeCoder.Audio.StudioAudioSystem.Instance;
            if (audio != null)
            {
                if (ShatterSound) audio.PlaySfxAtPoint(ShatterSound, hitWorldPoint);
                else audio.PlaySfxAtPoint("glass_break", hitWorldPoint);
            }
            var burst = new GameObject("Glass glints").AddComponent<ParticleSystem>();
            burst.transform.position = hitWorldPoint;
            burst.Stop();
            var main = burst.main;
            main.loop = false;
            main.startLifetime = new ParticleSystem.MinMaxCurve(.12f, .38f);
            main.startSize = new ParticleSystem.MinMaxCurve(.004f, .018f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(1.5f, 5f);
            main.gravityModifier = .6f;
            main.stopAction = ParticleSystemStopAction.Destroy;
            var emission = burst.emission;
            emission.enabled = false;
            var shape = burst.shape;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = .025f;
            burst.GetComponent<ParticleSystemRenderer>().sharedMaterial = Intact.GetComponentInChildren<Renderer>(true).sharedMaterial;
            burst.Play();
            burst.Emit(60);
        }

        static IEnumerator Retire(Transform shard)
        {
            yield return new WaitForSeconds(7.6f);
            if (!shard) yield break;
            var size = shard.localScale;
            for (float t = 0; t < .4f; t += Time.deltaTime)
            {
                if (!shard) yield break;
                shard.localScale = size * Mathf.Max(.01f, 1f - t / .4f);
                yield return null;
            }
        }
    }
}
