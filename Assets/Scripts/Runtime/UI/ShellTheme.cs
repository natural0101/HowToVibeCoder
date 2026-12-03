using System;
using HowToVibeCoder.Core;
using UnityEngine;
using UnityEngine.UI;

namespace HowToVibeCoder.UI
{
    /// <summary>The tower's quiet enamel-and-brass menu surface. Gameplay HUD is deliberately excluded.</summary>
    public static class ShellTheme
    {
        public static readonly Color32 Ink = new Color32(27, 24, 25, 255);
        public static readonly Color32 Surface = new Color32(37, 30, 32, 250);
        public static readonly Color32 Raised = new Color32(54, 43, 45, 255);
        public static readonly Color32 Brass = new Color32(190, 163, 111, 255);
        public static readonly Color32 Ivory = new Color32(241, 232, 214, 255);
        public static readonly Color32 Muted = new Color32(182, 170, 150, 255);
        private static Sprite _surfaceSprite;

        // A four-pixel clipped corner and one-pixel metal rim. No paper, noise or baked drop shadow.
        public static Sprite SurfaceSprite
        {
            get
            {
                if (_surfaceSprite) return _surfaceSprite;
                const int size = 32;
                var texture = new Texture2D(size, size, TextureFormat.RGBA32, false)
                { name = "ShellEnamel", filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.DontSave };
                var pixels = new Color32[size * size];
                for (int y = 0; y < size; y++)
                    for (int x = 0; x < size; x++)
                    {
                        int corner = Mathf.Min(x, size - 1 - x) + Mathf.Min(y, size - 1 - y);
                        bool inside = corner >= 3;
                        bool rim = x == 0 || y == 0 || x == size - 1 || y == size - 1 || corner == 3;
                        pixels[y * size + x] = !inside ? new Color32(0, 0, 0, 0)
                            : rim ? new Color32(255, 255, 255, 150) : new Color32(255, 255, 255, 255);
                    }
                texture.SetPixels32(pixels);
                texture.Apply(false, true);
                _surfaceSprite = Sprite.Create(texture, new Rect(0, 0, size, size), Vector2.one * .5f,
                    100, 0, SpriteMeshType.FullRect, new Vector4(6, 6, 6, 6));
                _surfaceSprite.name = "ShellEnamel";
                _surfaceSprite.hideFlags = HideFlags.DontSave;
                return _surfaceSprite;
            }
        }

        private static bool IsSwatch(string name) => name == "Swatch" || name == "RarityStripe"
            || name.StartsWith("Skin_", StringComparison.Ordinal) || name.StartsWith("Outfit_", StringComparison.Ordinal);

