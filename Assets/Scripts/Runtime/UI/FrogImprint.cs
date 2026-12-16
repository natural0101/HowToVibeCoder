using UnityEngine;
using UnityEngine.UI;

namespace HowToVibeCoder.UI
{
    // The clerk's three-toed print from the signed F1 report, enlarged on
    // the comparison glass. The toes alone can't distinguish a reflection.
    internal sealed class FrogImprint : MaskableGraphic
    {
        private bool _frame, _copy;

        internal static RectTransform Place(Transform parent, string name, float size,
            Vector2 at, Color ink, bool copy = false, bool frame = false)
        {
            var obj = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer));
            var rt = (RectTransform)obj.transform;
            rt.SetParent(parent, false);
            rt.anchorMin = rt.anchorMax = Vector2.up;
            rt.sizeDelta = new Vector2(size, size);
            rt.anchoredPosition = at;
            var mark = obj.AddComponent<FrogImprint>();
            mark.raycastTarget = false;
            mark._frame = frame;
            mark._copy = copy;
            mark.color = ink;
            return rt;
        }

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            float k = rectTransform.rect.width / 400f;
            void Vertex(float x, float y, Color tone) =>
                mesh.AddVert(new Vector2(k * x, k * y), tone, Vector2.zero);
            void Oval(float x, float y, float w, float h, float angle, Color tone, int steps = 52)
            {
                float c = Mathf.Cos(angle), s = Mathf.Sin(angle);
                int start = mesh.currentVertCount;
                Color clear = tone;
                clear.a = 0;
                Vertex(x, y, tone);
                for (int i = 0; i < steps; i++)
                {
                    float t = i * (2f * Mathf.PI / steps);
                    float u = Mathf.Cos(t), v = Mathf.Sin(t);
                    // Soft ridges and dry edges of the original ink. Mirror
                    // the pressure pattern so only the kernel gives it away.
                    Color edge = tone;
                    float a = w * u, b = h * v;
                    if (!_frame)
                    {
                        float radius = 1f + .019f * Mathf.Sin(13f * t) + .012f * Mathf.Cos(22f * t);
                        if (w > 50f) radius += .13f * Mathf.Sin(3f * t) - .018f * Mathf.Cos(6f * t);
                        a *= radius * (1f + .18f * v);
                        b *= radius;
                        edge.a *= .9f + .1f * Mathf.Sin(19f * t);
                        Color crease = tone;
                        float wave = Mathf.Cos(6f * t) + .5f * Mathf.Sin(9f * t);
                        if (wave > .55f) crease.a *= .55f;
                        float arc = .68f + .08f * Mathf.Sin(5f * t);
                        Vertex(x + (a * c - b * s) * (arc - .10f), y + (a * s + b * c) * (arc - .10f), tone);
                        Vertex(x + (a * c - b * s) * arc, y + (a * s + b * c) * arc, crease);
                        Vertex(x + (a * c - b * s) * (arc + .09f), y + (a * s + b * c) * (arc + .09f), tone);
                    }
                    float px = x + a * c - b * s;
                    float py = y + a * s + b * c;
                    Vertex(px, py, edge);
                    Vertex(px + (u * c - v * s) * 1.4f / k, py + (u * s + v * c) * 1.4f / k, clear);
                }
                int stride = _frame ? 2 : 5;
                for (int i = 0; i < steps; i++)
                {
                    int here = start + i * stride + 1, next = start + (i + 1) % steps * stride + 1;
                    mesh.AddTriangle(start, next, here);
                    for (int j = 0; j < stride - 1; ++j)
                    {
                        mesh.AddTriangle(here + j, next + j, here + j + 1);
                        mesh.AddTriangle(next + j, next + j + 1, here + j + 1);
                    }
                }
            }

            void Facet(Vector2 a, Vector2 b, Vector2 c, Color tone)
            {
                int start = mesh.currentVertCount;
                Vertex(a.x, a.y, tone);
                Vertex(b.x, b.y, tone);
                Vertex(c.x, c.y, tone);
                mesh.AddTriangle(start, start + 1, start + 2);
            }

            if (_frame)
            {
                Oval(0, -3, 195, 195, 0, new Color32(9, 28, 29, 255), 128);
                Oval(0, 0, 192, 192, 0, color, 128);
                Oval(0, 0, 188, 188, 0, new Color32(22, 43, 46, 255), 128);
                Oval(0, 0, 169, 169, 0, new Color32(142, 167, 146, 255), 128);
                Oval(0, 0, 166, 166, 0, new Color32(249, 242, 206, 255), 128);
                // One index per detent, the long one at twelve.
                for (int i = 0; i < 8; ++i)
                {
                    float angle = i * (Mathf.PI / 4f);
                    Vector2 radial = new(Mathf.Sin(angle), Mathf.Cos(angle));
                    Vector2 across = new(radial.y, -radial.x);
                    Facet(radial * 185 + across * 6, radial * (i == 0 ? 162 : 173),
                        radial * 185 - across * 6, color);
                }
                return;
            }

            Color ink = color;
            Color wash = ink;
            wash.a *= .48f;
            // Palm and three finger pads. The light transfer between them
            // leaves the gap on either side of the middle toe easy to read.
            Oval(0, -54, 72, 67, 0, ink, 80);
            Oval(0, 37, 10, 28, 0, wash);
            Oval(0, 103, 29, 34, 0, ink);
            for (int i = -1; i <= 1; i += 2)
            {
                Oval(i * 71, 8, 11, 20, -i * .84f, wash);
                Oval(i * 101, 52, 30, 35, -i * .72f, ink);
            }

            // A chipped buckwheat kernel caught between two toes. The
            // archive copy has the exact same nick, not just a similar paw.
            Color husk = _copy ? ink : new Color32(117, 57, 14, 255);
            Color cut = _copy ? wash : new Color32(238, 170, 68, 255);
            Color shell = _copy ? ink : new Color32(178, 98, 30, 255);
            Vector2 tip = new(46, 85), left = new(29, 52), baseTip = new(46, 33);
            Vector2 low = new(69, 48), nick = new(58, 54), high = new(66, 59), ridge = new(49, 49);
            Vector2 shoulder = new(56, 76), heel = new(62, 37), lip = new(32, 41);
            Facet(tip, shoulder, ridge, husk);
            Facet(shoulder, high, ridge, husk);
            Facet(high, nick, ridge, husk);
            Facet(nick, low, ridge, husk);
            Facet(low, heel, ridge, shell);
            Facet(heel, baseTip, ridge, shell);
            Facet(baseTip, lip, ridge, shell);
            Facet(lip, left, ridge, cut);
            Facet(left, tip, ridge, cut);
        }
    }
}
