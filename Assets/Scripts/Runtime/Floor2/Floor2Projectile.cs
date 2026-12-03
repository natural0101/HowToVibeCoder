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
        private bool _parried;
        public static Floor2Projectile Launch(Vector3 position, Vector3 direction, float speed, float damage, GameObject owner, GameObject prefab = null)
        {
            var go = new GameObject("F2_PhysicalProjectile");
            go.transform.SetPositionAndRotation(position, Quaternion.LookRotation(direction.normalized));
            var projectile = go.AddComponent<Floor2Projectile>();
            projectile._velocity = direction.normalized * speed; projectile._damage = damage; projectile._owner = owner;
            GameObject visual = prefab ? Instantiate(prefab, go.transform, false) : RuntimeModelLoader.TryInstantiateModel("Weapons", "proj_taser_dart", go.transform);
            if (visual) foreach (var collider in visual.GetComponentsInChildren<Collider>()) { collider.enabled = false; Destroy(collider); }
            var sphere = go.AddComponent<SphereCollider>(); sphere.radius = .18f; sphere.isTrigger = true;
            return projectile;
        }
        private void Update()
        {
            var gsm = GameStateManager.Instance;
            if (!gsm || gsm.CurrentScreen != GameScreen.Playing) return;
            float dt = Time.deltaTime; _age += dt;
            Vector3 delta = _velocity * dt;
            if (Physics.Raycast(transform.position, _velocity.normalized, out var hit, delta.magnitude + .05f, ~0, QueryTriggerInteraction.Ignore))
            {
                if (!_owner || !hit.transform.IsChildOf(_owner.transform))
                {
                    if (_parried)
                        hit.collider.GetComponentInParent<IDamageable>()?.ApplyDamage(new DamageInfo { Amount = 160f, EgoBreakMultiplier = 2f,
                            Kind = DamageKind.Belt, ArmorPiercing = 1f, HitPoint = hit.point, HitDirection = _velocity.normalized, Instigator = _owner });
                    else hit.collider.GetComponentInParent<PlayerFPSController>()?.TakeDamage(_damage, transform.position);
                    CombatJuiceVFX.Instance?.SpawnImpactSparks(hit.point, hit.normal, 8, new Color(1f, .68f, .25f));
                    Destroy(gameObject); return;
                }
            }
            transform.position += delta;
            if (_age > 4f) Destroy(gameObject);
        }
        public bool TryParry(Vector3 newDirection, GameObject parrier)
        {
            if (_parried) return false;
            _parried = true; _owner = parrier; _velocity = newDirection.normalized * 22f;
            transform.rotation = Quaternion.LookRotation(newDirection); _age = 0;
            StudioAudioSystem.Instance?.PlaySfx("galley_whack", .85f, 1.2f);
            return true;
        }
    }
}
