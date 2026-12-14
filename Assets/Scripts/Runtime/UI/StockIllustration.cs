using HowToVibeCoder.Core;
using UnityEngine;
using UnityEngine.UI;

namespace HowToVibeCoder.UI
{
    /// <summary>Catalogue plates, drawn at the actual UI scale rather than enlarged menu glyphs.</summary>
    internal sealed class StockIllustration : MaskableGraphic
    {
        private Sidegrade _item;
        private VertexHelper _mesh;
        private Vector2 _center, _across, _down;
        private float _feather;

        internal static bool Supports(Sidegrade item) => item == Sidegrade.Pager ||
            item == Sidegrade.PortableCo2 || item == Sidegrade.CarryHarness;

        internal static RectTransform Create(GameObject host, Sidegrade item)
        {
            var art = host.AddComponent<StockIllustration>();
            art._item = item;
            art.raycastTarget = false;
            return art.rectTransform;
        }

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            Rect bounds = GetPixelAdjustedRect();
            float unit = Mathf.Min(bounds.width, bounds.height) / 200f;
            if (unit <= 0f) return;
            _mesh = mesh;
            _center = bounds.center;
            _feather = Mathf.Clamp(0.9f / (unit * canvas.scaleFactor), 0.6f, 4f);
            float angle = (_item == Sidegrade.Pager ? -16f :
                _item == Sidegrade.PortableCo2 ? 18f : 29f) * Mathf.Deg2Rad;
            _across = unit * new Vector2(Mathf.Cos(angle), -Mathf.Sin(angle));
            _down = new Vector2(_across.y, -_across.x);
            switch (_item)
            {
                case Sidegrade.Pager: Pager(); break;
                case Sidegrade.PortableCo2: Flask(); break;
                case Sidegrade.CarryHarness: Harness(); break;
            }
            _mesh = null;
        }

        private const int Ink = 0x261E1F, Brass = 0xB0793D, Gold = 0xF5D589, Steel = 0xB8C0B9;

        private void Pager()
        {
            // Belt clip, two side keys, stepped graphite housing.
            Plate(100, 53, 83, 25, 9, Ink);
            Plate(98, 53, 75, 20, 6, 0x858580, 0x413C3A);
            Plate(45, 54, 29, 15, 5, Ink);
            Plate(44, 54, 23, 12, 4, 0xFCAD62, 0xB8442D);
            Plate(166, 54, 22, 14, 4, Ink);
            Plate(103, 106, 163, 106, 21, Ink);
            Plate(100, 101, 164, 104, 20, 0x5E6066, 0x28272D);
            Plate(99, 99, 158, 97, 17, 0x989695, 0x4C4846);
            Plate(99, 100, 154, 95, 16, 0x54545A, 0x242127);
            Plate(99, 87, 136, 55, 11, 0x6C6664);
            Plate(99, 85, 136, 55, 11, 0x161820);
            Plate(99, 85, 123, 42, 5, 0x729679, 0xC6D28C);
            Plate(99, 68, 116, 4, 1, 0x89B898);
            // Envelope, two message lines and reception bars on the LCD.
            const int lcd = 0x26433B;
            Plate(70, 85, 40, 25, 2, lcd);
            Plate(70, 85, 34, 19, 1, 0xB5C486);
            Stroke(53, 76, 70, 88, 3.5f, lcd);
            Stroke(70, 88, 87, 76, 3.5f, lcd);
            Plate(110, 82, 25, 4, 1, lcd);
            Plate(106, 91, 17, 4, 1, lcd);
            for (int j = 0; j < 3; j++) Plate(131 + j * 7, 93 - j * 3, 5, 7 + j * 6, 1, lcd);
            Plate(62, 127, 54, 22, 10, Ink);
            Plate(61, 126, 46, 16, 8, 0xFFCE8D, 0xD4622C);
            Plate(133, 127, 61, 22, 10, Ink);
            for (int j = 0; j < 2; j++)
            {
                float x = 119 + j * 27;
                Plate(x, 126, 24, 15, 7, Steel, 0x727574);
                Stroke(x - 4, 124 + j * 4, x, 128 - j * 4, 2.6f, Ink);
                Stroke(x, 128 - j * 4, x + 4, 124 + j * 4, 2.6f, Ink);
            }
        }

