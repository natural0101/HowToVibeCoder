using System.Collections.Generic;
using HowToVibeCoder.Core;
using UnityEngine;

namespace HowToVibeCoder.Entities
{
    public sealed partial class LobbyDirectory
    {
        // Mesh placements are local to the original prop. The solid, the
        // interaction point and the transform that owns the prop stay put.
        private readonly Dictionary<(Mesh, Vector3, int, float), Mesh> _mounted = new();
        private readonly Dictionary<Material, Material> _finishes = new();

        private Material _guideStrip, _galleryRug;

        private Material LocalFinish(Material original)
        {
            if (_finishes.TryGetValue(original, out var copy)) return copy;
            copy = new Material(original) { name = original.name };
            _owned.Add(copy);
            _finishes.Add(original, copy);
            return copy;
        }

        private void Mount(MeshFilter filter, Vector3 worldShift, int turn = 0, float width = 1)
        {
            var stock = filter.sharedMesh;
            if (!stock || !stock.isReadable || (turn == 0 && worldShift == Vector3.zero && width == 1)) return;
            var shift = filter.transform.InverseTransformVector(worldShift);
            var key = (stock, shift, turn, width);
            if (!_mounted.TryGetValue(key, out var mesh))
            {
                mesh = Instantiate(stock);
                mesh.name = stock.name + " mounted";
                _owned.Add(mesh);
                var points = stock.vertices;
                var rotation = Quaternion.Euler(0, turn, 0);
                for (int i = 0; i < points.Length; ++i)
                {
                    points[i].x *= width;
                    points[i] = rotation * points[i] + shift;
                }
                mesh.vertices = points;
                if (turn != 0 || width != 1)
                {
                    var normals = stock.normals;
                    var tangents = stock.tangents;
                    for (int i = 0; i < normals.Length; ++i)
                    {
                        if (width != 1)
                        {
                            normals[i].x /= width;
                            normals[i].Normalize();
                        }
                        normals[i] = rotation * normals[i];
                    }
                    for (int i = 0; i < tangents.Length; ++i)
                    {
                        Vector3 t = tangents[i];
                        if (width != 1)
                        {
                            t.x *= width;
                            t.Normalize();
                        }
                        t = rotation * t;
                        tangents[i] = new Vector4(t.x, t.y, t.z, tangents[i].w);
                    }
                    if (normals.Length > 0) mesh.normals = normals;
                    if (tangents.Length > 0) mesh.tangents = tangents;
                }
                mesh.RecalculateBounds();
                _mounted.Add(key, mesh);
            }
            filter.sharedMesh = mesh;
        }

