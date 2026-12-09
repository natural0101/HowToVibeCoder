using HowToVibeCoder.Core;
using HowToVibeCoder.Player;
using UnityEngine;

namespace HowToVibeCoder.Floor4
{
    public sealed class F4LaserHazard : MonoBehaviour
    {
        public int Index;
        public Transform BeamStart, BeamEnd;
        public LineRenderer Line;
        public float Damage = 10f;
        private float _time, _hitCooldown;
        private PlayerFPSController _cachedPlayer;
        private CharacterController _capsule;
        private void Update()
        {
            var d = Floor4Director.Instance;
            bool enabled = d && (d.LaserMask & (1 << Index)) == 0;
            var g = GameStateManager.Instance;
            if (g && g.CurrentScreen == GameScreen.Playing) { _time += Time.deltaTime; _hitCooldown -= Time.deltaTime; }
            // One second dim warning, two seconds dangerous, two seconds safe.
            float cycle = Mathf.Repeat(_time + Index * 1.3f, 5f);
            bool live = enabled && cycle >= 1 && cycle < 3;
            if (Line)
            {
                Line.enabled = enabled && cycle < 3;
                if (BeamStart && BeamEnd)
                {
                    Line.useWorldSpace = true; Line.positionCount = 2; Line.SetPosition(0, BeamStart.position); Line.SetPosition(1, BeamEnd.position);
                    // The amber trace thickens toward the trip point; a steady full-width red beam is live.
                    float charge = Mathf.SmoothStep(0f, 1f, cycle);
                    Line.startWidth = Line.endWidth = live ? .05f : Mathf.Lerp(.012f, .032f, charge);
                    Line.startColor = Line.endColor = live ? new Color(1f, .1f, .08f)
                        : Color.Lerp(new Color(.72f, .36f, .08f), new Color(1f, .72f, .18f), charge);
                }
            }
            var p = PlayerFPSController.Instance;
            if (!live || !g || g.CurrentScreen != GameScreen.Playing || !p || !BeamStart || !BeamEnd || _hitCooldown > 0) return;
            Vector3 a = BeamStart.position, b = BeamEnd.position;
            if (_cachedPlayer != p) { _cachedPlayer = p; _capsule = p.GetComponent<CharacterController>(); }
            var capsule = _capsule;
            float radius = capsule ? capsule.radius : .32f;
            float height = capsule ? capsule.height : p.IsCrouching ? p.CrouchHeight : p.StandHeight;
            Vector3 center = capsule ? p.transform.TransformPoint(capsule.center) : p.transform.position + Vector3.up * (height * .5f);
            Vector3 feet = center - Vector3.up * (height * .5f - radius);
            Vector3 head = center + Vector3.up * (height * .5f - radius);
            float contactRadius = radius + .025f;
            // Use the real, smoothly changing capsule; a crouched head can pass below high beams.
            for (int i = 0; i <= 5; i++)
            {
                Vector3 point = Vector3.Lerp(feet, head, i / 5f);
                Vector3 segment = b - a;
                float t = Mathf.Clamp01(Vector3.Dot(point - a, segment) / Mathf.Max(.001f, segment.sqrMagnitude));
                if ((point - (a + segment * t)).sqrMagnitude > contactRadius * contactRadius) continue;
                p.TakeDamage(Damage, a); _hitCooldown = .8f; break;
            }
        }
    }
}