        private void Flask()
        {
            // Spun collar and pressure dial, enamel shell with a fluted protective boot.
            Plate(100, 49, 35, 40, 6, Ink);
            Plate(99, 49, 27, 38, 4, Gold, Brass);
            Plate(84, 37, 56, 14, 3, Ink);
            Plate(85, 37, 51, 9, 2, Gold, Brass);
            Plate(100, 27, 56, 16, 6, Ink);
            Plate(100, 26, 51, 11, 4, 0xFA9969, 0xC1452C);
            Plate(124, 44, 36, 36, 18, Ink);
            Plate(124, 44, 31, 31, 15, Gold, Brass);
            Plate(124, 44, 24, 24, 12, 0xF7E8C9);
            Stroke(122, 46, 130, 38, 3, 0x9E3C27);
            Plate(100, 118, 85, 130, 27, Ink);
            Plate(100, 117, 79, 125, 25, 0x2F8691, 0x12475A);
            Plate(94, 115, 66, 117, 23, 0x68BFC4, 0x28738D);
            Plate(78, 111, 12, 93, 6, 0xC6F0D8, 0x5599AC);
            Plate(100, 122, 81, 57, 6, Ink);
            Plate(100, 121, 81, 52, 4, 0x244254, 0x142A39);
            Plate(100, 96, 80, 5, 2, Gold, Brass);
            Plate(100, 146, 80, 5, 2, Brass, Gold);
            const int ice = 0xD3FAF5;
            for (int j = 0; j < 6; j++)
            {
                float a = j * Mathf.PI / 3f;
                Vector2 v = new Vector2(Mathf.Sin(a), Mathf.Cos(a));
                var p = new Vector2(100, 121);
                var end = p + v * 20f;
                Stroke(p.x, p.y, end.x, end.y, 3.5f, ice);
                for (int side = -1; side <= 1; side += 2)
                {
                    var fork = p + v * 16f + new Vector2(-v.y, v.x) * (side * 5f);
                    Stroke(p.x + v.x * 11f, p.y + v.y * 11f, fork.x, fork.y, 2.5f, ice);
                }
            }
            Plate(100, 175, 83, 22, 9, Ink);
            Plate(98, 173, 74, 13, 5, 0x64666A, 0x32353B);
            Plate(100, 58, 45, 10, 4, Ink);
            Plate(99, 57, 40, 5, 2, Steel);
        }

        private void Harness()
        {
            // A continuous webbing loop with a padded shoulder, keeper and sliding buckle.
            Webbing(15f, Ink, Ink);
            Webbing(12f, 0x7F5341, 0xB77845);
            Webbing(9f, 0x5E3E33, 0x7B492F);
            Plate(58, 90, 54, 105, 19, Ink);
            Plate(57, 89, 49, 100, 17, 0xAD663C, 0x623721);
            Plate(56, 88, 42, 94, 14, Gold, 0xC78148);
            Plate(56, 88, 39, 90, 13, 0x9E5331, 0x6E371E);
            Plate(56, 89, 30, 82, 10, 0xBE7842, 0x8B4626);
            Plate(55, 87, 21, 76, 8, 0xA45B32, 0x763C22);
            Plate(142, 113, 41, 52, 7, Ink);
            Plate(142, 112, 37, 47, 5, Gold, Brass);
            Plate(142, 111, 28, 35, 3, 0x432919);
            Plate(142, 108, 23, 28, 2, 0x946041, 0x5B3426);
            Plate(142, 111, 34, 8, 3, 0xFFE7AA, Brass);
            Plate(142, 78, 35, 15, 5, Ink);
            Plate(141, 77, 29, 10, 4, 0xB98456, 0x754533);
            Plate(142, 144, 33, 10, 3, Ink);
            Plate(142, 143, 28, 6, 2, Steel, Brass);
        }

