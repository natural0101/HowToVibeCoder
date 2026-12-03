using HowToVibeCoder.Core;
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
        private float _cooldown, _arcTimer;
        private Vector3 _previousPosition, _slide;
        private bool _inside, _tracked;
        private void Start()
        {
            if (!Area) Area = GetComponent<BoxCollider>();
            if (Area) Area.isTrigger = true;
        }
        private void LateUpdate()
        {
            var g = GameStateManager.Instance; var d = Floor3Director.Instance; var p = PlayerFPSController.Instance;
            if (!g || g.CurrentScreen != GameScreen.Playing || !d || !p || !Area) return;
            float dt = Time.deltaTime; _cooldown -= dt; _arcTimer -= dt;
            bool active = Kind == Floor3HazardKind.LiveCable ? !d.PowerOnline : (d.CoolingMask & (1 << BranchIndex)) != 0;
            if (Mist && Mist.isPlaying != active) { if (active) Mist.Play(); else Mist.Stop(); }
            if (active && Kind == Floor3HazardKind.LiveCable && _arcTimer <= 0 && ArcStart && ArcEnd)
            {
                _arcTimer = 1.6f;
                VolumetricLightningVFX.SpawnArc(ArcStart.position, ArcEnd.position, .3f, .07f, 2);
            }
            Vector3 position = p.transform.position;
            bool inside = active && Area.bounds.Contains(position + Vector3.up * .15f);
            if (inside && p.IsGrounded)
            {
                if (Kind == Floor3HazardKind.LiveCable && _cooldown <= 0)
                {
                    _cooldown = 1f; p.TakeDamage(9, transform.position);
                }
                else if (Kind == Floor3HazardKind.CryoMist)
                {
                    if (!_inside && _tracked && dt > .0001f) { _slide = Vector3.ClampMagnitude((position - _previousPosition) / dt, 3f); _slide.y = 0; }
                    _slide = Vector3.MoveTowards(_slide, Vector3.zero, dt * .7f);
                    p.ApplySurfaceDrift(_slide * (dt * 6.5f));
                }
            }
            _inside = inside; _tracked = true; _previousPosition = position;
        }
    }
}
