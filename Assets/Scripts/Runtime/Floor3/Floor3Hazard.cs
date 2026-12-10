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
        private float _baseMistRate, _mistWarmth;
        private bool _touching;
        private Vector3 _slide;

        private void Start()
        {
            if (!Area) Area = GetComponent<BoxCollider>();
            if (Area) Area.isTrigger = true;
            if (Mist) _baseMistRate = Mist.emission.rateOverTimeMultiplier;
        }

        private void OnDisable() => ResetHazard();

        private void ResetHazard()
        {
            _warning.Hide();
            SetMistWarmth(0f);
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
            if (!game || !director || !player || !Area || !Area.enabled)
            {
                ResetHazard();
                return;
            }

            // Pausing (including settings opened from pause) freezes the current warning and cooldown.
            if (Time.timeScale == 0f) return;
            bool cable = Kind == Floor3HazardKind.LiveCable;
            bool active = cable ? !director.PowerOnline : (director.CoolingMask & (1 << BranchIndex)) != 0;
            if (!active || game.CurrentScreen != GameScreen.Playing)
            {
                ResetHazard();
                return;
            }

            float dt = Time.deltaTime;
            if (dt <= 0f) return;
            bool contact = !player.IsDowned && player.IsGrounded && Area.bounds.Contains(player.transform.position + Vector3.up * .15f);
            if (cable) TickCable(player, contact, dt);
            else TickMist(player, contact, dt, director.Boss ? director.Boss.RackWarmth : 0f);
        }

        private void TickCable(PlayerFPSController player, bool contact, float dt)
        {
            if (!ArcStart || !ArcEnd) return;
            // Even repeated stalls must leave a visible charge frame and cannot consume the next rest.
            dt = Mathf.Min(dt, CableCharge * .5f);
            _contactTime = contact && _touching ? _contactTime + dt : 0f;
            _touching = contact;

            _cableTime += dt;
            if (_cableTime < 0f) return;
            if (_cableTime < CableCharge)
            {
                _warning.Aim(transform, ArcStart.position, ArcEnd.position, _cableTime / CableCharge);
                return;
            }

            _warning.Hide();
            // Keep the part of this frame after the pulse; otherwise every cycle drifts at low FPS.
            float afterPulse = _cableTime - CableCharge;
            _cableTime = afterPulse - CableRest;
            VolumetricLightningVFX.SpawnArc(ArcStart.position, ArcEnd.position, .25f, .07f, 2);
            if (contact && _contactTime - afterPulse >= ContactGrace) player.TakeDamage(9, transform.position);
        }

        private void SetMistWarmth(float warmth)
        {
            if (!Mist || Mathf.Approximately(warmth, _mistWarmth)) return;
            _mistWarmth = warmth;
            var emission = Mist.emission;
            emission.rateOverTimeMultiplier = _baseMistRate * (1f + .5f * warmth);
        }

        private void TickMist(PlayerFPSController player, bool contact, float dt, float warmth)
        {
            if (!Mist) return;
            SetMistWarmth(warmth);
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
