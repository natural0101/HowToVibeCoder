using System;
using System.Collections.Generic;
using UnityEngine;

namespace HowToVibeCoder.Core
{
    public sealed partial class CitySkylineLife
    {
        // The trading and studio windows look down past the bases of their
        // towers. Give every imported building a plinth on one common grade.
        // Keep this separate from the lobby street, its traffic and lighting.
        private void BuildUpperDistrict(MeshRenderer[] renderers)
        {
            var towers = new List<Bounds>();
            float grade = 0f;
            foreach (var r in renderers)
            {
                if (!r || r.gameObject.scene != gameObject.scene || r.bounds.size.y < 60) continue;
                if (!r.name.StartsWith("f1_skyline_", StringComparison.Ordinal) &&
                    (!r.transform.parent || !r.transform.parent.name.StartsWith("f1_skyline_", StringComparison.Ordinal)))
                    continue;
                towers.Add(r.bounds);
                grade = Mathf.Min(grade, r.bounds.min.y - 1.2f);
            }
            if (towers.Count == 0) return;
            const int count = 80;
            const float radius = 277f;
            var points = new Vector3[count + 1];
            var uv = new Vector2[points.Length];
            var triangles = new int[3 * count];
            points[0] = new Vector3(0, grade, 0);
            for (int i = 0; i < count; ++i)
            {
                float a = i * (2 * Mathf.PI / count);
                var edge = radius * new Vector2(Mathf.Cos(a), Mathf.Sin(a));
                points[i + 1] = new Vector3(edge.x, grade, edge.y);
                uv[i + 1] = edge / 60f;
                triangles[3 * i + 1] = (i + 1) % count + 1;
                triangles[3 * i + 2] = i + 1;
            }
            var pavement = Track(new Mesh { name = "Boulevard paving", vertices = points, uv = uv, triangles = triangles });
            pavement.RecalculateNormals();
            pavement.RecalculateTangents();
            var roads = Track(RuntimeModelLoader.CreateUrpLitMaterial(
                new Color32(95, 106, 134, 255), .04f, .29f, new Color(.8f, .61f, .51f)));
            roads.name = "Dusk avenues";
            roads.SetTexture("_BaseMap", GenerateCityGridTexture());
            roads.SetTexture("_EmissionMap", GenerateCityEmissionTexture());
            CreateVisualMesh(_lifeRoot, roads.name, pavement, Vector3.zero, Quaternion.identity, Vector3.one, roads);

            // One batched mesh, with the same metre UVs on each bevel. The
            // low blocks alternate footprint and setbacks. Leave the light
            // wells around existing landmarks clear even on a rotated bay.
            var district = new ArchitecturalProfiles();
            var flat = Quaternion.Euler(90, 0, 0);
            Material Finish(byte r, byte g, byte b, float value)
            {
                Color tone = new Color32(r, g, b, 255);
                return Track(RuntimeModelLoader.CreateUrpLitMaterial(tone, .18f, .37f, tone.linear * value));
            }
            var stone = Finish(71, 74, 91, .21f);
            var night = Finish(39, 49, 68, .18f);
            // The offices are occupied in groups of adjacent bays. Use a
            // single mipmapped facade, not one light per room. Flat roof
            // normals below map to the unlit spandrel between floors.
            var glazing = DistrictGlazing();
            foreach (var face in new[] { night, stone })
            {
                face.SetTexture("_EmissionMap", glazing);
                face.SetTextureScale("_BaseMap", new Vector2(1f / 32, 1f / 55));
                face.SetColor("_EmissionColor", face == night ? new Color(.90f, .98f, 1.21f)
                    : new Color(1.48f, 1.21f, .89f));
            }
            var roof = Finish(91, 94, 103, .23f);
            var bronze = Finish(225, 160, 94, .64f);
            var ice = Finish(157, 189, 221, .45f);
            void Storey(Material m, float x, float z, float w, float d, float y, float height, float turn)
            {
                district.Panel(m, new Vector3(x, y + height * .5f, z), new Vector3(w, d, height),
                    turn, Mathf.Min(height * .26f, .22f), flat, 2, 1);
            }
            foreach (var tower in towers)
            {
                float x = tower.center.x, z = tower.center.z, w = tower.size.x, d = tower.size.z;
                float y = tower.min.y;
                Storey(night, x, z, w + 3.2f, d + 3.2f, grade - .12f, y - grade + .21f, 1.7f);
                Storey(bronze, x, z, w + 3.25f, d + 3.25f, y - .27f, .24f, 1.68f);
                Storey(stone, x, z, w + 3.4f, d + 3.4f, y - .04f, .69f, 1.71f);
            }
            var rng = new System.Random(7643);
            float Choose(float lo, float hi) => Mathf.Lerp(lo, hi, (float)rng.NextDouble());
            for (int i = -9; i < 9; i++)
            for (int k = -9; k < 9; k++)
            {
                float x = i * 30 + 15, z = k * 30 + 15;
                if (Mathf.Abs(x) < 30 && Mathf.Abs(z) < 30 || x * x + z * z > 249 * 249) continue;
                float w = Choose(13, 23), d = Choose(13, 23);
                bool reserved = false;
                foreach (var tower in towers)
                    if (Mathf.Abs(tower.center.x - x) < tower.extents.x + w * .5f + 3 &&
                        Mathf.Abs(tower.center.z - z) < tower.extents.z + d * .5f + 3)
                    { reserved = true; break; }
                if (reserved) continue;
                float height = Choose(6f, 37f);
                if (Mathf.Abs(x) + Mathf.Abs(z) > 160 && rng.Next(4) == 1) height += 28f;
                var skin = rng.Next(3) == 0 ? stone : night;
                Storey(skin, x, z, w, d, grade - .14f, height + .14f, 1.21f);
                float y = grade + height;
                if (rng.Next(3) > 0)
                {
                    Storey(rng.Next(3) == 0 ? ice : bronze, x, z, w + .03f, d + .03f, y - .69f, .36f, 1.22f);
                    Storey(roof, x, z, w + .14f, d + .14f, y - .34f, .45f, 1.25f);
                }
                float crown = Choose(1.7f, 7.1f);
                Storey(skin == night ? stone : night, x + 1f, z - 1f, w * .59f, d * .68f, y - .04f, crown, .54f);
                Storey(roof, x + 1f, z - 1f, w * .60f, d * .69f, y + crown - .1f, .32f, .58f);
            }
            var mesh = Track(district.CreateMesh("Upper district terraces", out var materials));
            var plan = mesh.uv;
            var normals = mesh.normals;
            var elevations = mesh.vertices;
            for (int i = 0; i < plan.Length; ++i)
            {
                if (Mathf.Abs(normals[i].y) > .95f) plan[i] = new Vector2(1, .2f);
                else plan[i].y = elevations[i].y - grade;
            }
            mesh.uv = plan;
            var city = CreateVisualMesh(_lifeRoot, mesh.name, mesh, Vector3.zero, Quaternion.identity, Vector3.one, materials[0]);
            city.sharedMaterials = materials;
            var mist = Track(CreateTransparentTexturedMaterial(GenerateHorizonHazeTexture(true),
                new Color(.8f, .85f, 1f, .98f), 2983));
            CreateVisualMesh(_lifeRoot, "Outer district haze", BuildHorizonRingMesh(radius - 1, grade - 2, 85f, count),
                Vector3.zero, Quaternion.identity, Vector3.one, mist);
        }

