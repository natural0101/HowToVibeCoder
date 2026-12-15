using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace HowToVibeCoder.Soul
{
    // One enamel pin for all local marks. No light, collider or extra
    // renderer per ping. A teammate's own outline remains distinguishable.
    internal sealed class PagerFrogPin
    {
        private readonly Transform _pivot;
        private readonly MeshRenderer _renderer;
        private readonly Mesh _mesh;
        private readonly Material _enamel;
        private readonly Color[] _inks, _closed;
        private readonly Vector3[] _points;
        private readonly float[] _eyelids;
        private readonly int _accent, _firstEye;
        private float _lastOpen = 1f;

        internal PagerFrogPin(GameObject host)
        {
            _pivot = host.transform;
            _renderer = host.AddComponent<MeshRenderer>();
            _renderer.shadowCastingMode = ShadowCastingMode.Off;
            _renderer.receiveShadows = false;
            _renderer.lightProbeUsage = LightProbeUsage.Off;
            _renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
            _renderer.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;
            var sprite = Shader.Find("Sprites/Default");
            _enamel = sprite != null && sprite.isSupported
                ? new Material(sprite) : new Material(Canvas.GetDefaultCanvasMaterial());
            _enamel.name = "Pager / Enamel";
            _enamel.mainTexture = Texture2D.whiteTexture;
            _renderer.sharedMaterial = _enamel;

            var vertices = new List<Vector3>(768);
            var inks = new List<Color>(768);
            var indices = new List<int>(2048);

            // Dimensions are hundredths of the pin's height. Stack opaque
            // faces in painter's order on one unlit, depth-tested surface.
            void Point(float x, float y, Color colour)
            {
                vertices.Add(new Vector3(x * .01f, y * .01f, -.06f));
                inks.Add(colour);
            }
            void Wedge(float tip, float shoulder, float halfWidth, Color colour)
            {
                int start = vertices.Count;
                Point(0f, tip, colour);
                Point(-halfWidth, shoulder, colour);
                Point(halfWidth, shoulder, colour);
                indices.Add(start);
                indices.Add(start + 1);
                indices.Add(start + 2);
            }
            void Oval(float x, float y, float rx, float ry, Color bottom, Color top, int count = 24)
            {
                int start = vertices.Count;
                Point(x, y, Color.Lerp(bottom, top, .5f));
                for (int i = 0; i < count; ++i)
                {
                    float a = -i * (Mathf.PI * 2f / count);
                    float v = Mathf.Sin(a);
                    Point(x + Mathf.Cos(a) * rx, y + v * ry, Color.Lerp(bottom, top, v * .5f + .5f));
                    indices.Add(start);
                    indices.Add(start + 1 + i);
                    indices.Add(start + 1 + (i + 1) % count);
                }
            }

            Color ink = Ink(0x171527), rim = Ink(0xFFF2C4), gold = Ink(0xE9A045);
            Color leaf = Ink(0x94E34E), pine = Ink(0x15854D), citron = Ink(0xCEFB77);
            Wedge(0, 47, 39, ink);
            _accent = vertices.Count;
            Wedge(6, 48, 34, gold);
            Wedge(17, 47, 23, ink);

            void Head(float r, Color low, Color high)
            {
                Oval(0, 55, 39 + r, 24 + r, low, high, 40);
                for (int side = -1; side <= 1; side += 2)
                    Oval(side * 21, 76, 17 + r, 17 + r, low, high);
            }
            Head(6, ink, ink);
            Head(3, gold, rim);
            Head(1, ink, ink);
            Head(-1, pine, leaf);
            Oval(0, 58, 37, 20, leaf, citron, 40);
            Oval(0, 53, 18, 9.5f, ink, ink, 32);
            Oval(0, 57, 21, 9, Ink(0xA7EB56), Ink(0xC0F36B), 32);
            for (int side = -1; side <= 1; side += 2)
                Oval(side * 25, 52, 5, 2.8f, Ink(0xEF8856), Ink(0xFFBB65), 14);

            _firstEye = vertices.Count;
            for (int side = -1; side <= 1; side += 2)
            {
                float x = side * 21;
                Oval(x, 76, 14f, 14f, ink, ink);
                Oval(x, 76, 11.6f, 11.7f, Ink(0xFFE5AB), Color.white);
                float iris = x - side * 2;
                Oval(iris, 74, 7.7f, 8.3f, Ink(0x483933), ink, 20);
                Oval(iris - 2.5f, 77, 3f, 3f, Color.white, Color.white, 12);
            }

            _points = vertices.ToArray();
            _inks = inks.ToArray();
            _closed = (Color[])_inks.Clone();
            for (int i = _firstEye; i < _closed.Length; ++i) _closed[i] = ink;
            _eyelids = new float[_points.Length - _firstEye];
            for (int i = _firstEye; i < _points.Length; ++i) _eyelids[i - _firstEye] = _points[i].y - .76f;
            _mesh = new Mesh { name = "Pager / Frog" };
            _mesh.MarkDynamic();
            _mesh.vertices = _points;
            _mesh.colors = _inks;
            _mesh.uv = new Vector2[_points.Length];
            _mesh.SetTriangles(indices, 0);
            host.AddComponent<MeshFilter>().sharedMesh = _mesh;
        }

        private static Color Ink(int rgb)
        {
            Color colour = new Color32((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb, 255);
            return QualitySettings.activeColorSpace == ColorSpace.Linear ? colour.linear : colour;
        }

        internal void Accent(Color tint)
        {
            for (int i = _accent; i < _accent + 3; ++i) _inks[i] = _closed[i] = tint;
            _mesh.colors = _lastOpen < .32f ? _closed : _inks;
        }

        internal void Face(Camera camera, float age, float remaining, bool aboveFrog)
        {
            if (!camera || !camera.isActiveAndEnabled)
            {
                _renderer.enabled = false;
                return;
            }

            Transform view = camera.transform;
            float depth = Vector3.Dot(_pivot.position - view.position, view.forward);
            _renderer.enabled = depth > camera.nearClipPlane;
            if (!_renderer.enabled) return;

            float height = camera.orthographic ? camera.orthographicSize * 2f
                : depth * 2f * Mathf.Tan(camera.fieldOfView * (.5f * Mathf.Deg2Rad));
            float pop = Mathf.SmoothStep(.58f, 1.10f, age / .14f)
                - Mathf.SmoothStep(0f, .10f, (age - .14f) / .12f);
            float exit = Mathf.SmoothStep(0f, 1f, remaining / .27f);
            _pivot.rotation = view.rotation;
            _pivot.localScale = Vector3.one * ((aboveFrog ? Mathf.Min(.072f, height * .031f) : height * .077f) * pop * exit);

            // Blink twice, without moving the tip off the hit point.
            float open = Mathf.SmoothStep(.14f, 1f,
                Mathf.Min(Mathf.Abs(age - .76f), Mathf.Abs(age - 3.14f)) / .096f);
            if (Mathf.Abs(open - _lastOpen) < .001f) return;
            if ((open < .32f) != (_lastOpen < .32f))
                _mesh.colors = open < .32f ? _closed : _inks;
            _lastOpen = open;
            for (int i = _firstEye; i < _points.Length; ++i)
                _points[i].y = .76f + _eyelids[i - _firstEye] * open;
            _mesh.vertices = _points;
        }

        internal void Release()
        {
            if (_mesh) Object.Destroy(_mesh);
            if (_enamel) Object.Destroy(_enamel);
        }
    }
}
