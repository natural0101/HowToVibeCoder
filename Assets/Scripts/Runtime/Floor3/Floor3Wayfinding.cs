using System.Collections.Generic;
using HowToVibeCoder.Core;
using TMPro;
using UnityEngine;
using UnityEngine.Rendering;

namespace HowToVibeCoder.Floor3
{
    // All directions are expressed from the arriving lift (-Z). The other faces
    // reverse the arrows, not the lettering. No screen-space beacons or colliders.
    public sealed class Floor3Wayfinding : MonoBehaviour
    {
        private enum Stop { None, Exchange, A, B, C, Power, Farm }
        private readonly List<(TextMeshPro label, string ru, string en, string zh, Stop stop)> _labels = new();
        private readonly List<Object> _owned = new();
        private Floor3Director _floor;
        private TMP_FontAsset _latin, _chinese;
        private Material _shell, _bronze, _ink, _gold, _white;
        private static readonly Color32 Ivory = new(243, 241, 225, 255);
        private static readonly Color32 Amber = new(255, 195, 86, 255);
        private Stop _next;
        private string _language;

        // Walk down the trading aisles first, then cross to the server room once.
        // Cabinet indices are save identifiers: A=0, B=2, C=1, not alphabetical.
        private static Stop NextCabinet(int mask) =>
            (mask & 1) == 0 ? Stop.A : (mask & 4) == 0 ? Stop.B : (mask & 2) == 0 ? Stop.C : Stop.Power;

        internal static string FuseObjective(int mask, int count)
        {
            string instruction = NextCabinet(mask) switch
            {
                Stop.A => LocalizationDB.T("Шкаф A между столами на бирже.",
                    "Cabinet A between the trading desks.", "交易区办公桌之间的 A 柜。"),
                Stop.B => LocalizationDB.T("Шкаф B за последним рядом столов, у кофейного автомата.",
                    "Cabinet B past the last trading desks, near the coffee machine.", "交易区最后一排桌子后方，咖啡机附近的 B 柜。"),
                Stop.C => LocalizationDB.T("Шкаф C в серверной. Вход напротив щита питания.",
                    "Cabinet C in the server room. Enter opposite the power panel.", "机房内的 C 柜。入口在配电箱对面。"),
                _ => LocalizationDB.T("Включи питание на щите у входа в серверную.",
                    "Turn on the power at the panel outside the server room.", "在机房门口的配电箱接通电源。")
            };
            return string.Format(LocalizationDB.T("Предохранители {0}/3. {1}", "Fuses {0}/3. {1}", "保险丝 {0}/3。{1}"), count, instruction);
        }

        public static void Install(Floor3Director director)
        {
            if (!director || director.TryGetComponent<Floor3Wayfinding>(out _)) return;
            var signs = director.gameObject.AddComponent<Floor3Wayfinding>();
            signs._floor = director;
            signs.Build();
            signs.Refresh();
        }

        private Stop Destination()
        {
            if (_floor.Finished || _floor.BossActive || (_floor.Boss && _floor.Boss.Defeated)) return Stop.None;
            if (!_floor.PowerOnline)
                return _floor.Briefed || _floor.FuseMask != 0 ? NextCabinet(_floor.FuseMask) : Stop.Exchange;
            return _floor.CoolingMask == 7 && !_floor.FeedOnline ? Stop.Exchange : Stop.Farm;
        }

        private void LateUpdate() => Refresh();

        private void Refresh()
        {
            var next = Destination();
            string language = LocalizationDB.CurrentLanguage;
            if (_language == language && _next == next) return;
            if (LocalizationDB.IsZh && !_chinese) _chinese = Typeface(LocalizationDB.GetGameplayFont());
            foreach (var item in _labels)
            {
                if (_language != language)
                {
                    item.label.font = LocalizationDB.IsZh ? _chinese : _latin;
                    item.label.text = LocalizationDB.T(item.ru, item.en, item.zh);
                }
                item.label.color = item.stop != Stop.None && item.stop == next ? Amber : Ivory;
            }
            _next = next;
            _language = language;
        }

