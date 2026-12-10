using System;
using System.Collections.Generic;
using HowToVibeCoder.Core;
using UnityEngine;
using UnityEngine.UI;

namespace HowToVibeCoder.UI
{
    /// <summary>Cardstock colors and selection states shared by the shell and onboarding chat.</summary>
    public static class ShellTheme
    {
        public static readonly Color32 Brass = new Color32(190, 163, 111, 255);
        internal static readonly Color32 Ink = new Color32(20, 17, 15, 255);
        internal static readonly Color32 Muted = new Color32(64, 54, 46, 255);
        internal static readonly Color32 Scrim = new Color32(33, 31, 30, 134);
        internal static readonly Color32 Cream = new Color32(250, 243, 224, 255);
        internal static readonly Color32 Amber = new Color32(255, 180, 18, 255);
        internal static readonly Color32 Ochre = new Color32(126, 67, 14, 255);
        internal static readonly Color32 HeroMeta = new Color32(255, 221, 149, 255);
        internal static readonly Color32 Online = new Color32(39, 114, 75, 255);
        private static readonly Color32 PressedPaper = new Color32(242, 208, 159, 255);
        private static readonly Color32 DisabledPaper = new Color32(212, 208, 198, 255);
        private static readonly Dictionary<string, Sprite> Sprites = new();

        internal static Color32 PaperColor(string spriteFile, bool hasSprite)
        {
            // The authored faces are opaque. Preserve their ink/background polarity without the texture too.
            if (spriteFile == "indie_btn_crimson.png")
                return hasSprite ? new Color32(238, 238, 238, 255) : new Color32(209, 49, 52, 255);
            if (spriteFile == "indie_slider_fill.png")
                return hasSprite ? new Color32(177, 164, 149, 255) : new Color32(169, 72, 14, 255);
            if (hasSprite) return Color.white;

            switch (spriteFile)
            {
                case "indie_btn_amber.png": return Amber;
                case "indie_btn_green.png": return new Color32(46, 200, 104, 255);
                case "indie_btn_ink.png": return new Color32(28, 23, 20, 255);
                case "indie_btn_cream.png": return new Color32(252, 246, 232, 255);
                case "indie_tab_inactive.png": return new Color32(218, 204, 174, 255);
                case "indie_section_kraft.png": return new Color32(233, 222, 196, 255);
                case "indie_slider_track.png": return new Color32(208, 194, 166, 255);
                case "indie_keycap.png":
                case "indie_well_cream.png": return new Color32(255, 253, 245, 255);
                default: return Cream;
            }
        }

        public static void Apply(GameObject panel, Font font)
        {
            if (!panel) return;
            // Builders author the paper, coloured stickers, type and functional icons.
            // Never flatten that artwork with a second skin.
            foreach (var image in panel.GetComponentsInChildren<Image>(true))
                if (image.name == "StatusDot" ||
                    (image.sprite && image.sprite.texture && image.sprite.texture.name == "indie_icon_dot_green"))
                    image.enabled = false;
        }

        public static void SetButton(Button button, bool selected, bool frameless = false)
        {
            if (!button) return;
            bool tab = button.name.StartsWith("FolderTab_", StringComparison.Ordinal)
                || button.name.StartsWith("WardrobeTab_", StringComparison.Ordinal);
            string file = tab ? selected ? "indie_tab_active.png" : "indie_tab_inactive.png"
                : selected ? "indie_btn_amber.png" : "indie_btn_cream.png";
            if (!Sprites.TryGetValue(file, out var sprite) || !sprite)
            {
                var texture = RuntimeModelLoader.LoadTextureFromDiskOrResources("UI", file);
                if (texture)
                {
                    var border = tab ? new Vector4(26, selected ? 24 : 18, 26, 26)
                        : selected ? new Vector4(28, 38, 34, 28) : new Vector4(28, 36, 32, 28);
                    sprite = Sprite.Create(texture, new Rect(0, 0, texture.width, texture.height),
                        Vector2.one * .5f, 100, 0, SpriteMeshType.FullRect, border);
                    sprite.name = file;
                    Sprites[file] = sprite;
                }
            }
            var image = button.GetComponent<Image>();
            if (image)
            {
                image.enabled = true;
                image.sprite = sprite;
                image.type = sprite ? Image.Type.Sliced : Image.Type.Simple;
                image.color = PaperColor(file, sprite != null);
            }
            foreach (var text in button.GetComponentsInChildren<Text>(true))
                text.color = selected || !tab ? Ink : Muted;
            if (!tab && !button.GetComponent<MenuButtonHighlight>())
            {
                var highlight = button.gameObject.AddComponent<MenuButtonHighlight>();
                highlight.ConfigureIndieJuice(0f);
            }
            if ((tab || button.name.StartsWith("SkinWeaponPill_", StringComparison.Ordinal))
                && button.transition == Selectable.Transition.None)
                SetFocusTint(button);
        }

        public static void ConfigurePanelFocus(GameObject panel)
        {
            foreach (var control in panel.GetComponentsInChildren<Selectable>(true))
            {
                // Skin preview cards own their pointer feedback, but still need keyboard focus.
                if (control is Button && control.transition == Selectable.Transition.None &&
                    !control.GetComponent<MenuButtonHighlight>())
                {
                    MenuFocusOutline.Attach(control);
                    continue;
                }
                SetFocusTint(control);
            }
        }

        private static void SetFocusTint(Selectable control)
        {
            MenuFocusOutline.Attach(control);
            var graphic = control.targetGraphic ? control.targetGraphic : control.GetComponent<Graphic>();
            if (!graphic) return;
            var colors = control.colors;
            colors.highlightedColor = Cream;
            colors.selectedColor = Cream;
            colors.pressedColor = PressedPaper;
            // The default translucent grey lets the scene bleed through the disabled paper face.
            colors.disabledColor = DisabledPaper;
            colors.fadeDuration = 0.12f;
            control.targetGraphic = graphic;
            control.colors = colors;
            control.transition = Selectable.Transition.ColorTint;
        }
    }
}
