using UnityEngine;
using UnityEngine.UI;

namespace HowToVibeCoder.UI
{
    /// <summary>
    /// Die-cut paper, enamel and inset terminals for the shop and the two cabinet games.
    /// The original Image keeps its tint, raycast bounds, masks and selection animation.
    /// </summary>
    internal sealed class TicketEdge : BaseMeshEffect
    {
        private Color _edge;
        private float _radius;
        private float _stroke;
        private bool _pin;
        private const int Steps = 6;
        private const int Count = 4 * (Steps + 1);

        internal static void Cut(GameObject target, Color edge, float radius = 14f, float stroke = 2f, bool pin = false)
        {
            var trim = target.AddComponent<TicketEdge>();
            trim._edge = edge;
            trim._radius = radius;
            trim._stroke = stroke;
            trim._pin = pin;
        }

        public override void ModifyMesh(VertexHelper mesh)
        {
            if (!IsActive() || _radius <= 0f || mesh.currentVertCount != 4) return;
            Rect r = graphic.GetPixelAdjustedRect();
            float radius = Mathf.Min(_radius, Mathf.Min(r.width, r.height) * 0.5f);
            if (radius < 2f) return;
            Color face = graphic.color;
            // A queued graphic can rebuild after the root HUD canvas was
            // disabled. Unity also uses local units for its rect in that case.
            Canvas surface = graphic.canvas;
            float scale = surface ? surface.scaleFactor : 1f;
            float aa = Mathf.Clamp(1f / Mathf.Max(0.25f, scale), 0.7f, 2f);
            var zero = _edge;
            zero.a = 0f;
            mesh.Clear();
            Loop(mesh, r, radius, -_stroke - aa * 0.5f, zero, zero);
            Loop(mesh, r, radius, -_stroke + aa * 0.5f, _edge, _edge);
            Loop(mesh, r, radius, -aa * 0.45f, _edge, _edge);
            if (_pin)
            {
                // A spun brass shoulder and a recessed, independently lit key cap.
                Loop(mesh, r, radius, 0.7f, new Color32(255, 227, 155, 255), new Color32(151, 92, 48, 255));
                Loop(mesh, r, radius, 3.2f, new Color32(200, 136, 58, 255), new Color32(255, 207, 107, 255));
                Loop(mesh, r, radius, 4.4f, _edge, _edge);
            }
            float lip = _pin ? 5.5f : aa * 0.5f;
            Color light = Color.Lerp(face, Color.white, _pin ? 0.25f : 0.12f);
            Color shade = Color.Lerp(face, Color.black, _pin ? 0.29f : 0.15f);
            light.a = shade.a = face.a;
            Loop(mesh, r, radius, lip, light, shade);
            Loop(mesh, r, radius, lip + 1.8f, face, face);
            int center = mesh.currentVertCount;
            mesh.AddVert(r.center, face, Vector2.zero);
            int first = center - Count;
            for (int j = 0; j < Count; ++j)
                mesh.AddTriangle(center, first + (j + 1) % Count, first + j);
        }

        private static void Loop(VertexHelper mesh, Rect r, float radius, float inset, Color top, Color bottom)
        {
            int start = mesh.currentVertCount;
            for (int k = 0; k < 4; ++k)
            {
                var origin = new Vector2(k < 2 ? r.xMax - radius : r.xMin + radius,
                    k == 1 || k == 2 ? r.yMax - radius : r.yMin + radius);
                for (int step = 0; step <= Steps; ++step)
                {
                    float angle = (k - 1 + (float)step / Steps) * Mathf.PI * 0.5f;
                    var normal = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
                    Color tone = Color.Lerp(bottom, top, 0.5f + normal.y * 0.45f - normal.x * 0.18f);
                    mesh.AddVert(origin + normal * (radius - inset), tone, Vector2.zero);
                }
            }
            if (start == 0) return;
            for (int j = 0; j < Count; ++j)
            {
                int a = start + j, b = start + (j + 1) % Count;
                mesh.AddTriangle(a - Count, a, b);
                mesh.AddTriangle(a - Count, b, b - Count);
            }
        }
    }
}