        private TMP_FontAsset Typeface(Font face)
        {
            var font = TMP_FontAsset.CreateFontAsset(face, 82, 9,
                UnityEngine.TextCore.LowLevel.GlyphRenderMode.SDFAA, 1024, 1024, AtlasPopulationMode.Dynamic, false);
            _owned.Add(font.atlasTexture);
            _owned.Add(font.material);
            _owned.Add(font);
            return font;
        }

        private void OnDestroy()
        {
            foreach (var asset in _owned) if (asset) Destroy(asset);
        }

        private Material Finish(Color color, bool lit)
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

        private void Build()
        {
            _latin = Typeface(RuntimeModelLoader.LoadFontOrBuiltin("01_Unbounded.ttf"));
            _shell = Finish(new Color32(62, 70, 77, 255), true);
            _bronze = Finish(new Color32(196, 159, 103, 255), true);
            _ink = Finish(new Color32(25, 33, 38, 255), false);
            _gold = Finish(Amber, false);
            _white = Finish(Ivory, false);

            var junction = Pendant("Exchange directory", new Vector3(0, 3.04f, 14), 180, 5.86f, .58f, 4.65f);
            for (int face = 0; face < 2; face++)
            {
                var side = Face(junction, face, .079f);
                int right = face == 0 ? 1 : -1;
                Arrow(side, right, _gold);
                Arrow(side, -right, _white);
                Letter(side, -1.40f * right, 1.90f, .29f, Stop.C, "СЕРВЕРНАЯ", "SERVERS", "机房");
                Letter(side, 1.40f * right, 1.90f, .29f, Stop.Exchange, "БИРЖА", "EXCHANGE", "交易区");
                Letter(side, 0, .54f, .39f, Stop.None, "03");
                foreach (int dir in new[] { -1, 1 })
                    Plate(side, new Vector3(.35f * dir, 0, 0), .009f, .32f, .003f, _bronze);
            }
            Inlay();
            LightTradingRows();

            // The staff-facing half and the quotation socket are separate interaction
            // volumes on opposite sides of this desk. Keep both names readable.
            var desk = Pendant("Exchange counter", new Vector3(-8, 2.67f, 15.32f), 231, 2.48f, .42f, 4.13f);
            Letter(Face(desk, 0, .079f), 0, 2.19f, .29f, Stop.Exchange, "КРИСТИНА", "KRISTINA", "克里斯蒂娜");
            Letter(Face(desk, 1, .079f), 0, 2.19f, .29f, Stop.Exchange, "КОТИРОВКИ", "QUOTES", "行情");
            Plate(desk, new Vector3(0, -.214f, 0), 2.28f, .016f, .085f, _gold);
            var light = Node(desk, "Counter wash", new Vector3(0, -.23f, 0)).gameObject.AddComponent<Light>();
            light.transform.LookAt(new Vector3(-8, 1.05f, 15.6f));
            light.type = LightType.Spot;
            light.color = new Color(1f, .88f, .72f);
            light.innerSpotAngle = 67f;
            light.spotAngle = 119f;
            light.range = 4;
            light.intensity = 5;

            // Stand clear of the gates and their motors. The farm doors are 3.60 m high.
            var farm = Pendant("Farm entrance", new Vector3(0, 3.94f, -3.32f), 180, 3.24f, .43f, 4.65f);
            Letter(Face(farm, 0, .079f), 0, 2.85f, .31f, Stop.Farm, "ФЕРМА", "FARM", "矿场");
            Letter(Face(farm, 1, .079f), 0, 2.85f, .31f, Stop.Exchange, "БИРЖА", "EXCHANGE", "交易区");

            foreach (var station in FindObjectsByType<Floor3Station>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (station.gameObject.scene != gameObject.scene) continue;
                if (station.Kind == Floor3StationKind.GpuFuse)
                {
                    var stop = station.Index switch { 0 => Stop.A, 2 => Stop.B, _ => Stop.C };
                    Cabinet(station.transform.position + Vector3.back * .3f, stop);
                }
                else if (station.Kind == Floor3StationKind.PowerPanel)
                    Cabinet(station.transform.position + Vector3.forward * .5f, Stop.Power);
            }
        }

