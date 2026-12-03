using UnityEngine;

namespace HowToVibeCoder.UI
{
    /// <summary>Small shared nine-slice atlas for the weapon dock. Uses the standard uGUI material.</summary>
    internal static class HotbarDockVisuals
    {
        internal static readonly Color32 DockColor = new Color32(16, 19, 23, 198);
        internal static readonly Color32 IdleSlotColor = new Color32(235, 241, 248, 7);
        internal static readonly Color32 SelectedSlotColor = new Color32(235, 241, 248, 18);
        internal static readonly Color32 SelectionColor = new Color32(235, 241, 248, 164);
        internal static readonly Color32 NumberColor = new Color32(225, 230, 238, 240);
        internal static readonly Color32 EmptyNumberColor = new Color32(210, 217, 226, 240);
        internal static readonly Color32 SelectedNumberColor = new Color32(234, 196, 128, 255);

        private static Sprite _fill;
        private static Sprite _edge;

        internal static void Style(UnityEngine.UI.Image image, bool edge = false)
        {
            EnsureAtlas();
            image.sprite = edge ? _edge : _fill;
            image.type = UnityEngine.UI.Image.Type.Sliced;
            image.fillCenter = !edge;
            image.pixelsPerUnitMultiplier = 1f;
            image.raycastTarget = false;
        }

        private static void EnsureAtlas()
        {
            if (_fill && _edge) return;
            const int size = 48;
            const float radius = 12f;
            var texture = new Texture2D(size, size * 2, TextureFormat.RGBA32, false)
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
            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            _fill = MakeSprite(texture, new Rect(0, 0, size, size), "WeaponDockFill");
            _edge = MakeSprite(texture, new Rect(0, size, size, size), "WeaponDockEdge");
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
