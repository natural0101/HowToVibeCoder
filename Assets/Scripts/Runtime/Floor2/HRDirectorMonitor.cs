using HowToVibeCoder.Core;
using UnityEngine;

namespace HowToVibeCoder.Floor2
{
    public sealed class HRDirectorMonitor : MonoBehaviour, IDamageable
    {
        internal enum Screen { Board, Appraising, Salvo, Beam, Dazzled }

        public HRDirectorBoss Owner;
        public int Index;
        private Quaternion _restRotation;
        private float _recoil;
        private float _exposure;
        private Renderer _display;
        private int _displaySlot, _emissionProperty, _baseMap, _emissiveMap;
        private Screen _shownScreen;
        private Color _restEmission, _shownEmission;
        private MaterialPropertyBlock _boardBlock, _faceBlock, _restBlock;

        internal void Bind(HRDirectorBoss owner, int index)
        {
            Owner = owner;
            Index = index;
            _restRotation = transform.localRotation;
            // Override only the glass slot; the localized board remains on its original material.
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
                    _boardBlock = new MaterialPropertyBlock();
                    _restBlock = new MaterialPropertyBlock();
                    _display.GetPropertyBlock(_boardBlock, slot);
                    _display.GetPropertyBlock(_restBlock, slot);
                    _baseMap = Shader.PropertyToID(material.HasProperty("baseColorTexture") ? "baseColorTexture" : "_BaseMap");
                    _emissiveMap = Shader.PropertyToID(material.HasProperty("emissiveTexture") ? "emissiveTexture" : "_EmissionMap");
                    if (material.HasProperty(_baseMap) && material.HasProperty(_emissiveMap))
                    {
                        _faceBlock = new MaterialPropertyBlock();
                        _display.GetPropertyBlock(_faceBlock, slot);
                    }
                    _restEmission = _restBlock.HasProperty(emission) ? _restBlock.GetColor(emission) : material.GetColor(emission);
                    _shownEmission = _restEmission;
                    return;
                }
            }
        }

        internal void Recoil() => _recoil = 1f;

        internal void Pose(float integrity, float charge, bool overexposed, float dt, Screen screen)
        {
            _recoil = Mathf.MoveTowards(_recoil, 0f, dt * 5f);
            _exposure = Mathf.MoveTowards(_exposure, overexposed ? 1f : 0f, dt * (overexposed ? 16f : 8f));
            float pitch = 11f * (1f - integrity) - 16f * charge + 13f * _recoil;
            // Fold sideways under the ring light, independently of the forward firing tell.
            float roll = (1 - Index) * (1f - integrity) * 9f + (Index == 2 ? -16f : 16f) * _exposure;
            transform.localRotation = _restRotation * Quaternion.Euler(pitch, 0f, roll);

            var emission = _restEmission * Mathf.Lerp(.28f, 1f, integrity);
            emission = Color.Lerp(emission, new Color(.25f, 1.55f, 2f), _exposure);
            if (screen == Screen.Salvo || screen == Screen.Beam)
            {
                var warning = screen == Screen.Beam ? new Color(1.8f, .22f, .1f) : new Color(1.7f, .65f, .12f);
                emission = Color.Lerp(warning, new Color(2.4f, 1.45f, .62f), Mathf.SmoothStep(0f, 1f, charge));
            }
            SetScreen(screen, Color.Lerp(emission, Color.white * 1.8f, _recoil * _recoil));
        }

        private void SetScreen(Screen screen, Color emission)
        {
            if (_faceBlock == null) screen = Screen.Board;
            if (!_display || (_shownScreen == screen && _shownEmission == emission)) return;
            var block = screen == Screen.Board ? _boardBlock : _faceBlock;
            if (screen != Screen.Board && _shownScreen != screen)
            {
                var face = Owner.FaceTexture(screen);
                block.SetTexture(_baseMap, face);
                block.SetTexture(_emissiveMap, face);
            }
            _shownScreen = screen;
            _shownEmission = emission;
            if (screen == Screen.Board && emission == _restEmission)
            {
                _display.SetPropertyBlock(_restBlock.isEmpty ? null : _restBlock, _displaySlot);
                return;
            }
            block.SetColor(_emissionProperty, emission);
            _display.SetPropertyBlock(block, _displaySlot);
        }

        internal static Texture2D DrawFace(Screen screen)
        {
            // Authored at display resolution: broad eye and mouth shapes survive across the arena.
            string[] rows = screen switch
            {
                Screen.Appraising => new[] {
                    "               ++++++", "  +++++++     ++", "",
                    "   #####       #####", "     ###         ###", "",
                    "", "                ##", "        #########"
                },
                Screen.Salvo => new[] {
                    " ++                ++", "  ++++          ++++", "     +++      +++",
                    "   ####       ####", "    ###       ###", "",
                    "        ######", "       ##    ##", "        ######"
                },
                Screen.Beam => new[] {
                    "   +++++      +++++", "      +++    +++", "",
                    " ########    ########", "      ##      ##", "",
                    "", "       ########", "       ++++++++"
                },
                Screen.Dazzled => new[] {
                    "   ##            ##", "     ##        ##", "       ##    ##",
                    "     ##        ##", "   ##            ##", "",
                    "        ##  ##", "      ##  ##  ##", ""
                },
                _ => throw new System.ArgumentOutOfRangeException(nameof(screen))
            };
            Color32 ink = screen switch
            {
                Screen.Salvo => new Color32(255, 195, 91, 255),
                Screen.Beam => new Color32(255, 120, 86, 255),
                Screen.Dazzled => new Color32(172, 242, 255, 255),
                _ => new Color32(177, 229, 204, 255)
            };
            // Oversample the pixel cells so trilinear filtering smooths their edges, not the entire face.
            const int cell = 4, columns = 24, lines = 14;
            const int width = columns * cell, height = lines * cell;
            var pixels = new Color32[width * height];
            var glass = new Color32(17, 30, 34, 255);
            System.Array.Fill(pixels, glass);
            var brow = Color32.Lerp(glass, ink, .78f);
            for (int row = 0; row < rows.Length; row++)
            {
                string marks = rows[row];
                for (int x = 0; x < marks.Length; x++)
                {
                    if (marks[x] == ' ') continue;
                    int start = ((lines - 3 - row) * width + x + 1) * cell;
                    for (int y = 0; y < cell; y++)
                        System.Array.Fill(pixels, marks[x] == '#' ? ink : brow, start + y * width, cell);
                }
            }
            var texture = new Texture2D(width, height, TextureFormat.RGBA32, true)
            {
                name = "Max / " + screen, wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear
            };
            texture.SetPixels32(pixels);
            texture.Apply(true, true);
            return texture;
        }

        internal void ResetPose()
        {
            _recoil = _exposure = 0f;
            transform.localRotation = _restRotation;
            SetScreen(Screen.Board, _restEmission);
        }

        public bool ApplyDamage(DamageInfo info) => Owner && Owner.DamageMonitor(Index, info);
    }
}