        private void FurnishBays()
        {
            var props = transform.Find("OfficeProps_347");
            if (!props) return;
            FitRackReadouts();
            var rugs = new List<Bounds>();
            foreach (var root in gameObject.scene.GetRootGameObjects())
            {
                if (root.name != "Floor1_Architecture") continue;
                FitPortals(root.transform);
                DropReadingLights(root.transform);
                FinishMezzanine(root.transform.Find("MoscowCity_Skyline"));
                foreach (Transform item in root.transform)
                {
                    if (item.name != "WestOpenspaceCarpet" && item.name != "EastWingCarpet" &&
                        item.name != "NorthWingCarpet") continue;
                    if (!item.TryGetComponent<MeshRenderer>(out var rug) || !rug.sharedMaterial) continue;
                    rugs.Add(rug.bounds);
                    // Preserve the weave, roughness, and the surface identifier
                    // used for footsteps. Lift charcoal to a dusk-blue wool.
                    var wool = LocalFinish(rug.sharedMaterial);
                    wool.SetColor("_BaseColor", new Color(1.59f, 1.71f, 1.78f));
                    rug.sharedMaterial = wool;
                    if (!_galleryRug)
                    {
                        _galleryRug = new Material(wool) { name = wool.name };
                        _owned.Add(_galleryRug);
                        _galleryRug.SetTextureScale("_BaseMap", Vector2.one * .59f);
                        _galleryRug.SetColor("_BaseColor", new Color(1.48f, 1.99f, 1.92f));
                    }
                }
            }

            Mesh casework = null;
            foreach (Transform prop in props)
            {
                var point = prop.position;
                float floor = 0;
                foreach (var bounds in rugs)
                    if (bounds.Contains(new Vector3(point.x, bounds.center.y, point.z)))
                        floor = bounds.max.y;
                if (prop.name.EndsWith("_VendingMachine"))
                {
                    FitVending(prop, floor);
                    continue;
                }
                if (prop.name.EndsWith("_PottedFicus"))
                {
                    SetPlanter(prop, floor);
                    continue;
                }
                if (!prop.TryGetComponent<MeshFilter>(out var filter)) continue;
                if (prop.name.EndsWith("_FilingCabinet"))
                {
                    RefinishFiles(filter, ref casework);
                    bool atWall = prop.name == "Prop_335_FilingCabinet" || prop.name == "Prop_339_FilingCabinet";
                    var step = atWall ? Vector3.left * (.12f * Mathf.Sign(point.x)) : Vector3.zero;
                    bool northRow = Mathf.Abs(point.z + 21.2f) < 2.1f &&
                        Mathf.Abs(Mathf.Abs(point.x) - 8.4f) < .01f;
                    if (northRow && prop.TryGetComponent<MeshRenderer>(out var file)) file.lightmapIndex = -1;
                    Mount(filter, step + Vector3.up * floor, atWall ? 180 : northRow ? 90 : 0);
                }
                else if (prop.name.EndsWith("_RollingWhiteboard"))
                {
                    bool narrow = Mathf.Abs(point.z + 7.63f) < .01f;
                    if (narrow) TurnChart(filter);
                    else Mount(filter, Vector3.up * floor);
                    if (prop.TryGetComponent<MeshRenderer>(out var chart))
                    {
                        if (narrow) chart.lightmapIndex = -1;
                        bool byGlass = point.z < -33 || point.x < -32 || prop.name == "Prop_78_RollingWhiteboard";
                        TunePrint(chart, narrow ? 2.21f : byGlass ? 1.16f : 1.57f, true);
                    }
                }
                else if (prop.name.EndsWith("_LeatherSofa") && prop.position.y < .01f)
                {
                    if (prop.name == "Prop_126_LeatherSofa")
                        FitSofa(filter, new Vector3(33.864f, 0, 10.9f), floor, 90, .789f);
                    else if (prop.name == "Prop_210_LeatherSofa")
                        DividerSeat(filter, floor);
                    else FitSofa(filter, point, floor, point.z > 20f ? 180 : 0);
                }
            }
            foreach (Transform item in transform)
                if (item.name == "f1_prop_coffee_table") ReadingLamp(item);
                else if (item.name == "f1_prop_phone_booth") LightBooth(item);
            foreach (var root in gameObject.scene.GetRootGameObjects())
                if (root.name == "Floor1_PanoramicWingFitout") FitGalleries(root.transform);
        }

        // Keep the material bound to WorldSignLocalizer. Only change the
        // response of the printed surfaces, not the surrounding enamel or glass.
        private static void TunePrint(MeshRenderer renderer, float gain, bool chart)
        {
            var slots = renderer.sharedMaterials;
            var settings = new MaterialPropertyBlock();
            for (int i = 0; i < slots.Length; ++i)
            {
                if (!slots[i] || !slots[i].HasProperty("baseColorFactor")) continue;
                var name = slots[i].name;
                if (chart)
                {
                    if (!name.StartsWith("PorcelainBoard") && !name.StartsWith("StickyNotes")) continue;
                }
                else if (!name.StartsWith("VendMarquee") && !name.StartsWith("VendSnacks") &&
                    !name.StartsWith("VendLedDisp") && !name.StartsWith("VendBeverages") &&
                    !name.StartsWith("VendPriceRail") && !name.StartsWith("VendPayment") &&
                    !name.StartsWith("VendKeypad") && !name.StartsWith("VendPushFlap") &&
                    !name.StartsWith("VendPlaque")) continue;
                renderer.GetPropertyBlock(settings, i);
                settings.SetColor("baseColorFactor", new Color(gain, gain, gain, 1));
                settings.SetFloat("metallicFactor", .04f);
                settings.SetFloat("roughnessFactor", chart ? .49f : .57f);
                renderer.SetPropertyBlock(settings, i);
            }
        }

