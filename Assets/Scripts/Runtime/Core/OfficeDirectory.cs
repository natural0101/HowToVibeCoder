using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.Rendering;

namespace HowToVibeCoder.Core
{
    // Physical type only, never HUD text. The owners already know every plate;
    // share that index rather than searching the scene from the render loop.
    internal static class SignPlates
    {
        internal static readonly HashSet<TextMeshPro> Active = new();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Reset() => Active.Clear();
    }

    // One profile cache and type atlas per floor. The zero enum value denotes static text.
    public abstract class OfficeDirectory<TStop> : MonoBehaviour where TStop : struct, System.Enum
    {
        private readonly List<(TextMeshPro label, string ru, string en, string zh, TStop stop)> _labels = new();
        private readonly List<(Material ink, TStop stop, Color idle)> _accents = new();
        protected readonly List<Object> _owned = new();
        protected TMP_FontAsset _latin;
        private TMP_FontAsset _chinese;
        protected Material _shell, _trim, _ink;
        protected static readonly Color32 Ivory = new(243, 241, 225, 255);
        protected Color32 Amber = new(255, 195, 86, 255);
        private TStop _next;
        private string _language;

        protected abstract TStop Destination();
        protected virtual int ChineseAtlasSize => 1024;

        protected virtual bool PointsTo(TStop sign, TStop next) =>
            !EqualityComparer<TStop>.Default.Equals(sign, default) && EqualityComparer<TStop>.Default.Equals(sign, next);

        protected Material RouteInk(TStop stop, Color idle)
        {
            var ink = Finish(idle, false);
            _accents.Add((ink, stop, idle));
            return ink;
        }

        protected void LateUpdate() => Refresh();

        protected void Refresh()
        {
            var next = Destination();
            string language = LocalizationDB.CurrentLanguage;
            if (_language == language && EqualityComparer<TStop>.Default.Equals(_next, next)) return;
            if (LocalizationDB.IsZh && !_chinese) _chinese = Typeface(LocalizationDB.GetGameplayFont(), ChineseAtlasSize);
            foreach (var item in _labels)
            {
                if (_language != language)
                {
                    item.label.font = LocalizationDB.IsZh ? _chinese : _latin;
                    item.label.text = LocalizationDB.T(item.ru, item.en, item.zh);
                }
                item.label.color = PointsTo(item.stop, next) ? Amber : Ivory;
            }
            foreach (var accent in _accents)
                accent.ink.SetColor("_BaseColor", PointsTo(accent.stop, next) ? (Color)Amber : accent.idle);
            _next = next;
            _language = language;
        }

        protected TMP_FontAsset Typeface(Font face, int atlasSize = 1024)
        {
            var font = TMP_FontAsset.CreateFontAsset(face, 82, 9,
                UnityEngine.TextCore.LowLevel.GlyphRenderMode.SDFAA, atlasSize, atlasSize, AtlasPopulationMode.Dynamic, false);
            _owned.Add(font.atlasTexture);
            _owned.Add(font.material);
            _owned.Add(font);
            return font;
        }

        protected void OnDestroy()
        {
            foreach (var entry in _labels) SignPlates.Active.Remove(entry.label);
            foreach (var asset in _owned) if (asset) Destroy(asset);
        }

        protected Material Finish(Color color, bool lit)
        {
            var mat = new Material(Shader.Find(lit ? "Universal Render Pipeline/Lit" : "Universal Render Pipeline/Unlit"));
            mat.SetColor("_BaseColor", color);
            if (lit)
            {
                mat.SetFloat("_Metallic", .48f);
                mat.SetFloat("_Smoothness", .44f);
            }
            _owned.Add(mat);
            return mat;
        }

        protected void Letter(Transform side, float x, float width, float height, TStop stop, string ru, string en = null, string zh = null)
        {
            var text = new GameObject("Wayfinder", typeof(RectTransform)).AddComponent<TextMeshPro>();
            text.transform.SetParent(side, false);
            text.transform.localPosition = new Vector3(x, 0, -.005f);
            text.isOrthographic = false;
            text.alignment = TextAlignmentOptions.MidlineGeoAligned;
            text.textWrappingMode = TextWrappingModes.NoWrap;
            text.rectTransform.sizeDelta = new Vector2(width, height);
            text.fontSizeMin = .1f;
            text.fontSizeMax = height * 11f;
            text.enableAutoSizing = true;
            SignPlates.Active.Add(text);
            _labels.Add((text, ru, en ?? ru, zh ?? ru, stop));
        }

