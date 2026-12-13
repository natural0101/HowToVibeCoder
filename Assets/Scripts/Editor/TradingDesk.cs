#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using HowToVibeCoder.Floor3;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace HowToVibeCoder.Editor
{
    public static class TradingDesk
    {
        internal static readonly Vector3 QuoteDesk = new(-8, 0, 14);
        internal static readonly Vector3 StartDesk = new(0, 0, -7);
        const string Return = "f3_coolant_return";

        internal static void FitControls(Floor3Station station, int side)
        {
            var desk = side < 0 ? QuoteDesk : StartDesk;
            station.transform.position = desk + Vector3.forward * (side * .55f);
            var col = station.GetComponent<BoxCollider>();
            // Cover all three LCDs and the keyboard, but not the empty space
            // below the worktop. The farm's centre screen also carries the start key.
            float top = side < 0 ? 1.57f : 1.74f;
            const float bottom = .725f;
            col.center = Vector3.up * ((top + bottom) * .5f);
            col.size = new Vector3(2.64f, top - bottom, .30f);
        }

        internal static void FitReturns(Transform hall)
        {
            var cad = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Models/Floor3_CAD/" + Return + ".glb");
            if (!cad || cad.GetComponentInChildren<Collider>()) throw new InvalidDataException(Return);
            foreach (int side in new[] { -1, 1 })
            {
                var end = new Vector3(7 * side, 0, side < 0 ? 8 : 12);
                string id = side < 0 ? "Trading coolant return" : "Server coolant return";
                if (hall.Find(id)) continue;
                var part = (GameObject)PrefabUtility.InstantiatePrefab(cad, hall);
                part.name = id;
                part.transform.position = end;
                PrefabUtility.RecordPrefabInstancePropertyModifications(part.transform);
            }
        }

        public static void Refresh()
        {
            if (Application.isPlaying) throw new InvalidOperationException("Edit Mode only");
            AudioListener.volume = 0f;
            const string path = UpperFloorSceneBuilder.Floor3Path;
            var scene = EditorSceneManager.OpenScene(path);
            Transform Root(string id) => scene.GetRootGameObjects().Single(r => r.name == "Floor3_" + id).transform;
            Transform Terminal() => Root("Props").Cast<Transform>().Single(t =>
                t.name == "f3_trading_terminal_1" && t.position == QuoteDesk);
            var desk = Terminal();
            desk.rotation = Quaternion.Euler(0, 180, 0);
            PrefabUtility.RecordPrefabInstancePropertyModifications(desk);
            var hall = Root("Architecture");
            var plants = hall.Find("Desk gardens");
            void MovePot(float x, float z, float toX, float toZ)
            {
                var pot = plants.Cast<Transform>().SingleOrDefault(t =>
                    new Vector2(t.position.x, t.position.z) == new Vector2(x, z));
                if (pot) pot.position = new Vector3(toX, pot.position.y, toZ);
            }
            MovePot(-7.93f, 12.30f, -7.54f, 21.77f);
            MovePot(-7.91f, 11.57f, -8.27f, 21.34f);
            TradingConcourse.TradingGarden(hall);
            // The final four metres of the west run crossed the quote counter.
            var tail = hall.Cast<Transform>().SingleOrDefault(t => t.name == "f3_copper_trunk" &&
                t.position == new Vector3(-7, 0, 12));
            if (tail) UnityEngine.Object.DestroyImmediate(tail.gameObject);
            FitReturns(hall);
            Floor3Station Control(Floor3StationKind kind) =>
                Root("Props").GetComponentsInChildren<Floor3Station>(true).Single(s => s.Kind == kind);
            FitControls(Control(Floor3StationKind.ExchangeFeed), -1);
            FitControls(Control(Floor3StationKind.BossStart), 1);
            OfficeGrounding.Bake(scene, 3);
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene)) throw new IOException(path);
            AssetDatabase.SaveAssets();
            scene = EditorSceneManager.OpenScene(path);
            Physics.SyncTransforms();
            if (Vector3.Dot(Terminal().forward, Vector3.back) < .999f ||
                !Root("Architecture").Find("Trading coolant return") || !Root("Architecture").Find("Server coolant return"))
                throw new InvalidDataException("Quote desk orientation or returns");
            void Check(Floor3StationKind kind, Vector3 origin, Vector3 direction)
            {
                var box = Control(kind).GetComponent<BoxCollider>();
                var ray = new Ray(origin, direction);
                if (!box.isTrigger || !box.Raycast(ray, out var hit, 3.6f) ||
                    Physics.Raycast(ray, hit.distance, ~0, QueryTriggerInteraction.Ignore))
                    throw new InvalidDataException("Blocked terminal: " + kind);
            }
            var approach = new Vector3(-7.35f, 1.7f, 11.25f);
            foreach (float x in new[] { -.9f, 0f, .9f })
            {
                Check(Floor3StationKind.ExchangeFeed, approach, new Vector3(-8 + x, 1.25f, 13.87f) - approach);
                Check(Floor3StationKind.BossStart, new Vector3(x, 1.7f, -4), Quaternion.Euler(10, 180, 0) * Vector3.forward);
            }
            Debug.Log("TRADING_DESK_OK");
        }
    }
}
#endif
