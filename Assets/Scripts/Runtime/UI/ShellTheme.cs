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
        internal static readonly Color32 Ink = new Color32(40, 38, 37, 255);
        internal static readonly Color32 Muted = new Color32(79, 74, 70, 255);
        internal static readonly Color32 Scrim = new Color32(33, 31, 30, 134);
        internal static readonly Color32 Cream = new Color32(250, 243, 224, 255);
        internal static readonly Color32 Amber = new Color32(255, 180, 18, 255);
        internal static readonly Color32 Ochre = new Color32(126, 67, 14, 255);
        internal static readonly Color32 HeroMeta = new Color32(255, 221, 149, 255);
        internal static readonly Color32 Online = new Color32(39, 114, 75, 255);
        private static readonly Color32 PressedPaper = new Color32(242, 208, 159, 255);
        private static readonly Dictionary<string, Sprite> Sprites = new();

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
                if (!texture) return;
                var border = tab ? new Vector4(26, selected ? 24 : 18, 26, 26)
                    : selected ? new Vector4(28, 38, 34, 28) : new Vector4(28, 36, 32, 28);
                sprite = Sprite.Create(texture, new Rect(0, 0, texture.width, texture.height),
                    Vector2.one * .5f, 100, 0, SpriteMeshType.FullRect, border);
                sprite.name = file;
                Sprites[file] = sprite;
            }
            var image = button.GetComponent<Image>();
            if (image)
            {
                image.enabled = true;
                image.sprite = sprite;
                image.type = Image.Type.Sliced;
                image.color = Color.white;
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
                // Skin preview cards own their pointer feedback; folder tabs opt in via SetButton.
                if (control is Button && control.transition == Selectable.Transition.None &&
                    !control.GetComponent<MenuButtonHighlight>()) continue;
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
            colors.fadeDuration = 0.12f;
            control.targetGraphic = graphic;
            control.colors = colors;
            control.transition = Selectable.Transition.ColorTint;
        }
    }
}