        protected Transform Pendant(string name, Vector3 position, float yaw, float width, float height, float ceiling)
        {
            var board = Node(transform, name, position, yaw);
            Plate(board, Vector3.zero, width, height, .14f, _shell);
            Plate(board, Vector3.zero, width - .025f, height - .025f, .148f, _trim);
            Plate(board, Vector3.zero, width - .042f, height - .042f, .154f, _ink);
            float drop = ceiling - position.y - height / 2;
            foreach (int dir in new[] { -1, 1 })
            {
                float x = dir * width * .345f;
                Plate(board, new Vector3(x, height / 2 + drop / 2, 0), .025f, drop, .025f, _shell);
                Plate(board, new Vector3(x, height / 2 + .03f, 0), .071f, .07f, .068f, _trim);
            }
            return board;
        }

        protected void Arrow(Transform side, int dir, Material color, float offset = 2.61f)
        {
            Plate(side, new Vector3(offset * dir, 0, 0), .305f, .038f, .003f, color);
            for (int i = -1; i <= 1; i += 2)
            {
                var stroke = Plate(side, new Vector3((offset + .08f) * dir, .059f * i, 0), .20f, .038f, .003f, color);
                stroke.localRotation = Quaternion.Euler(0, 0, -dir * i * 45f);
            }
        }

        protected static Transform Node(Transform parent, string name, Vector3 pos, float yaw = 0)
        {
            var node = new GameObject(name).transform;
            node.SetParent(parent, false);
            node.localPosition = pos;
            node.localRotation = Quaternion.Euler(0, yaw, 0);
            return node;
        }

        protected static Transform Face(Transform parent, int index, float offset) =>
            Node(parent, "Face", Vector3.forward * (index == 0 ? -offset : offset), index * 180);

        private readonly Dictionary<Vector3, Mesh> _profiles = new();
        protected Transform Plate(Transform parent, Vector3 pos, float width, float height, float depth, Material material)
        {
            var part = Node(parent, "Profile", pos);
            var key = new Vector3(width, height, depth);
            if (!_profiles.TryGetValue(key, out var mesh))
            {
                // A constant radius in metres keeps the end treatment identical
                // on the long directory board, narrow copper rim and stroke caps.
                float radius = Mathf.Min(.028f, .35f * Mathf.Min(width, height));
                var points = new List<Vector3>();
                var faces = new List<int>();
                const int segments = 4;
                const int n = (segments + 1) * 4;
                for (int i = 0; i < n; i++)
                {
                    int corner = i / (segments + 1);
                    float a = (corner + (i % (segments + 1)) / (float)segments) * Mathf.PI * .5f;
                    var point = new Vector3(
                        (corner == 0 || corner == 3 ? 1 : -1) * (width / 2 - radius) + radius * Mathf.Cos(a),
                        (corner < 2 ? 1 : -1) * (height / 2 - radius) + radius * Mathf.Sin(a), -depth / 2);
                    points.Add(point);
                    points.Add(point + Vector3.forward * depth);
                }
                for (int i = 1; i < n - 1; i++)
                {
                    int j = i * 2;
                    faces.AddRange(new[] { 0, j + 2, j, 1, j + 1, j + 3 });
                }
                // Independent normals prevent the edges from shading across the entire face.
                for (int i = 0; i < n; i++)
                {
                    int j = i * 2, k = (j + 2) % (2 * n), v = points.Count;
                    points.Add(points[j]); points.Add(points[k]); points.Add(points[k + 1]); points.Add(points[j + 1]);
                    faces.AddRange(new[] { v, v + 1, v + 2, v, v + 2, v + 3 });
                }
                mesh = new Mesh { name = "Sign extrusion" };
                mesh.SetVertices(points);
                mesh.SetTriangles(faces, 0);
                mesh.RecalculateNormals();
                _profiles.Add(key, mesh);
                _owned.Add(mesh);
            }
            Render(part, mesh, material);
            return part;
        }

        protected static void Render(Transform node, Mesh mesh, Material material)
        {
            node.gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = node.gameObject.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
        }
    }
}
