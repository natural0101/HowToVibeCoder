using HowToVibeCoder.Audio;
using HowToVibeCoder.Core;
using HowToVibeCoder.Player;
using HowToVibeCoder.VFX;
using UnityEngine;

namespace HowToVibeCoder.Floor2
{
    public sealed class Floor2Projectile : MonoBehaviour, IParryable
    {
        private Vector3 _velocity;
        private float _damage, _age;
        private GameObject _owner;
        private bool _parried, _spent;

        public static Floor2Projectile Launch(Vector3 position, Vector3 direction, float speed, float damage, GameObject owner, GameObject prefab = null)
        {
            direction = direction.normalized;
            if (direction == Vector3.zero || speed <= 0f) return null;

            var go = new GameObject("F2_PhysicalProjectile");
            go.transform.SetPositionAndRotation(position, Quaternion.LookRotation(direction));
            var projectile = go.AddComponent<Floor2Projectile>();
            projectile._velocity = direction * speed;
            projectile._damage = damage;
            projectile._owner = owner;
            GameObject visual = prefab ? Instantiate(prefab, go.transform, false) : RuntimeModelLoader.TryInstantiateModel("Weapons", "proj_taser_dart", go.transform);
            if (visual) foreach (var collider in visual.GetComponentsInChildren<Collider>()) { collider.enabled = false; Destroy(collider); }
            var sphere = go.AddComponent<SphereCollider>(); sphere.radius = .18f; sphere.isTrigger = true;
            return projectile;
        }
        private void Update()
        {
            var gsm = GameStateManager.Instance;
            if (_spent || !gsm || gsm.CurrentScreen != GameScreen.Playing) return;
            float dt = Mathf.Min(Time.deltaTime, 4f - _age);
            Vector3 delta = _velocity * dt;
            if (dt > 0f && TryHit(delta, out var hit))
            {
                _spent = true;
                if (_parried)
                    hit.collider.GetComponentInParent<IDamageable>()?.ApplyDamage(new DamageInfo { Amount = 160f, EgoBreakMultiplier = 2f,
                        Kind = DamageKind.Belt, ArmorPiercing = 1f, HitPoint = hit.point, HitDirection = _velocity.normalized, Instigator = _owner });
                else hit.collider.GetComponentInParent<PlayerFPSController>()?.TakeDamage(_damage, transform.position);
                CombatJuiceVFX.Instance?.SpawnImpactSparks(hit.point, hit.normal, 8, new Color(1f, .68f, .25f));
                Destroy(gameObject);
                return;
            }
            transform.position += delta;
            _age += dt;
            if (_age >= 4f)
            {
                _spent = true;
                Destroy(gameObject);
            }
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
            if (_spent || _parried || newDirection == Vector3.zero) return false;
            _parried = true;
            _owner = parrier;
            _velocity = newDirection * 22f;
            transform.rotation = Quaternion.LookRotation(newDirection);
            _age = 0f;
            StudioAudioSystem.Instance?.PlaySfx("galley_whack", .85f, 1.2f);
            return true;
        }
    }
}
