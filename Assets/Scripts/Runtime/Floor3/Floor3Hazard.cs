using HowToVibeCoder.Core;
using HowToVibeCoder.Entities;
using HowToVibeCoder.Player;
using HowToVibeCoder.VFX;
using UnityEngine;

namespace HowToVibeCoder.Floor3
{
    public enum Floor3HazardKind { LiveCable, CryoMist }

    public sealed class Floor3Hazard : MonoBehaviour
    {
        public Floor3HazardKind Kind;
        public int BranchIndex;
        public BoxCollider Area;
        public Transform ArcStart, ArcEnd;
        public ParticleSystem Mist;

        private const float CableCharge = .75f, CableRest = .95f, ContactGrace = .18f;
        private const float MistLead = .65f;
        private readonly AttackWindupCue _warning = new AttackWindupCue();
        private float _cableTime, _mistTime, _contactTime;
        private bool _touching;
        private Vector3 _slide;

        private void Start()
        {
            if (!Area) Area = GetComponent<BoxCollider>();
            if (Area) Area.isTrigger = true;
        }

        private void OnDisable() => ResetHazard();

        private void ResetHazard()
        {
            _warning.Hide();
            if (Mist && Mist.isPlaying) Mist.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            _cableTime = _mistTime = _contactTime = 0f;
            _touching = false;
            _slide = Vector3.zero;
        }

        private void LateUpdate()
        {
            var game = GameStateManager.Instance;
            var director = Floor3Director.Instance;
            var player = PlayerFPSController.Instance;
            if (!game || game.CurrentScreen != GameScreen.Playing || !director || !player || !Area || !Area.enabled)
            {
                ResetHazard();
                return;
            }

            bool cable = Kind == Floor3HazardKind.LiveCable;
            bool active = cable ? !director.PowerOnline : (director.CoolingMask & (1 << BranchIndex)) != 0;
            if (!active)
            {
                ResetHazard();
                return;
            }

            float dt = Time.deltaTime;
            if (dt <= 0f) return;
            bool contact = !player.IsDowned && player.IsGrounded && Area.bounds.Contains(player.transform.position + Vector3.up * .15f);
            if (cable) TickCable(player, contact, dt);
            else TickMist(player, contact, dt);
        }

        private void TickCable(PlayerFPSController player, bool contact, float dt)
        {
            if (!ArcStart || !ArcEnd) return;
            _contactTime = contact && _touching ? _contactTime + dt : 0f;
            _touching = contact;

            if (_cableTime < 0f)
            {
                _cableTime = Mathf.Min(0f, _cableTime + dt);
                return;
            }
            if (_cableTime < CableCharge)
            {
                _warning.Aim(transform, ArcStart.position, ArcEnd.position, _cableTime / CableCharge);
                _cableTime += dt;
                return;
            }

            _warning.Hide();
            _cableTime = -CableRest;
            VolumetricLightningVFX.SpawnArc(ArcStart.position, ArcEnd.position, .25f, .07f, 2);
            if (contact && _contactTime >= ContactGrace) player.TakeDamage(9, transform.position);
        }

        private void TickMist(PlayerFPSController player, bool contact, float dt)
        {
            if (!Mist) return;
            if (!Mist.isPlaying) Mist.Play();
            if (_mistTime < MistLead)
            {
                _mistTime += dt;
                return;
            }

            if (contact)
            {
                if (!_touching)
                {
                    Vector3 entryVelocity = player.GetComponent<CharacterController>().velocity;
                    entryVelocity.y = 0f;
                    _slide = Vector3.ClampMagnitude(entryVelocity, 3f);
                }
                _slide = Vector3.MoveTowards(_slide, Vector3.zero, dt * .7f);
                player.ApplySurfaceDrift(_slide * (dt * 6.5f));
            }
            _touching = contact;
        }
    }
}
