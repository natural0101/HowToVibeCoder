using UnityEngine;
using UnityEngine.UI;

namespace HowToVibeCoder.UI
{
    /// <summary>Shared nine-slice styling; weapon slot frames also ease between selection states.</summary>
    internal sealed class HotbarDockVisuals : BaseMeshEffect
    {
        internal static readonly Color32 DockColor = new Color32(16, 19, 23, 198);
        internal static readonly Color32 IdleSlotColor = new Color32(235, 241, 248, 7);
        internal static readonly Color32 SelectedSlotColor = new Color32(234, 196, 128, 36);
        internal static readonly Color32 SelectionColor = new Color32(245, 196, 116, 229);
        internal static readonly Color32 NumberColor = new Color32(248, 249, 246, 255);
        internal static readonly Color32 EmptyNumberColor = new Color32(196, 204, 211, 255);
        internal static readonly Color32 SelectedNumberColor = new Color32(38, 29, 21, 255);
        private static readonly Color32 RaisedFace = new Color32(49, 59, 68, 255);
        private static readonly Color32 PressedFace = new Color32(247, 204, 132, 255);

        // Even two adjacent 84-unit slots at peak fit the 92-unit pitch.
        private const float RestScale = 1.035f;
        private const float PeakScale = 1.09f;
        private const float AttackTime = .065f;
        private const float SettleTime = .15f;
        private Transform _slot;
        private float _frameOpacity;
        private bool _selected;
        private float _fromScale;
        private float _elapsed;
        private Image _badgeFace;
        private Shadow _badgeLip;

        internal static void Style(UnityEngine.UI.Image image, bool edge = false)
        {
            if (image == null) return;
            var canvas = image.GetComponentInParent<Canvas>(true);
            var owner = canvas ? canvas.gameObject : image.gameObject;
            if (!owner.TryGetComponent<HotbarDockAtlas>(out var atlas))
                atlas = owner.AddComponent<HotbarDockAtlas>();
            bool slotFrame = edge && image.name == "Frame" && image.transform.parent != null
                && image.transform.parent.name.StartsWith("WeaponSlot", System.StringComparison.Ordinal);
            image.sprite = atlas.GetSprite(edge, slotFrame);
            image.type = UnityEngine.UI.Image.Type.Sliced;
            image.fillCenter = !edge;
            image.pixelsPerUnitMultiplier = 1f;
            image.raycastTarget = false;
            if (!edge && image.name == "WeaponDock")
                HowToVibeCoder.Core.CampaignHud.StyleReadouts(image.transform.parent);
            if (slotFrame && !image.TryGetComponent<HotbarDockVisuals>(out _))
                image.gameObject.AddComponent<HotbarDockVisuals>();
        }

        internal static void BindNumberBadge(Image frame, Text number)
        {
            var visuals = frame.GetComponent<HotbarDockVisuals>();
            var face = new GameObject("NumberKeycap", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            var faceRect = face.rectTransform;
            faceRect.SetParent(frame.transform.parent, false);
            faceRect.anchorMin = faceRect.anchorMax = faceRect.pivot = Vector2.up;
            faceRect.sizeDelta = new Vector2(24f, 24f);
            Style(face);
            face.pixelsPerUnitMultiplier = 3f;
            visuals._badgeFace = face;
            visuals._badgeLip = face.gameObject.AddComponent<Shadow>();

            var digit = number.rectTransform;
            digit.SetParent(faceRect, false);
            digit.anchorMin = Vector2.zero;
            digit.anchorMax = Vector2.one;
            digit.offsetMin = new Vector2(2f, 0f);
            digit.offsetMax = new Vector2(-2f, 0f);
            number.alignment = TextAnchor.MiddleCenter;
            number.fontSize = 16;
            number.lineSpacing = 1f;
            var inkShadow = number.gameObject.AddComponent<Shadow>();
            inkShadow.effectColor = new Color(0f, 0f, 0f, .22f);
            inkShadow.effectDistance = new Vector2(0f, -.6f);
            visuals.SetBadgePressed(frame.color.a > 0f);
        }

        private void SetBadgePressed(bool pressed)
        {
            if (!_badgeFace) return;
            // Same footprint in both states: the face travels into its lip like a key.
            _badgeFace.rectTransform.anchoredPosition = new Vector2(5f, pressed ? -7f : -5f);
            _badgeFace.color = pressed ? PressedFace : RaisedFace;
            _badgeLip.effectColor = pressed ? new Color32(112, 77, 42, 255) : new Color32(12, 17, 22, 255);
            _badgeLip.effectDistance = new Vector2(0f, pressed ? -1f : -3f);
        }

        protected override void OnEnable()
        {
            if (Application.isPlaying && graphic != null)
            {
                _slot = transform.parent;
                _frameOpacity = graphic.color.a;
                _selected = _frameOpacity > 0f;
                SetBadgePressed(_selected);
                _elapsed = AttackTime + SettleTime;
                _slot.localScale = Vector3.one * (_selected ? RestScale : 1f);
            }
            base.OnEnable();
        }

        protected override void OnDisable()
        {
            if (_slot) _slot.localScale = Vector3.one;
            base.OnDisable();
        }

        private void LateUpdate()
        {
            if (!_slot || graphic == null) return;
            // The HUD owns Image.color. Read selection from it so empty slots and bare hands
            // follow the same rules as the weapon icon and number.
            float target = graphic.color.a;
            bool selected = target > 0f;
            float delta = Time.unscaledDeltaTime;
            if (selected != _selected)
            {
                _selected = selected;
                SetBadgePressed(selected);
                _fromScale = _slot.localScale.x;
                _elapsed = 0f;
            }
            float duration = selected ? AttackTime + SettleTime : SettleTime;
            if (_elapsed < duration)
            {
                _elapsed = Mathf.Min(_elapsed + delta, duration);
                float scale;
                if (!selected)
                    scale = Mathf.SmoothStep(_fromScale, 1f, _elapsed / SettleTime);
                else if (_elapsed < AttackTime)
                    scale = Mathf.SmoothStep(_fromScale, PeakScale, _elapsed / AttackTime);
                else
                    scale = Mathf.SmoothStep(PeakScale, RestScale, (_elapsed - AttackTime) / SettleTime);
                _slot.localScale = Vector3.one * scale;
            }
            if (_frameOpacity != target)
            {
                _frameOpacity = Mathf.MoveTowards(_frameOpacity, target, delta * (selected ? 18f : 11f));
                graphic.SetVerticesDirty();
            }
        }

        public override void ModifyMesh(VertexHelper vertices)
        {
            if (!Application.isPlaying || !IsActive()) return;
            Color32 tint = SelectionColor;
            tint.a = (byte)Mathf.RoundToInt(_frameOpacity * 255f);
            var vertex = default(UIVertex);
            for (int i = 0; i < vertices.currentVertCount; i++)
            {
                vertices.PopulateUIVertex(ref vertex, i);
                vertex.color = tint;
                vertices.SetUIVertex(vertex, i);
            }
        }
    }