        public static void Apply(GameObject panel, Font font)
        {
            if (!panel) return;
            bool main = panel.name == "Screen_MainMenu";
            foreach (var rect in panel.GetComponentsInChildren<RectTransform>(true))
            {
                if (rect.name.IndexOf("Tape", StringComparison.OrdinalIgnoreCase) >= 0)
                { rect.gameObject.SetActive(false); continue; }
                rect.localRotation = Quaternion.identity;
                if (rect.GetComponent<MenuButtonHighlight>()) rect.localScale = Vector3.one;
            }
            foreach (var text in panel.GetComponentsInChildren<Text>(true))
            {
                if (font && LocalizationDB.CurrentLanguage != LocalizationDB.LangZh && !ContainsCjk(text.text)) text.font = font;
                foreach (var shadow in text.GetComponents<Shadow>()) shadow.enabled = false;
                text.color = text.name.IndexOf("Tip", StringComparison.OrdinalIgnoreCase) >= 0 ? Muted : Ivory;
                if (text.name == "Label" && text.alignment == TextAnchor.MiddleLeft && text.transform.parent.TryGetComponent<Button>(out var textButton))
                {
                    var buttonRect = textButton.GetComponent<RectTransform>();
                    bool centered = text.rectTransform.anchorMin.x > .25f;
                    if (centered)
                    {
                        text.alignment = TextAnchor.MiddleCenter;
                        text.rectTransform.pivot = Vector2.one * .5f;
                    }
                    text.rectTransform.anchoredPosition = new Vector2(centered ? 0f : 24f, 0f);
                    text.rectTransform.sizeDelta = new Vector2(buttonRect.sizeDelta.x - 48f, buttonRect.sizeDelta.y - 12f);
                }
            }
            foreach (var image in panel.GetComponentsInChildren<Image>(true))
            {
                if (image.gameObject == panel || image.color.a < .01f) continue;
                string name = image.name;
                // Appearance colors are product data, not shell decoration.
                if (IsSwatch(name)) continue;
                if (name.StartsWith("SkinRing_", StringComparison.Ordinal) || name.StartsWith("OutfitRing_", StringComparison.Ordinal))
                { image.color = Brass; continue; }
                if (name.IndexOf("Tape", StringComparison.OrdinalIgnoreCase) >= 0) continue;
                if (name.IndexOf("Icon", StringComparison.OrdinalIgnoreCase) >= 0 || name == "StatusDot")
                {
                    image.enabled = false;
                    if (name.IndexOf("Close", StringComparison.OrdinalIgnoreCase) >= 0)
                        MakeCloseLabel(image.transform.parent, font);
                    continue;
                }
                foreach (var outline in image.GetComponents<Outline>()) outline.enabled = false;
                foreach (var shadow in image.GetComponents<Shadow>()) shadow.enabled = false;
                image.sprite = SurfaceSprite;
                image.type = Image.Type.Sliced;
                image.pixelsPerUnitMultiplier = 1f;
                image.color = Surface;
                if (name.IndexOf("Kraft", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    name.IndexOf("Pill", StringComparison.OrdinalIgnoreCase) >= 0 || name == "FloorStickerTag")
                    image.color = Color.clear;
                if (name == "Track") image.color = Raised;
                if (name == "Fill" || name == "Thumb" || name == "Handle") image.color = Brass;
                if (name.StartsWith("Bind_", StringComparison.Ordinal)) image.color = Color.clear;
            }
            foreach (var button in panel.GetComponentsInChildren<Button>(true))
            {
                if (IsSwatch(button.name)) continue;
                bool primary = button.name == "Btn_Play" || button.name == "Btn_Resume" || button.name == "Btn_SettingsDone"
                    || button.name == "BtnDone" || button.name == "Btn_PickSolo";
                SetButton(button, primary, main && !primary && !button.name.StartsWith("LangSticker_", StringComparison.Ordinal));
            }
        }

        public static void SetButton(Button button, bool selected, bool frameless = false)
        {
            if (!button) return;
            var image = button.GetComponent<Image>();
            Color background = selected ? Brass : frameless ? Color.clear : Raised;
            Color foreground = selected ? Ink : Ivory;
            if (image)
            {
                image.enabled = true;
                image.sprite = SurfaceSprite;
                image.type = Image.Type.Sliced;
                image.color = background;
            }
            foreach (var text in button.GetComponentsInChildren<Text>(true)) text.color = foreground;
            var highlight = button.GetComponent<MenuButtonHighlight>() ?? button.gameObject.AddComponent<MenuButtonHighlight>();
            highlight.ConfigureCalm(background, foreground);
        }

        private static bool ContainsCjk(string value)
        {
            if (string.IsNullOrEmpty(value)) return false;
            foreach (char character in value) if (character >= '\u2e80' && character <= '\u9fff') return true;
            return false;
        }

        private static void MakeCloseLabel(Transform parent, Font font)
        {
            if (!parent || parent.Find("CloseLabel")) return;
            var label = new GameObject("CloseLabel").AddComponent<Text>();
            label.transform.SetParent(parent, false);
            label.font = font;
            label.text = "×";
            label.fontSize = 30;
            label.color = Ivory;
            label.alignment = TextAnchor.MiddleCenter;
            label.raycastTarget = false;
            label.rectTransform.anchorMin = Vector2.zero;
            label.rectTransform.anchorMax = Vector2.one;
            label.rectTransform.offsetMin = label.rectTransform.offsetMax = Vector2.zero;
        }
    }
}