        private Texture2D DistrictGlazing()
        {
            const int size = 256;
            var rng = new System.Random(7142);
            var windows = new Color32[size * size];
            for (int storey = 0; storey < 16; ++storey)
            {
                Color32 room = default;
                for (int bay = 0; bay < 16; ++bay)
                {
                    if (bay == 0 || rng.Next(4) != 0)
                    {
                        bool lit = rng.Next(100) < 38;
                        room = !lit ? new Color32(23, 30, 43, 255)
                            : rng.Next(3) == 0 ? new Color32(108, 146, 175, 255) : new Color32(211, 165, 104, 255);
                    }
                    int blind = rng.Next(6);
                    for (int y = 0; y < 16; ++y)
                    for (int x = 0; x < 16; ++x)
                    {
                        bool mullion = x < 2 || x == 15 || y < 4 || y >= 14;
                        var tint = mullion ? new Color32(12, 16, 23, 255) : room;
                        if (!mullion && y >= 14 - blind) tint = Color.Lerp(tint, new Color32(15, 19, 28, 255), .52f);
                        windows[(storey * 16 + y) * size + bay * 16 + x] = tint;
                    }
                }
            }
            var glazing = Track(new Texture2D(size, size, TextureFormat.RGBA32, true)
            {
                name = "Office block ribbon windows", wrapMode = TextureWrapMode.Repeat,
                filterMode = FilterMode.Trilinear, anisoLevel = 4
            });
            glazing.SetPixels32(windows);
            glazing.Apply(true, true);
            return glazing;
        }
    }
}
