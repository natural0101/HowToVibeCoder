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

        static void PlaceSprintDeck(Transform parent, Vector3 surfacePosition, float yaw)
        {
            var paper = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/PBR_2026/PBR_A4Paper.mat");
            if (!paper) throw new System.InvalidOperationException("Missing A4 paper material.");
            // Reuse the product team's actual, localized sprint artwork (ink, not a glowing LCD).
            var ink = AssetDatabase.LoadAllAssetsAtPath(Models + "f2_product_board.glb")
                .OfType<Material>().Single(m => m.name == "Sprint workboard");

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