        private void Webbing(float half, int shadow, int highlight)
        {
            int start = _mesh.currentVertCount;
            const int steps = 20;
            const int count = 2 * (steps + 1);
            for (int i = 0; i < count; ++i)
            {
                bool lower = i <= steps;
                float angle = (i - (lower ? 0 : 1)) * Mathf.PI / steps;
                Vector2 normal = _across * Mathf.Cos(angle) + _down * Mathf.Sin(angle);
                Vector2 focus = _center + (lower ? 36f : -36f) * _down;
                Color32 tone = Color32.Lerp(Paint(shadow), Paint(highlight), 0.5f - Mathf.Sin(angle) * 0.5f);
                var fade = tone;
                fade.a = 0;
                _mesh.AddVert(focus + normal * (42f - half - _feather), fade, Vector2.zero);
                _mesh.AddVert(focus + normal * (42f - half), tone, Vector2.zero);
                _mesh.AddVert(focus + normal * (42f + half), tone, Vector2.zero);
                _mesh.AddVert(focus + normal * (42f + half + _feather), fade, Vector2.zero);
            }
            for (int i = 0; i < count; ++i)
                for (int rail = 0; rail < 3; rail++)
                {
                    int j = start + i * 4 + rail, next = start + (i + 1) % count * 4 + rail;
                    _mesh.AddTriangle(j, j + 1, next + 1);
                    _mesh.AddTriangle(j, next + 1, next);
                }
        }

        private void Stroke(float x, float y, float x2, float y2, float width, int tone)
        {
            Vector2 v = new Vector2(x2 - x, y2 - y);
            Plate((x + x2) * 0.5f, (y + y2) * 0.5f, v.magnitude + width, width,
                width * 0.5f, tone, -1, Mathf.Atan2(v.y, v.x));
        }

        private static Color32 Paint(int color) =>
            new Color32((byte)(color >> 16), (byte)(color >> 8), (byte)color, 255);

        // Coordinates in a 200-unit plate. A single feather strip follows the silhouette.
        private void Plate(float x, float y, float w, float h, float radius, int light, int shade = -1, float tilt = 0f)
        {
            var a = Paint(light);
            var b = shade < 0 ? a : Paint(shade);
            Vector2 mid = _center + (x - 100f) * _across + (y - 100f) * _down;
            Vector2 right = Mathf.Cos(tilt) * _across + Mathf.Sin(tilt) * _down;
            Vector2 down = new Vector2(right.y, -right.x);
            int first = _mesh.currentVertCount;
            _mesh.AddVert(mid, Color32.Lerp(a, b, 0.5f), Vector2.zero);
            int steps = radius < 3f ? 2 : 5;
            int count = 4 * (steps + 1);
            float aa = Mathf.Min(_feather, radius * 1.4f);
            for (int k = 0; k < 4; k++)
            {
                float cx = (w * 0.5f - radius) * (k < 2 ? 1f : -1f);
                float cy = (h * 0.5f - radius) * (k == 1 || k == 2 ? 1f : -1f);
                for (int s = 0; s <= steps; s++)
                {
                    float t = (k - 1 + (float)s / steps) * Mathf.PI * 0.5f;
                    Vector2 normal = right * Mathf.Cos(t) + down * Mathf.Sin(t);
                    Vector2 edge = mid + right * cx + down * cy + normal * radius;
                    Color32 tint = Color32.Lerp(a, b, 0.5f + (cy + radius * Mathf.Sin(t)) / h);
                    _mesh.AddVert(edge - normal * (aa * 0.35f), tint, Vector2.zero);
                    tint.a = 0;
                    _mesh.AddVert(edge + normal * (aa * 0.65f), tint, Vector2.zero);
                }
            }
            for (int i = 0; i < count; ++i)
            {
                int j = first + 1 + i * 2, next = first + 1 + (i + 1) % count * 2;
                _mesh.AddTriangle(first, j, next);
                _mesh.AddTriangle(j, j + 1, next + 1);
                _mesh.AddTriangle(j, next + 1, next);
            }
        }
    }
}