        private void FitVending(Transform prop, float floor)
        {
            bool south = prop.name == "Prop_192_VendingMachine" || prop.name == "Prop_193_VendingMachine";
            foreach (Transform item in prop)
            {
                if (!item.TryGetComponent<MeshRenderer>(out var panel) || item.GetComponent<Collider>()) continue;
                item.position += Vector3.up * floor;
                // The two southern cabinets faced the wall. Their old lightmap
                // records the underside of the overhang on the product labels.
                if (south) item.localRotation = Quaternion.Euler(0, 180, 0) * item.localRotation;
                if (item.name != "01_vending_machine_body") continue;
                panel.lightmapIndex = -1;
                TunePrint(panel, south ? 1.62f : 1.34f, false);
                VentCabinet(item, panel);
            }
        }

        private static void SetPlanter(Transform prop, float floor)
        {
            if (prop.GetComponentInChildren<Collider>()) return;
            Vector3 p = prop.position;
            if (Mathf.Abs(Mathf.Abs(p.x) - 35.4f) < .01f)
            {
                // Both the pot and the resulting shadow belong on the stone,
                // away from the seam with the wool and the return on the table.
                p.x = Mathf.Sign(p.x) * 35.953f;
                prop.localScale = Vector3.one * (p.z < -22 && p.z > -25 ? .82f : .91f);
                prop.localRotation = Quaternion.Euler(0, p.z * 11f, 0);
                floor = 0;
            }
            if (Mathf.Abs(Mathf.Abs(p.x) - 27.5f) < .01f && p.z < -35)
            {
                p.x = Mathf.Sign(p.x) * 26.56f;
                prop.localScale = Vector3.one * .86f;
            }
            p.y = floor;
            prop.position = p;
        }

        private void FitSofa(MeshFilter filter, Vector3 centre, float floor, int turn, float width = 1)
        {
            Transform sofa = filter.transform;
            // Bind origin is above the chrome feet. The floor shadow belongs
            // just above the covering, not above the new origin.
            Vector3 offset = centre - sofa.position;
            Mount(filter, offset + Vector3.up * (floor - filter.sharedMesh.bounds.min.y), turn, width);
            var face = Quaternion.Euler(0, turn, 0) * sofa.rotation;
            var shadow = sofa.Find("ContactShadowAO");
            if (shadow) shadow.SetPositionAndRotation(centre + Vector3.up * (floor + .002f),
                face * Quaternion.Euler(90, 0, 0));
            if (shadow && width != 1) shadow.localScale = new Vector3(2.78f * width, 1.38f, 1);
            var pool = sofa.Find("SeatingPool");
            if (pool && pool.TryGetComponent<Light>(out var light))
            {
                pool.SetPositionAndRotation(centre + face * new Vector3(0, floor + .232f, -.365f),
                    face * Quaternion.Euler(62, 180, 0));
                light.type = LightType.Spot;
                light.spotAngle = 145;
                light.innerSpotAngle = 76;
                light.range = 1.18f;
                light.intensity = .031f;
            }
            Vector3 old = sofa.TransformPoint(0, .03f, -.47f);
            foreach (Transform strip in sofa.parent)
            {
                if (strip.name != "SeatToeLight" || (strip.position - old).sqrMagnitude > .001f) continue;
                strip.SetPositionAndRotation(centre + face * new Vector3(0, floor + .052f, -.432f), face);
                if (width != 1)
                    strip.localScale = new Vector3(strip.localScale.x * width, strip.localScale.y, strip.localScale.z);
                if (!_guideStrip) _guideStrip = Finish(new Color32(206, 153, 85, 255), false);
                if (strip.TryGetComponent<MeshRenderer>(out var lens)) lens.sharedMaterial = _guideStrip;
                break;
            }
        }