    // The fill and rim share a texture and live as long as the canvas using them.
    internal sealed class HotbarDockAtlas : MonoBehaviour
    {
        private Sprite _fill;
        private Sprite _edge;
        private Sprite _selectionEdge;
        private Texture2D _texture;

        internal Sprite GetSprite(bool edge, bool slotFrame)
        {
            if (!_fill || !_edge || !_selectionEdge) CreateAtlas();
            if (slotFrame) return _selectionEdge;
            return edge ? _edge : _fill;
        }

        private void CreateAtlas()
        {
            ReleaseAtlas();
            const int size = 48;
            const float radius = 12f;
            _texture = new Texture2D(size, size * 3, TextureFormat.RGBA32, false)
            {
                name = "WeaponDockAtlas", filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.DontSave
            };
            var pixels = new Color32[size * size * 3];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float qx = Mathf.Abs(x + .5f - size * .5f) - (size * .5f - 1f - radius);
                    float qy = Mathf.Abs(y + .5f - size * .5f) - (size * .5f - 1f - radius);
                    float outsideX = Mathf.Max(qx, 0f), outsideY = Mathf.Max(qy, 0f);
                    float distance = Mathf.Sqrt(outsideX * outsideX + outsideY * outsideY)
                        + Mathf.Min(Mathf.Max(qx, qy), 0f) - radius;
                    float fill = Mathf.Clamp01(.5f - distance);
                    float rim = fill * Mathf.Clamp01(distance + 1.5f);
                    // A crisp rim with light falling off towards the icon. Other UI keeps its thin edge.
                    float glow = Mathf.Clamp01(1f + distance / 5f);
                    float selectionRim = Mathf.Max(rim, fill * glow * glow * .65f);
                    pixels[y * size + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(fill * 255f));
                    pixels[(y + size) * size + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(rim * 255f));
                    pixels[(y + 2 * size) * size + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(selectionRim * 255f));
                }
            _texture.SetPixels32(pixels);
            _texture.Apply(false, true);
            _fill = MakeSprite(_texture, new Rect(0, 0, size, size), "WeaponDockFill");
            _edge = MakeSprite(_texture, new Rect(0, size, size, size), "WeaponDockEdge");
            _selectionEdge = MakeSprite(_texture, new Rect(0, 2 * size, size, size), "WeaponSlotGlow");
        }

        private void OnDestroy() => ReleaseAtlas();

        private void ReleaseAtlas()
        {
            DestroyOwned(_fill);
            DestroyOwned(_edge);
            DestroyOwned(_selectionEdge);
            DestroyOwned(_texture);
            _fill = _edge = _selectionEdge = null;
            _texture = null;
        }

        private static void DestroyOwned(Object owned)
        {
            if (!owned) return;
            if (Application.isPlaying) Destroy(owned);
            else DestroyImmediate(owned);
        }

        private static Sprite MakeSprite(Texture2D texture, Rect rect, string name)
        {
            var sprite = Sprite.Create(texture, rect, Vector2.one * .5f, 100f, 0,
                SpriteMeshType.FullRect, new Vector4(16f, 16f, 16f, 16f));
            sprite.name = name;
            sprite.hideFlags = HideFlags.DontSave;
            return sprite;
        }
    }
}
