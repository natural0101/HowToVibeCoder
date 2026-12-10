using UnityEngine;
using UnityEngine.UI;

namespace HowToVibeCoder.UI
{
    /// <summary>Shared nine-slice styling; weapon slot frames also ease between selection states.</summary>
    internal sealed class HotbarDockVisuals : BaseMeshEffect
    {
        internal static readonly Color32 DockColor = new Color32(16, 19, 23, 198);
        internal static readonly Color32 IdleSlotColor = new Color32(235, 241, 248, 7);
        internal static readonly Color32 SelectedSlotColor = new Color32(234, 196, 128, 27);
        internal static readonly Color32 SelectionColor = new Color32(234, 196, 128, 210);
        internal static readonly Color32 NumberColor = new Color32(225, 230, 238, 240);
        internal static readonly Color32 EmptyNumberColor = new Color32(210, 217, 226, 240);
        internal static readonly Color32 SelectedNumberColor = new Color32(234, 196, 128, 255);

        private float _frameOpacity;

        internal static void Style(UnityEngine.UI.Image image, bool edge = false)
        {
            if (image == null) return;
            var canvas = image.GetComponentInParent<Canvas>(true);
            var owner = canvas ? canvas.gameObject : image.gameObject;
            if (!owner.TryGetComponent<HotbarDockAtlas>(out var atlas))
                atlas = owner.AddComponent<HotbarDockAtlas>();
            image.sprite = atlas.GetSprite(edge);
            image.type = UnityEngine.UI.Image.Type.Sliced;
            image.fillCenter = !edge;
            image.pixelsPerUnitMultiplier = 1f;
            image.raycastTarget = false;
            if (!edge && image.name == "WeaponDock")
                HowToVibeCoder.Core.CampaignHud.StyleObjectiveText(image.transform.parent);
            if (edge && image.name == "Frame" && image.transform.parent != null
                && image.transform.parent.name.StartsWith("WeaponSlot", System.StringComparison.Ordinal)
                && !image.TryGetComponent<HotbarDockVisuals>(out _))
                image.gameObject.AddComponent<HotbarDockVisuals>();
        }

        protected override void OnEnable()
        {
            if (graphic != null)
                _frameOpacity = graphic.color.a;
            base.OnEnable();
        }

        private void LateUpdate()
        {
            if (!Application.isPlaying || graphic == null) return;
            // The HUD owns Image.color. Only ease the rendered rim, never overwrite its target.
            float target = graphic.color.a;
            if (_frameOpacity == target) return;
            _frameOpacity = Mathf.MoveTowards(_frameOpacity, target, Time.unscaledDeltaTime * 8f);
            graphic.SetVerticesDirty();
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
        private Texture2D _texture;

        internal Sprite GetSprite(bool edge)
        {
            if (_fill && _edge) return edge ? _edge : _fill;
            ReleaseAtlas();
            const int size = 48;
            const float radius = 12f;
            _texture = new Texture2D(size, size * 2, TextureFormat.RGBA32, false)
            {
                name = "WeaponDockAtlas", filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.DontSave
            };
            var pixels = new Color32[size * size * 2];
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
                    pixels[y * size + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(fill * 255f));
                    pixels[(y + size) * size + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(rim * 255f));
                }
            _texture.SetPixels32(pixels);
            _texture.Apply(false, true);
            _fill = MakeSprite(_texture, new Rect(0, 0, size, size), "WeaponDockFill");
            _edge = MakeSprite(_texture, new Rect(0, size, size, size), "WeaponDockEdge");
            return edge ? _edge : _fill;
        }

        private void OnDestroy() => ReleaseAtlas();

        private void ReleaseAtlas()
        {
            DestroyOwned(_fill);
            DestroyOwned(_edge);
            DestroyOwned(_texture);
            _fill = _edge = null;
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
