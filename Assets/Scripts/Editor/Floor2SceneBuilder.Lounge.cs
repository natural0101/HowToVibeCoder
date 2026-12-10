#if UNITY_EDITOR
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace HowToVibeCoder.Editor
{
    public static partial class Floor2SceneBuilder
    {
        static void BuildLoungeMeetingZone()
        {
            // The sofa backs leave a walkable strip along the south wall and stay south of the west door.
            var tableCenter = new Vector3(7.1f, .028f, 5.14f);
            // 0.35 m tabletop half-depth + 0.95 m clear passage + 0.41 m sofa front.
            var sofaOffset = Vector3.forward * 1.71f;
            Place("f2_lounge_sofa", tableCenter - sofaOffset, 0, collision: true);
            Place("f2_lounge_sofa", tableCenter + sofaOffset, 180, collision: true);
            var table = Place("f2_low_table", tableCenter, collision: true).transform;
            var surface = tableCenter + Vector3.up * .43f;
            Place("f2_laptop", surface + new Vector3(-.34f, 0, -.08f), 174f, parent: table);
            Place("porcelain_cup", surface + new Vector3(-.02f, 0, -.13f), 32f, parent: table, folder: TableDetailModels);
            PlaceSprintDeck(table, surface + new Vector3(.35f, 0, .08f), -8f);
        }

        static Material LoadSprintPrint()
        {
            return AssetDatabase.LoadAllAssetsAtPath(Models + "f2_product_board.glb")
                .OfType<Material>().Single(m => m.name == "Sprint workboard");
        }

        static void DressSprintWhiteboard(Transform overhaul)
        {
            var board = overhaul.Find("Zone_03_ExecutiveMeetingRoom/Meeting_Whiteboard");
            if (!board) return;
            var face = board.GetComponentInChildren<MeshRenderer>().transform;
            const string notesName = "SprintDeadlineSlips";
            if (face.Find(notesName)) return;

            // The right margin of the printed sprint deadline box is blank in all three languages.
            // Use one existing task from each column of the localized 1600 x 940 sprint print.
            var ink = LoadSprintPrint();
            var vertices = new Vector3[12];
            var uv = new Vector2[12];
            var triangles = new int[18];
            for (int card = 0; card < 3; card++)
            {
                var center = new Vector3(-.62f, 1.365f - card * .09f, .019f);
                var tilt = Quaternion.AngleAxis(card == 1 ? -2f : 1f, Vector3.forward);
                float uLeft = (62f + 520f * card) / 1600f;
                float uRight = uLeft + 336f / 1600f;
                const float vTop = 1f - 258f / 940f, vBottom = 1f - 372f / 940f;
                int v = card * 4;
                // Front faces +Z; the lower outside corner of each slip peels off the porcelain.
                vertices[v] = center + tilt * new Vector3(.105f, .036f, 0);
                vertices[v + 1] = center + tilt * new Vector3(-.105f, .036f, 0);
                vertices[v + 2] = center + tilt * new Vector3(.105f, -.036f, .001f);
                vertices[v + 3] = center + tilt * new Vector3(-.105f, -.036f, .009f);
                uv[v] = new Vector2(uLeft, vTop);
                uv[v + 1] = new Vector2(uRight, vTop);
                uv[v + 2] = new Vector2(uLeft, vBottom);
                uv[v + 3] = new Vector2(uRight, vBottom);
                int t = card * 6;
                triangles[t] = v; triangles[t + 1] = v + 1; triangles[t + 2] = v + 2;
                triangles[t + 3] = v + 2; triangles[t + 4] = v + 1; triangles[t + 5] = v + 3;
            }

            var mesh = new Mesh { name = notesName, vertices = vertices, uv = uv, triangles = triangles };
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            var slips = new GameObject(notesName, typeof(MeshFilter), typeof(MeshRenderer));
            slips.transform.SetParent(face, false);
            slips.GetComponent<MeshFilter>().sharedMesh = mesh;
            slips.GetComponent<MeshRenderer>().sharedMaterial = ink;
        }

        static void PlaceSprintDeck(Transform parent, Vector3 surfacePosition, float yaw)
        {
            var paper = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/PBR_2026/PBR_A4Paper.mat");
            if (!paper) throw new System.InvalidOperationException("Missing A4 paper material.");
            // Reuse the product team's actual, localized sprint artwork (ink, not a glowing LCD).
            var ink = LoadSprintPrint();

            var deck = GameObject.CreatePrimitive(PrimitiveType.Cube);
            deck.name = "PrintedSprintDeck";
            Object.DestroyImmediate(deck.GetComponent<Collider>());
            deck.transform.SetParent(parent, false);
            deck.transform.SetPositionAndRotation(surfacePosition + Vector3.up * .003f, Quaternion.Euler(0, yaw, 0));
            deck.transform.localScale = new Vector3(.297f, .006f, .210f);
            deck.GetComponent<MeshRenderer>().sharedMaterial = paper;

            var print = GameObject.CreatePrimitive(PrimitiveType.Quad);
            print.name = "SprintPlanPrint";
            Object.DestroyImmediate(print.GetComponent<Collider>());
            print.transform.SetParent(deck.transform, false);
            print.transform.localPosition = Vector3.up * .55f;
            print.transform.localRotation = Quaternion.Euler(90f, 0, 0);
            print.transform.localScale = new Vector3(.92f, .74f, 1f);
            print.GetComponent<MeshRenderer>().sharedMaterial = ink;
        }
    }
}
#endif
