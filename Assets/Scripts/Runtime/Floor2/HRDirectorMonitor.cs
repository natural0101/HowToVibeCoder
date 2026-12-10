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
            _exposure = Mathf.MoveTowards(_exposure, overexposed ? 1f : 0f, dt * 7f);
            float pitch = 11f * (1f - integrity) - 16f * charge + 13f * _recoil;
            // Fold sideways under the ring light, independently of the forward firing tell.
            float roll = (1 - Index) * (1f - integrity) * 9f + (Index == 2 ? -16f : 16f) * _exposure;
            transform.localRotation = _restRotation * Quaternion.Euler(pitch, 0f, roll);

            var emission = Color.Lerp(_restEmission * Mathf.Lerp(.4f, 1f, integrity),
                new Color(.55f, 1.45f, 1.65f), _exposure);
            emission = Color.Lerp(emission, new Color(2f, .52f, .13f), charge);
            SetEmission(Color.Lerp(emission, Color.white * 1.6f, _recoil));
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

