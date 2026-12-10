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
        private static readonly Color Amber = new Color(.86f, .32f, .045f);
        private static readonly Color ArcFlash = new Color(1f, .84f, .48f);
        private static readonly Color Coolant = new Color(.07f, .74f, .81f);
        private LineRenderer _nearStrip, _farStrip;
        private float _stripFill = -1f;
        private Color _stripTint;
        private float _cableTime, _mistTime, _contactTime;
        private float _baseMistRate, _mistWarmth;
        private bool _touching;
        private Vector3 _slide;

        private void Start()
        {
            if (!Area) Area = GetComponent<BoxCollider>();
            if (Area)
            {
                Area.isTrigger = true;
                Vector3 half = Area.size * .5f;
                // F3 contact boxes extend 5 cm into the deck. Keep the strips just above it.
                Vector3 deck = Area.center + Vector3.up * (.065f - half.y);
                const float width = .075f;
                Vector3 end = Vector3.right * half.x;
                Vector3 edge = Vector3.forward * Mathf.Max(0f, half.z - width * .5f);
                _nearStrip = Floor3IndicatorStrip.Create(Area.transform, "Near hazard edge", deck - edge - end, deck - edge + end, width);
                _farStrip = Floor3IndicatorStrip.Create(Area.transform, "Far hazard edge", deck + edge + end, deck + edge - end, width);
                SetStrips(0f, Color.clear);
            }
            if (Mist) _baseMistRate = Mist.emission.rateOverTimeMultiplier;
        }

        private void SetStrips(float fill, Color tint)
        {
            if (!_nearStrip || !_farStrip || (_stripFill == fill && _stripTint == tint)) return;
            _stripFill = fill;
            _stripTint = tint;
            _nearStrip.enabled = _farStrip.enabled = fill > 0f;
            if (fill <= 0f) return;
            // Each strip grows from its own end; the full pair marks the live footprint.
            _nearStrip.transform.localScale = _farStrip.transform.localScale = new Vector3(fill, 1f, 1f);
            Floor3IndicatorStrip.SetColor(_nearStrip, tint);
            Floor3IndicatorStrip.SetColor(_farStrip, tint);
        }

        private void OnDisable() => ResetHazard();

        private void ResetHazard()
        {
            SetStrips(0f, Color.clear);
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
            if (!ArcStart || !ArcEnd) { SetStrips(0f, Color.clear); return; }
            // Even repeated stalls must leave a visible charge frame and cannot consume the next rest.
            dt = Mathf.Min(dt, CableCharge * .5f);
            _contactTime = contact && _touching ? _contactTime + dt : 0f;
            _touching = contact;

            _cableTime += dt;
            if (_cableTime < 0f)
            {
                float discharge = 1f - Mathf.Clamp01((_cableTime + CableRest) / .25f);
                SetStrips(1f, Color.Lerp(Amber * .35f, ArcFlash, discharge));
                return;
            }
            if (_cableTime < CableCharge)
            {
                float charge = _cableTime / CableCharge;
                SetStrips(Mathf.Lerp(.25f, 1f, charge), Color.Lerp(Amber, ArcFlash, charge));
                return;
            }

            SetStrips(1f, ArcFlash);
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
            if (!Mist) { SetStrips(0f, Color.clear); return; }
            SetMistWarmth(warmth);
            if (!Mist.isPlaying) Mist.Play();
            if (_mistTime < MistLead)
            {
                _mistTime += dt;
                SetStrips(Mathf.Lerp(.25f, 1f, _mistTime / MistLead), Coolant);
                return;
            }

            SetStrips(1f, Color.Lerp(Coolant, new Color(.64f, .94f, 1f), warmth));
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

    internal static class Floor3IndicatorStrip
    {
        public static LineRenderer Create(Transform parent, string name, Vector3 start, Vector3 end, float width)
        {
            var strip = new GameObject(name).AddComponent<LineRenderer>();
            strip.transform.SetParent(parent, false);
            strip.transform.localPosition = start;
            strip.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            strip.useWorldSpace = false;
            strip.alignment = LineAlignment.TransformZ;
            strip.sharedMaterial = AttackWindupCue.Material;
            strip.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            strip.receiveShadows = false;
            strip.startWidth = strip.endWidth = width;
            strip.positionCount = 2;
            strip.SetPosition(0, Vector3.zero);
            strip.SetPosition(1, Quaternion.Inverse(strip.transform.localRotation) * (end - start));
            return strip;
        }

        public static void SetColor(LineRenderer strip, Color tint) => strip.startColor = strip.endColor = tint;
    }
}