        // A low task rail over each pair of monitor banks gives the dealing
        // area a warmer, human scale. Keep the entrance, desk signs and cross
        // aisles unobstructed. Each section hangs from the acoustic canopy.
        private void LightTradingRows()
        {
            var lightStrip = Finish(new Color(1.65f, 1.35f, .93f), false);
            var rail = Finish(new Color32(126, 91, 65, 255), true);
            foreach (float z in new[] { 12.2f, 6.2f, .2f })
            {
                var beam = Node(transform, "Trading task rail", new Vector3(-15, 3.04f, z));
                Plate(beam, Vector3.zero, 13.48f, .155f, .58f, rail);
                Plate(beam, Vector3.down * .076f, 13.52f, .037f, .6f, _shell);
                foreach (float edge in new[] { -.24f, .24f })
                    Plate(beam, new Vector3(0, -.093f, edge), 13.41f, .028f, .064f, lightStrip);
                foreach (float x in new[] { -6.38f, -2.58f, 2.58f, 6.38f })
                {
                    Plate(beam, new Vector3(x, .605f, 0), .024f, 1.21f, .026f, _shell);
                    Plate(beam, new Vector3(x, .106f, 0), .056f, .069f, .059f, _bronze);
                }
                // Rake light across the seated faces. The ceiling keys are
                // directly above the rail and don't illuminate their eyes.
                foreach (float x in new[] { 0f, 5f })
                {
                    var spot = Node(beam, "Seat light", new Vector3(x, -.115f, .24f)).gameObject.AddComponent<Light>();
                    spot.transform.LookAt(new Vector3(x - 15f, 1.05f, z + 1.45f));
                    spot.type = LightType.Spot;
                    spot.intensity = 6.5f;
                    spot.spotAngle = 96f;
                    spot.innerSpotAngle = 55f;
                    spot.color = new Color(1f, .86f, .68f);
                    spot.range = 4.7f;
                }
            }
        }

        // Raised, two-sided destination signs are fixed to the 2 m cabinets, not
        // parented to the pickups, which turn off as soon as a fuse is taken.
        private void Cabinet(Vector3 position, Stop stop)
        {
            var cap = Node(transform, stop + " header", position + Vector3.up * 2.17f);
            Plate(cap, new Vector3(0, -.15f, 0), .68f, .05f, .17f, _bronze);
            Plate(cap, Vector3.zero, .82f, .27f, .14f, _shell);
            for (int i = 0; i < 2; i++)
            {
                var side = Face(cap, i, .071f);
                Plate(side, Vector3.zero, .795f, .245f, .005f, _ink);
                if (stop == Stop.Power) Letter(side, 0, .72f, .18f, stop, "ПИТАНИЕ", "POWER", "配电");
                else Letter(side, 0, .72f, .22f, stop, "GPU " + stop);
            }
        }

        private void Letter(Transform side, float x, float width, float height, Stop stop, string ru, string en = null, string zh = null)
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
            _labels.Add((text, ru, en ?? ru, zh ?? ru, stop));
        }

        private Transform Pendant(string name, Vector3 position, float yaw, float width, float height, float ceiling)
        {
            var board = Node(transform, name, position, yaw);
            Plate(board, Vector3.zero, width, height, .14f, _shell);
            Plate(board, Vector3.zero, width - .025f, height - .025f, .148f, _bronze);
            Plate(board, Vector3.zero, width - .042f, height - .042f, .154f, _ink);
            float drop = ceiling - position.y - height / 2;
            foreach (int dir in new[] { -1, 1 })
            {
                float x = dir * width * .345f;
                Plate(board, new Vector3(x, height / 2 + drop / 2, 0), .025f, drop, .025f, _shell);
                Plate(board, new Vector3(x, height / 2 + .03f, 0), .071f, .07f, .068f, _bronze);
            }
            return board;
        }