        private void TurnChart(MeshFilter filter)
        {
            // The folding divider used to travel right through both boards.
            // Set each in its own 1.42 m bay, facing the north aisle. Keep the
            // chart and writing at the same aspect; extend only the uprights.
            var stock = filter.sharedMesh;
            if (!stock || !stock.isReadable || stock.vertexCount != 19099) return;
            var stand = filter.transform;
            var turn = Quaternion.Inverse(stand.rotation) * Quaternion.Euler(0, 180, 0);
            var position = new Vector3(Mathf.Sign(stand.position.x) * 8.685f, 0, -7.816f);
            var offset = stand.InverseTransformPoint(position);
            var points = stock.vertices;
            var normals = stock.normals;
            for (int i = 0; i < points.Length; ++i)
            {
                var point = points[i] * .72f;
                point.y += .463f * Mathf.InverseLerp(.142f, .818f, points[i].y);
                points[i] = turn * point + offset;
                normals[i] = turn * normals[i];
            }
            var fitted = Instantiate(stock);
            _owned.Add(fitted);
            fitted.name = "Narrow aisle chart";
            fitted.vertices = points;
            fitted.normals = normals;
            fitted.RecalculateBounds();
            fitted.RecalculateTangents();
            filter.sharedMesh = fitted;
        }

        private void RefinishFiles(MeshFilter filter, ref Mesh casework)
        {
            var stock = filter.sharedMesh;
            if (!stock || !stock.isReadable || stock.vertexCount != 9529 ||
                !filter.TryGetComponent<MeshRenderer>(out var renderer)) return;
            var surfaces = renderer.sharedMaterials;
            if (stock.subMeshCount != surfaces.Length) return;
            // The cabinet UVs collapse to a line on most of the shell. Use a
            // continuous oblique projection across the pressed edges. Preserve
            // the atlas for labels, chrome, folders, and the baked lightmap.
            var points = casework ? null : stock.vertices;
            var uv = casework ? null : stock.uv;
            for (int i = 0; i < surfaces.Length; ++i)
            {
                var m = surfaces[i];
                if (!m) continue;
                if (m.name == "BrassFrame" || m.name == "LabelCard")
                {
                    bool slip = m.name == "LabelCard";
                    if (!casework && slip)
                        foreach (var v in stock.GetIndices(i))
                        {
                            // One complete index slip in each of the eight
                            // holders, rather than fragments of a single barcode.
                            Vector3 p = points[v];
                            float y = p.y > 1.4f ? 1.648f : p.y > .95f ? 1.178f : p.y > .55f ? .758f : .338f;
                            uv[v] = new Vector2(.5f + (p.z - Mathf.Sign(p.z) * .26f) / .174f,
                                .5f + (p.y - y) / .043f);
                        }
                    var trim = LocalFinish(m);
                    trim.SetColor("baseColorFactor", slip ? new Color(1.82f, 1.74f, 1.60f) : new Color(1.47f, 1.29f, .96f));
                    trim.SetFloat("metallicFactor", slip ? .014f : .63f);
                    surfaces[i] = trim;
                    continue;
                }
                if (m.name != "CabSteel" && m.name != "DrawerFront") continue;
                if (!casework)
                    foreach (var v in stock.GetIndices(i))
                    {
                        Vector3 p = points[v];
                        uv[v] = new Vector2(.66f + .24f * p.z + .16f * p.x,
                            .5f + .4f * (p.y - .93f) - .09f * p.x + .07f * p.z);
                    }
                var paint = LocalFinish(m);
                bool drawer = m.name == "DrawerFront";
                // The steel and lacquer maps are very dark at source (8–26/255
                // sRGB). Retain the grain but calibrate the two finishes separately.
                paint.SetColor("baseColorFactor", drawer ? new Color(6.82f, 6.42f, 5.34f) :
                    new Color(5.82f, 5.70f, 5.31f));
                paint.SetFloat("metallicFactor", drawer ? .17f : .22f);
                paint.SetFloat("roughnessFactor", drawer ? .48f : .56f);
                surfaces[i] = paint;
            }
            if (!casework)
            {
                casework = Instantiate(stock);
                _owned.Add(casework);
                casework.name = "Powder coated files";
                casework.uv = uv;
                casework.RecalculateTangents();
            }
            filter.sharedMesh = casework;
            renderer.sharedMaterials = surfaces;
        }
    }
}
