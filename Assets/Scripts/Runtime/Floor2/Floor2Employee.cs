using System;
using HowToVibeCoder.Audio;
using HowToVibeCoder.Core;
using HowToVibeCoder.Player;
using HowToVibeCoder.VFX;
using UnityEngine;

namespace HowToVibeCoder.Floor2
{
    public enum Floor2EmployeeRole { OfficeManager, FoosballChampion, PajamaSenior, CatTeamLead, CameraOffRemote }
    public enum Floor2Counter { Fish, Match, Blanket, Light }
    public sealed class Floor2Employee : MonoBehaviour, IDamageable, IInteractable
    {
        public Floor2EmployeeRole Role;
        public Transform VisualRoot;
        public bool Resolved, Subdued;
        public float Health = 280f, Ego = 180f;
        public GameObject ProjectilePrefab;
        private Vector3 _home, _lure;
        private float _attack = 3f, _windup, _stun, _revealed, _lureTime, _hintTime;
        private bool _armor = true;
        private Vector3 _aim;
        public bool CameraHidden => Role == Floor2EmployeeRole.CameraOffRemote && _revealed <= 0f && !Subdued && !Resolved;
        private void Start()
        {
            _home = transform.position;
            if (!GetComponent<Collider>()) { var c = gameObject.AddComponent<CapsuleCollider>(); c.height = 1.8f; c.radius = .34f; c.center = Vector3.up * .9f; }
        }
        public string DisplayName => Role switch
        {
            Floor2EmployeeRole.OfficeManager => LocalizationDB.T("Ресурс-коуч", "Resource coach"),
            Floor2EmployeeRole.FoosballChampion => LocalizationDB.T("Чемпион питчей", "Pitch champion"),
            Floor2EmployeeRole.PajamaSenior => LocalizationDB.T("Лид дизайн-системы", "Design system lead"),
            Floor2EmployeeRole.CatTeamLead => LocalizationDB.T("Кот-тимлид", "Team lead cat"),
            _ => LocalizationDB.T("Удалёнщик без камеры", "Camera-off remote worker")
        };
        private void Update()
        {
            var gsm = GameStateManager.Instance;
            if (!gsm || gsm.CurrentScreen != GameScreen.Playing || Resolved || Subdued) return;
            float dt = Time.deltaTime;
            _revealed = Mathf.Max(0, _revealed - dt); _stun = Mathf.Max(0, _stun - dt); _hintTime -= dt;
            if (_stun > 0) return;
            var player = PlayerFPSController.Instance;
            if (!player) return;
            Vector3 delta = player.transform.position - transform.position; delta.y = 0;
            float distance = delta.magnitude;
            if (_lureTime > 0)
            {
                _lureTime -= dt;
                Move(_lure, Role == Floor2EmployeeRole.CatTeamLead ? 3.8f : 2f, dt);
                return;
            }
            if (distance > 13f) { Move(_home + new Vector3(Mathf.Sin(Time.time * .4f), 0, Mathf.Cos(Time.time * .4f)) * 1.6f, .8f, dt); return; }
            if (delta.sqrMagnitude > .01f) transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(delta), dt * 5f);
            if (Role == Floor2EmployeeRole.CatTeamLead)
            {
                Move(_home + new Vector3(Mathf.Sin(Time.time), 0, Mathf.Cos(Time.time)) * 3f, 3.8f, dt);
                if (distance < 3f) player.Stamina = Mathf.Max(0f, player.Stamina - dt * 12f);
            }
            else if (Role == Floor2EmployeeRole.CameraOffRemote && CameraHidden)
                Move(_home - delta.normalized * 2.5f, 2.5f, dt);
            else if (distance > 7f && (transform.position - _home).sqrMagnitude < 64f)
                Move(player.transform.position, Role == Floor2EmployeeRole.PajamaSenior ? 1f : 1.7f, dt);
            if (_windup > 0)
            {
                _windup -= dt;
                if (_windup <= 0)
                {
                    Floor2Projectile.Launch(transform.position + Vector3.up * 1.35f,
                        _aim - transform.position - Vector3.up * 1.35f, Role == Floor2EmployeeRole.FoosballChampion ? 15f : 10f,
                        10f, gameObject, ProjectilePrefab);
                    _attack = Role == Floor2EmployeeRole.FoosballChampion ? 2.9f : 4.8f;
                }
            }
            else if ((_attack -= dt) <= 0 && distance < 13f)
            {
                _aim = player.transform.position + Vector3.up;
                _windup = .8f;
                CombatJuiceVFX.Instance?.SpawnHologramBubble(transform.position + Vector3.up * 2.1f,
                    Role == Floor2EmployeeRole.FoosballChampion ? LocalizationDB.T("ЛОВИ ПОДАЧУ!", "CATCH THIS!") : LocalizationDB.T("БЫСТРЫЙ ВОПРОС!", "QUICK QUESTION!"), .8f);
            }
        }
        private void Move(Vector3 target, float speed, float dt)
        {
            Vector3 delta = target - transform.position; delta.y = 0;
            if (delta.sqrMagnitude < .04f) return;
            Floor2Movement.Move(transform, delta.normalized * Mathf.Min(speed * dt, delta.magnitude), .35f, 1.7f);
        }
        public void LureTo(Vector3 point, float duration)
        {
            if (Resolved || Subdued || (point - transform.position).sqrMagnitude > 400f) return;
            _lure = point; _lureTime = duration;
            if (Role == Floor2EmployeeRole.CatTeamLead) { Ego = Mathf.Max(0, Ego - 75f); if (Ego == 0) Subdue(); }
        }
        public void ApplyCounter(Floor2Counter counter, Vector3 origin)
        {
            if (Resolved) return;
            if (counter == Floor2Counter.Light) { _revealed = 9f; _stun = 2.2f; }
            if (counter == Floor2Counter.Blanket) { _stun = 5f; _armor = false; Ego = Mathf.Max(0, Ego - 65f); }
            if (counter == Floor2Counter.Match && Role == Floor2EmployeeRole.FoosballChampion) { _stun = 5f; Ego = Mathf.Max(0, Ego - 90f); }
            if (counter == Floor2Counter.Fish && Role == Floor2EmployeeRole.OfficeManager) { _stun = 5f; Ego = Mathf.Max(0, Ego - 90f); }
            _windup = 0f;
            if (Ego <= 0) Subdue();
        }
        public bool ApplyDamage(DamageInfo info)
        {
            if (Resolved || Subdued) return false;
            if (CameraHidden)
            {
                if (_hintTime <= 0) { _hintTime = 4f; GameStateManager.Instance?.RequestBanner(LocalizationDB.T("Камера выключена. Наведи кольцевую лампу!", "Camera is off. Aim a ring light!")); }
                return false;
            }
            if (info.Kind == DamageKind.SolderingIron || info.Kind == DamageKind.Electric) _armor = false;
            float armor = Role == Floor2EmployeeRole.PajamaSenior && _armor ? .4f : 1f;
            Health = Mathf.Max(1f, Health - info.Amount * armor);
            Ego = Mathf.Max(0f, Ego - info.Amount * Mathf.Max(1f, info.EgoBreakMultiplier) * armor);
            CombatJuiceVFX.Instance?.SpawnImpactSparks(info.HitPoint, -info.HitDirection, 5, new Color(1f, .65f, .25f));
            _stun = .18f;
            if (Health <= 1f || Ego <= 0f) Subdue();
            return true;
        }
        private void Subdue()
        {
            Subdued = true; _windup = 0f;
            GameStateManager.Instance?.RequestBanner(LocalizationDB.FormatT("{0}: готов к оформлению [E].", "{0}: ready to process [E].", DisplayName));
        }
        public bool CanInteract() => Subdued && !Resolved && GameStateManager.Instance && GameStateManager.Instance.CurrentScreen == GameScreen.Playing;
        public string GetPromptText() => LocalizationDB.FormatT("[E] Оформить: {0}", "[E] Process: {0}", DisplayName);
        public void Interact(GameObject interactor)
        {
            if (!CanInteract()) return;
            Resolved = true;
            Floor2Director.Instance?.RegisterEmployee(Role);
            StudioAudioSystem.Instance?.PlaySfx("case_tick", .8f);
        }
        [Serializable] public sealed class Snapshot { public Floor2EmployeeRole Role; public Vector3 Position; public Quaternion Rotation; public float Health, Ego, Revealed; public bool Resolved, Subdued, Armor; }
        public Snapshot CaptureState() => new Snapshot { Role = Role, Position = transform.position, Rotation = transform.rotation,
            Health = Health, Ego = Ego, Revealed = _revealed, Resolved = Resolved, Subdued = Subdued, Armor = _armor };
        public void RestoreState(Snapshot saved)
        {
            Health = saved.Health; Ego = saved.Ego; _revealed = saved.Revealed; Resolved = saved.Resolved; Subdued = saved.Subdued; _armor = saved.Armor;
            transform.SetPositionAndRotation(saved.Position, saved.Rotation); _attack = 3f; _windup = 0f;
        }
    }

    internal static class Floor2Movement
    {
        private static readonly RaycastHit[] Hits = new RaycastHit[40];
        public static void Move(Transform actor, Vector3 delta, float radius, float height)
        {
            float distance = delta.magnitude;
            if (distance <= .0001f) return;
            var direction = delta / distance;
            int count = Physics.CapsuleCastNonAlloc(actor.position + Vector3.up * (radius + .08f),
                actor.position + Vector3.up * Mathf.Max(radius + .1f, height - radius), radius,
                direction, Hits, distance + .03f, ~0, QueryTriggerInteraction.Ignore);
            float allowed = distance;
            Vector3 normal = Vector3.zero;
            for (int i = 0; i < count; i++)
                if (Hits[i].collider && !Hits[i].collider.transform.IsChildOf(actor) && Hits[i].normal.y < .55f && Hits[i].distance < allowed)
                { allowed = Mathf.Max(0, Hits[i].distance - .03f); normal = Hits[i].normal; }
            actor.position += direction * allowed;
            if (normal != Vector3.zero && allowed < distance)
            {
                Vector3 side = Vector3.ProjectOnPlane(delta, normal); side.y = 0;
                if (side.sqrMagnitude > .0001f && !Physics.SphereCast(actor.position + Vector3.up, radius, side.normalized, out _, side.magnitude + .03f, ~0, QueryTriggerInteraction.Ignore)) actor.position += side;
            }
        }
    }
}
