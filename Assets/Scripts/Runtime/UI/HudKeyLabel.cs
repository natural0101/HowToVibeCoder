using System;
using System.Text.RegularExpressions;
using UnityEngine;
using UnityEngine.UI;

namespace HowToVibeCoder.UI
{
    // Keep input, offer identity, subtitle queues and translated copy in their original
    // form. Only the visible label knows about the inline key caps.
    internal sealed class HudKeyLabel : Text
    {
        private const string Gold = "<color=#FFD168>";
        private const string Ink = "<color=#402B22>";
        private const string Key = @"(?<key>[0-9EFGHJKNPQRVX]|ЛКМ|LMB|左键|Esc|Tab|Enter|Space|Пробел|空格|Shift)";
        private static readonly Regex Command = new Regex(
            @"\[" + Key + @"\]|【" + Key + @"】|［" + Key + @"］|\((?<key>[EGHQ])\)|（(?<key>[EGHQ])）" +
            // Only the tracing overlay uses A/D. Single [A], [B], [D] are grades.
            @"|\[(?<key>A)\](?= \[D\])|(?<=\[A\] )\[(?<key>D)\]");
        private static readonly char[] Starts = { '[', '【', '［', '(', '（' };

        private const string PaperCap = "  " + Ink + "$1</color>  ";
        private const string GoldCap = "  " + Gold + "$1</color>  ";

        private bool _onPaper;
        private string _source;
        private KeyRim _rim;

        internal static Text Add(GameObject obj, Color foreground)
        {
            // Dynamic labels start blank, so opt in by their role.
            bool hint = obj.name is "ObjTitle" or "HudBanner" or "HudPromptText" or "CampaignBossHint" or
                "VoiceLabel" or "DownedTitle" or "StatusLbl" or "Action" or "Hint" or "Instruction" or
                "Statement" or "Tip" or "SlotTerms" or "SolderStatus" or "Copy" or "Entry" or "How";
            if (!hint && obj.name != "Label" && obj.name != "Next" && obj.name != "Replay" && obj.name != "Feedback")
                return obj.AddComponent<Text>();
            for (var node = obj.transform.parent; node; node = node.parent)
            {
                if (node.name != "Screen_Dispatch" && !(hint && node.name is "Screen_Playing" or
                    "Screen_Soldering" or "Screen_SlotMachine")) continue;
                var label = obj.AddComponent<HudKeyLabel>();
                label._onPaper = foreground.grayscale < .46f;
                return label;
            }
            return obj.AddComponent<Text>();
        }

        internal static string Mark(string value, bool paper = false)
        {
            if (string.IsNullOrEmpty(value) || value.IndexOfAny(Starts) < 0) return value;
            return Command.Replace(value, paper ? PaperCap : GoldCap);
        }

        public override string text
        {
            get => base.text;
            set
            {
                if (_source == value) return;
                _source = value;
                string display = Mark(value, _onPaper);
                bool hasKey = display != null && display.IndexOf(_onPaper ? Ink : Gold, StringComparison.Ordinal) >= 0;
                if (hasKey && !_rim)
                {
                    _rim = new GameObject("KeyEdges", typeof(RectTransform)).AddComponent<KeyRim>();
                    _rim.Bind(this, _onPaper ? new Color32(64, 43, 34, 255) : new Color32(255, 209, 104, 255));
                }
                if (_rim) _rim.enabled = hasKey;
                base.text = display;
            }
        }

        public override void SetVerticesDirty()
        {
            base.SetVerticesDirty();
            if (_rim) _rim.SetVerticesDirty();
        }
    }

    // Follow the actual glyph quads after localization, wrapping and best fit. The rim
    // is a single untextured mesh, independent of atlas UVs, not an object per key.
    internal sealed class KeyRim : MaskableGraphic
    {
        private Text _label;
        private Color32 _marker;

        internal void Bind(Text label, Color32 marker)
        {
            _label = label;
            _marker = marker;
            raycastTarget = false;
            var t = rectTransform;
            t.SetParent(label.transform, false);
            t.anchorMin = Vector2.zero;
            t.anchorMax = Vector2.one;
            t.offsetMin = t.offsetMax = Vector2.zero;
        }

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            if (!_label || !_label.font || !_label.enabled) return;
            var gen = _label.cachedTextGenerator;
            gen.Populate(_label.text, _label.GetGenerationSettings(_label.rectTransform.rect.size));
            var vertices = gen.verts;
            if (vertices.Count < 4) return;
            float unit = 1f / _label.pixelsPerUnit;
            Vector2 origin = (Vector2)vertices[0].position * unit;
            Vector2 offset = _label.PixelAdjustPoint(origin) - origin - _label.rectTransform.rect.center;
            Rect word = default;
            for (int i = 0; i + 3 < vertices.Count; i += 4)
            {
                Color32 c = vertices[i].color;
                if (c.r != _marker.r || c.g != _marker.g || c.b != _marker.b)
                {
                    if (word.width > 0) Draw(mesh, word, unit);
                    word = default;
                    continue;
                }
                var a = (Vector2)vertices[i].position * unit + offset;
                var b = (Vector2)vertices[i + 2].position * unit + offset;
                if (a.x == b.x || a.y == b.y) continue;
                var lo = Vector2.Min(a, b);
                var hi = Vector2.Max(a, b);
                if (word.width > 0 && (lo.x < word.xMin || hi.y < word.yMin || lo.y > word.yMax))
                {
                    Draw(mesh, word, unit);
                    word = default;
                }
                if (word.width > 0)
                {
                    lo = Vector2.Min(lo, word.min);
                    hi = Vector2.Max(hi, word.max);
                }
                word = Rect.MinMaxRect(lo.x, lo.y, hi.x, hi.y);
            }
            if (word.width > 0) Draw(mesh, word, unit);
        }

        private void Draw(VertexHelper mesh, Rect glyph, float pixel)
        {
            float stroke = Mathf.Max(pixel, Mathf.Round(glyph.height * .086f / pixel) * pixel);
            float pad = Mathf.Max(2 * pixel, Mathf.Round(glyph.height * .21f / pixel) * pixel);
            float l = glyph.xMin - pad - stroke, r = glyph.xMax + pad + stroke;
            float b = glyph.yMin - pad - stroke, t = glyph.yMax + pad;
            Bar(mesh, l + stroke, t - stroke, r - stroke, t);
            Bar(mesh, l, b + stroke, l + stroke, t - stroke);
            Bar(mesh, r - stroke, b + stroke, r, t - stroke);
            Bar(mesh, l + stroke, b, r - stroke, b + 2 * stroke);
        }

        private void Bar(VertexHelper mesh, float l, float b, float r, float t)
        {
            int i = mesh.currentVertCount;
            mesh.AddVert(new Vector3(l, b), _marker, Vector2.zero);
            mesh.AddVert(new Vector3(l, t), _marker, Vector2.zero);
            mesh.AddVert(new Vector3(r, t), _marker, Vector2.zero);
            mesh.AddVert(new Vector3(r, b), _marker, Vector2.zero);
            mesh.AddTriangle(i, i + 1, i + 2);
            mesh.AddTriangle(i + 2, i + 3, i);
        }
    }
}
