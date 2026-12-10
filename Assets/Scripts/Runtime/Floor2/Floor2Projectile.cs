using HowToVibeCoder.Audio;
using HowToVibeCoder.Core;
using HowToVibeCoder.Entities;
using HowToVibeCoder.Player;
using HowToVibeCoder.VFX;
using UnityEngine;

namespace HowToVibeCoder.Floor2
{
    public sealed class Floor2Projectile : MonoBehaviour, IParryable
    {
        // The F2–F4 arenas are inside the configured physics world (±250 on each axis).
        private const float WorldExtent = 250f;
        private TrailRenderer _trail;
        private Vector3 _velocity;
        private float _damage, _age;
        private GameObject _launcher;
        private GameObject _owner;
        private bool _parried, _spent;

        public static Floor2Projectile Launch(Vector3 position, Vector3 direction, float speed, float damage, GameObject owner, GameObject prefab = null)
        {
            direction = direction.normalized;
            if (!InWorld(position) || !(direction.sqrMagnitude > 0f) ||
                !float.IsFinite(speed) || speed <= 0f || !float.IsFinite(damage) || damage < 0f) return null;

            var go = new GameObject("F2_PhysicalProjectile");
            go.transform.SetPositionAndRotation(position, Quaternion.LookRotation(direction));
            var projectile = go.AddComponent<Floor2Projectile>();
            projectile._velocity = direction * speed;
            projectile._damage = damage;
            projectile._launcher = owner;
            projectile._owner = owner;
            GameObject visual = prefab ? Instantiate(prefab, go.transform, false) : RuntimeModelLoader.TryInstantiateModel("Weapons", "proj_taser_dart", go.transform);
            if (visual) foreach (var collider in visual.GetComponentsInChildren<Collider>()) { collider.enabled = false; Destroy(collider); }
            var sphere = go.AddComponent<SphereCollider>(); sphere.radius = .18f; sphere.isTrigger = true;
            projectile.AttachTrail();
            return projectile;
        }

        private void AttachTrail()
        {
            var material = AttackWindupCue.Material;
            if (!material) return;

            _trail = gameObject.AddComponent<TrailRenderer>();
            _trail.sharedMaterial = material;
            _trail.time = .16f;
            _trail.minVertexDistance = .06f;
            _trail.startWidth = .12f;
            _trail.endWidth = 0f;
            _trail.numCapVertices = 3;
            _trail.startColor = new Color(1f, .52f, .08f);
            _trail.endColor = Color.clear;
            _trail.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            _trail.AddPosition(transform.position);
        }

        private static bool InWorld(Vector3 position) =>
            Mathf.Abs(position.x) <= WorldExtent && Mathf.Abs(position.y) <= WorldExtent && Mathf.Abs(position.z) <= WorldExtent;

        internal static void ClearFrom(GameObject launcher)
        {
            if (!launcher) return;
            foreach (var projectile in FindObjectsByType<Floor2Projectile>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (projectile._launcher == launcher) projectile.Despawn();
        }

        private void Despawn()
        {
            if (_spent) return;
            _spent = true;
            Destroy(gameObject);
        }

        private void Update()
        {
            var gsm = GameStateManager.Instance;
            if (_spent || !gsm) return;
            if (gsm.CurrentScreen == GameScreen.Knockout) { Despawn(); return; }
            if (gsm.CurrentScreen != GameScreen.Playing) return;
            float dt = Mathf.Min(Time.deltaTime, 4f - _age);
            Vector3 delta = _velocity * dt;
            Vector3 position = transform.position;
            Vector3 next = position + delta;
            if (!InWorld(position) || !InWorld(next)) { Despawn(); return; }
            if (dt > 0f && TryHit(delta, out var hit))
            {
                Despawn();
                if (_parried)
                    hit.collider.GetComponentInParent<IDamageable>()?.ApplyDamage(new DamageInfo { Amount = 160f, EgoBreakMultiplier = 2f,
                        Kind = DamageKind.Belt, ArmorPiercing = 1f, HitPoint = hit.point, HitDirection = _velocity.normalized, Instigator = _owner });
                else hit.collider.GetComponentInParent<PlayerFPSController>()?.TakeDamage(_damage, transform.position);
                CombatJuiceVFX.Instance?.SpawnImpactSparks(hit.point, hit.normal, 8, new Color(1f, .68f, .25f));
                return;
            }
            transform.position = next;
            _age += dt;
            if (_age >= 4f) Despawn();
        }

        private bool TryHit(Vector3 delta, out RaycastHit hit)
        {
            var ray = new Ray(transform.position, _velocity);
            float distance = delta.magnitude;
            if (!Physics.Raycast(ray, out hit, distance, ~0, QueryTriggerInteraction.Ignore)) return false;
            if (!_owner || !hit.collider.transform.IsChildOf(_owner.transform)) return true;

            // A wing or the parrier's rig can be the first hit. A wall just beyond it still counts.
            hit = default;
            foreach (var candidate in Physics.RaycastAll(ray, distance, ~0, QueryTriggerInteraction.Ignore))
            {
                if (candidate.collider.transform.IsChildOf(_owner.transform)) continue;
                if (!hit.collider || candidate.distance < hit.distance) hit = candidate;
            }
            return hit.collider != null;
        }

        public bool TryParry(Vector3 newDirection, GameObject parrier)
        {
            newDirection = newDirection.normalized;
            if (_spent || _parried || !(newDirection.sqrMagnitude > 0f)) return false;
            _parried = true;
            _owner = parrier;
            _velocity = newDirection * 22f;
            transform.rotation = Quaternion.LookRotation(newDirection);
            if (_trail)
            {
                _trail.Clear();
                _trail.startColor = new Color(.18f, .8f, 1f);
                _trail.AddPosition(transform.position);
            }
            _age = 0f;
            StudioAudioSystem.Instance?.PlaySfx("galley_whack", .85f, 1.2f);
            return true;
        }
    }
}