        private void Arrow(Transform side, int dir, Material color)
        {
            Plate(side, new Vector3(2.61f * dir, 0, 0), .305f, .038f, .003f, color);
            for (int i = -1; i <= 1; i += 2)
            {
                var stroke = Plate(side, new Vector3(2.69f * dir, .059f * i, 0), .20f, .038f, .003f, color);
                stroke.localRotation = Quaternion.Euler(0, 0, -dir * i * 45f);
            }
        }

        private static Transform Node(Transform parent, string name, Vector3 pos, float yaw = 0)
        {
            var node = new GameObject(name).transform;
            node.SetParent(parent, false);
            node.localPosition = pos;
            node.localRotation = Quaternion.Euler(0, yaw, 0);
            return node;
        }

        private static Transform Face(Transform parent, int index, float offset) =>
            Node(parent, "Face", Vector3.forward * (index == 0 ? -offset : offset), index * 180);

        private readonly Dictionary<Vector3, Mesh> _profiles = new();
        private Transform Plate(Transform parent, Vector3 pos, float width, float height, float depth, Material material)
        {
            var part = Node(parent, "Profile", pos);
            var key = new Vector3(width, height, depth);
            if (!_profiles.TryGetValue(key, out var mesh))
            {
                // A constant radius in metres keeps the end treatment identical
                // on the long director board, narrow copper rim and stroke caps.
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
                mesh = new Mesh { name = "Exchange extrusion" };
                mesh.SetVertices(points);
                mesh.SetTriangles(faces, 0);
                mesh.RecalculateNormals();
                _profiles.Add(key, mesh);
                _owned.Add(mesh);
            }
            Render(part, mesh, material);
            return part;
        }

        // A flush insert sweeps off the centre runner BEFORE the copper pipe
        // ends. It stops on the employee side, not at the quotation terminal.
        private void Inlay()
        {
            var points = new List<Vector3>();
            var faces = new List<int>();
            void Pair(float x, float z, float dx, float dz)
            {
                int i = points.Count;
                points.Add(new Vector3(x - dx, .015f, z - dz));
                points.Add(new Vector3(x + dx, .015f, z + dz));
                if (i > 0) faces.AddRange(new[] { i - 2, i, i + 1, i - 2, i + 1, i - 1 });
            }
            const float half = .044f;
            Pair(-.82f, 19.98f, -half, 0);
            for (int i = 0; i <= 20; i++)
            {
                float a = i * Mathf.PI / 40;
                float c = Mathf.Cos(a), s = Mathf.Sin(a);
                Pair(-2.02f + 1.2f * c, 17.35f - 1.2f * s, -half * c, half * s);
            }
            Pair(-6.48f, 16.15f, 0, half);
            var inlay = new Mesh { name = "Exchange inlay" };
            inlay.SetVertices(points);
            inlay.SetTriangles(faces, 0);
            inlay.RecalculateNormals();
            _owned.Add(inlay);
            var root = Node(transform, "Exchange inlay", Vector3.zero);
            Render(root, inlay, _gold);
            for (int side = -1; side <= 1; side += 2)
            {
                var joint = Plate(root, new Vector3(-6.36f, .012f, 16.15f + side * .136f), .46f, .09f, .007f, _gold);
                joint.localRotation = Quaternion.Euler(0, -side * 45, 0) * Quaternion.Euler(90, 0, 0);
            }
        }

        private static void Render(Transform node, Mesh mesh, Material material)
        {
            node.gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = node.gameObject.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
        }
    }
}
