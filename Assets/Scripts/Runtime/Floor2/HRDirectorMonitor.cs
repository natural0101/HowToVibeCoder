using HowToVibeCoder.Core;
using UnityEngine;

namespace HowToVibeCoder.Floor2
{
    public sealed class HRDirectorMonitor : MonoBehaviour, IDamageable
    {
        public HRDirectorBoss Owner;
        public int Index;
        private Quaternion _restRotation;
        private float _recoil;
        private float _exposure;
        private Renderer _display;
        private int _displaySlot, _emissionProperty;
        private Color _restEmission, _shownEmission;
        private MaterialPropertyBlock _displayBlock, _restBlock;

        internal void Bind(HRDirectorBoss owner, int index)
        {
            Owner = owner;
            Index = index;
            _restRotation = transform.localRotation;
            // Only tint the emissive screen; the frame and localized sprint texture stay intact.
            foreach (var renderer in GetComponentsInChildren<MeshRenderer>(true))
            {
                var materials = renderer.sharedMaterials;
                for (int slot = 0; slot < materials.Length; slot++)
                {
                    var material = materials[slot];
                    if (!material || !material.name.Contains("Embedded sprint display")) continue;
                    int emission = Shader.PropertyToID(material.HasProperty("emissiveFactor") ? "emissiveFactor" : "_EmissionColor");
                    if (!material.HasProperty(emission)) continue;
                    _display = renderer;
                    _displaySlot = slot;
                    _emissionProperty = emission;
                    _displayBlock = new MaterialPropertyBlock();
                    _restBlock = new MaterialPropertyBlock();
                    _display.GetPropertyBlock(_restBlock, slot);
                    _restEmission = _restBlock.HasProperty(emission) ? _restBlock.GetColor(emission) : material.GetColor(emission);
                    _shownEmission = _restEmission;
                    return;
                }
            }
        }

        internal void Recoil() => _recoil = 1f;

        internal void Pose(float integrity, float charge, bool overexposed, float dt)
        {
            _recoil = Mathf.MoveTowards(_recoil, 0f, dt * 5f);
            _exposure = Mathf.MoveTowards(_exposure, overexposed ? 1f : 0f, dt * (overexposed ? 16f : 8f));
            float pitch = 11f * (1f - integrity) - 16f * charge + 13f * _recoil;
            // Fold sideways under the ring light, independently of the forward firing tell.
            float roll = (1 - Index) * (1f - integrity) * 9f + (Index == 2 ? -16f : 16f) * _exposure;
            transform.localRotation = _restRotation * Quaternion.Euler(pitch, 0f, roll);

            var emission = _restEmission * Mathf.Lerp(.28f, 1f, integrity);
            if (charge > 0f)
            {
                // Identify the firing wing early, then brighten the screen just before the shot.
                var warning = Color.Lerp(new Color(1.7f, .32f, .05f), new Color(2.4f, 1.15f, .24f),
                    Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.65f, 1f, charge)));
                emission = Color.Lerp(emission, warning, Mathf.Clamp01(charge * 5f));
            }
            emission = Color.Lerp(emission, new Color(.25f, 1.55f, 2f), _exposure);
            SetEmission(Color.Lerp(emission, Color.white * 1.8f, _recoil * _recoil));
        }

        private void SetEmission(Color emission)
        {
            if (!_display || _shownEmission == emission) return;
            _shownEmission = emission;
            if (emission == _restEmission)
            {
                _display.SetPropertyBlock(_restBlock.isEmpty ? null : _restBlock, _displaySlot);
                return;
            }
            _display.GetPropertyBlock(_displayBlock, _displaySlot);
            _displayBlock.SetColor(_emissionProperty, emission);
            _display.SetPropertyBlock(_displayBlock, _displaySlot);
        }

        internal void ResetPose()
        {
            _recoil = _exposure = 0f;
            transform.localRotation = _restRotation;
            SetEmission(_restEmission);
        }

        public bool ApplyDamage(DamageInfo info) => Owner && Owner.DamageMonitor(Index, info);
    }
}

