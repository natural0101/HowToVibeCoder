#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace HowToVibeCoder.Editor
{
    // One four-metre cassette per existing service bay. No runtime decoration, new
    // gameplay colliders, or lightmapped walkable surfaces over the shaft cover.
    public static class TradingConcourse
    {
        const string Group = "ExchangeConcourse";
        const string Directory = "Assets/Models/Floor3_CAD/";
        const string ScenePath = UpperFloorSceneBuilder.Floor3Path;
        static readonly float[] Centres = { -2, 2, 6, 10, 14, 18 };

        internal static void Apply(Transform architecture)
        {
            if (architecture.name != "Floor3_Architecture") throw new ArgumentException(architecture.name);
            TradingGarden(architecture);
            FitServiceWall(architecture);
            OfficeGrounding.Bake(architecture.gameObject.scene, 3);
            var ceiling = Load("f3_concourse_coffer");
            var textile = Load("f3_concourse_weave");
            var root = architecture.Find(Group);
            if (!root)
            {
                root = new GameObject(Group).transform;
                root.SetParent(architecture, false);
            }
            var panelKey = root.Find("PanelKey");
            if (!panelKey)
            {
                panelKey = new GameObject("PanelKey").transform;
                panelKey.SetParent(root, false);
                panelKey.gameObject.AddComponent<Light>();
            }
            panelKey.position = new Vector3(4.5f, 4.35f, 10.8f);
            panelKey.LookAt(new Vector3(5, 1.2f, 8));
            var key = panelKey.GetComponent<Light>();
            key.type = LightType.Spot;
            key.intensity = 24;
            key.range = 8;
            key.color = new Color(.94f, .97f, 1);
            key.spotAngle = 85;
            key.innerSpotAngle = 36;
            // Cross-light the register from the arrival bay, not from behind
            // the employee. Keep the four shadow maps on Kristina and the desks.
            var register = root.Find("RegisterWash");
            if (!register)
            {
                register = new GameObject("RegisterWash").transform;
                register.SetParent(root, false);
                register.gameObject.AddComponent<Light>();
            }
            register.position = new Vector3(-3.9f, 3.98f, 16.78f);
            register.LookAt(new Vector3(-5f, 1.3f, 14.4f));
            var wash = register.GetComponent<Light>();
            wash.type = LightType.Spot;
            wash.shadows = LightShadows.None;
            wash.color = new Color(1f, .88f, .72f);
            wash.spotAngle = 49;
            wash.innerSpotAngle = 27;
            wash.range = 6.9f;
            wash.intensity = 22;
            foreach (float z in Centres)
            {
                int bay = (int)(z + 2) / 4;
                var roof = architecture.Cast<Transform>().Single(t =>
                    (t.name == "f3_service_ceiling" || t.name == "f2_ceiling_plain") &&
                    Mathf.Abs(t.position.x) < .01f && Mathf.Abs(t.position.z - z) < .01f);
                var underside = roof.GetComponentInChildren<MeshRenderer>().bounds.min.y;
                float top = roof.position.y - .06f;
                if (underside < 4.50f || underside > 4.75f || Mathf.Abs(top - 4.665f) > .09f)
                    throw new InvalidDataException("Unexpected trading bay height: " + roof.position);
                Place(root, ceiling, "Coffer" + bay, new Vector3(0, 4.665f, z));
                Place(root, textile, "Twill" + bay, new Vector3(0, 0, z));
                // Alternating warm pools on the trading-bank side and neutral light
                // towards the racks. Existing desk and boss keys keep their shadow budget.
                int side = bay % 2 == 0 ? -1 : 1;
                Vector3 source = new Vector3(side * 2.76f, 4.36f, z + side);
                var lamp = root.Find("ConcourseWash" + bay);
                if (!lamp)
                {
                    lamp = new GameObject("ConcourseWash" + bay).transform;
                    lamp.SetParent(root, false);
                    lamp.gameObject.AddComponent<Light>();
                }
                lamp.SetPositionAndRotation(source, Quaternion.LookRotation(new Vector3(side * .52f, 0, z) - source));
                var light = lamp.GetComponent<Light>();
                light.type = LightType.Spot;
                light.shadows = LightShadows.None;
                light.range = 9.5f;
                light.intensity = 24f;
                light.innerSpotAngle = 43;
                light.spotAngle = 99;
                light.color = side < 0 ? new Color(1f, .877f, .736f) : new Color(.93f, .976f, 1);
            }
        }

        // The tall plants define the ends of the paired desks, leaving the
        // access gaps to the exchange, both outer aisles and the rack door clear.
        internal static void TradingGarden(Transform architecture)
        {
            var root = architecture.Find("Desk gardens");
            bool existing = root;
            if (!root)
            {
                root = new GameObject("Desk gardens").transform;
                root.SetParent(architecture, false);
            }
            var finishes = existing ? null : new Floor2PlantDiversityBuilder.PlantFinishes();
            void Pot(float x, float z, float height, float turn)
            {
                string key = height > 1.25f ? "pachira_aquatica_01" : "calathea_orbifolia_01";
                var location = new Vector3(x, 0, z);
                var plant = existing ? root.Cast<Transform>().Single(t => t.name == key &&
                    new Vector2(t.position.x, t.position.z) == new Vector2(x, z)) :
                    Floor2PlantDiversityBuilder.Plant(root, key, location, height, turn, finishes).transform;
                if (!plant.TryGetComponent<CapsuleCollider>(out var pot)) pot = plant.gameObject.AddComponent<CapsuleCollider>();
                var bowl = plant.GetComponent<LODGroup>().GetLODs()[0].renderers.Single(r => r.name == "CeramicPlanter");
                pot.height = bowl.bounds.size.y / plant.lossyScale.y;
                pot.radius = Mathf.Min(.49f * pot.height, bowl.localBounds.extents.x * bowl.transform.lossyScale.x / plant.lossyScale.x);
                pot.center = plant.InverseTransformPoint(bowl.bounds.center);
            }
            // Frame the archive rather than blocking the quote terminal's only approach.
            Pot(-7.54f, 21.77f, 1.82f, 44);
            Pot(-8.27f, 21.34f, .98f, 122);
            Pot(-7.86f, 6.32f, 1.12f, 12);
            Pot(-7.94f, .22f, 1.69f, 196);
            Pot(-12.28f, 13.42f, 1.64f, 82);
            Pot(-22.13f, 12.54f, 1.79f, 249);
            Pot(-22.14f, 11.80f, 1.06f, 140);
        }

        // Rotate desk, brass tent card and interaction volume together. This
        // upgrades the authored desks in place; no orphan prompts in the aisle.
        static void FitServiceWall(Transform architecture)
        {
            var props = architecture.gameObject.scene.GetRootGameObjects().Single(r => r.name == "Floor3_Props").transform;
            if (props.Find("West service wall") is Transform existing)
            {
                StockShelf(existing);
                return;
            }
            var wall = new GameObject("West service wall").transform;
            wall.SetParent(props, false);
            var turn = Quaternion.Euler(0, 90, 0);
            wall.SetPositionAndRotation(new Vector3(-25.26f, 0, -6.5f), turn);
            var finishes = new Floor2PlantDiversityBuilder.PlantFinishes();
            Transform Detail(string model, float x, float y, float z, float yaw = 0)
            {
                string path = "Assets/Models/" + model + ".glb";
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if (!prefab) throw new FileNotFoundException(path);
                var t = ((GameObject)PrefabUtility.InstantiatePrefab(prefab, wall)).transform;
                t.localPosition = new Vector3(x, y, z);
                t.localRotation = Quaternion.Euler(0, yaw, 0);
                PrefabUtility.RecordPrefabInstancePropertyModifications(t);
                return t;
            }
            void Dock(float localX, string kind)
            {
                var old = new Vector3(-22f, 0, -6.5f - localX);
                Transform Find(string name, Vector3 pos) => props.Cast<Transform>().Single(t =>
                    t.name == name && Vector3.Distance(t.position, pos) < .02f);
                var desk = Find("f1_desk_empty", old);
                var sign = props.Find("F3_Supply" + kind);
                var station = props.Find("F3_Supply_" + kind);
                var documents = Find("intake_folders", old + Vector3.up * .76f);
                void DockPart(Transform t, Vector3 offset)
                {
                    t.SetPositionAndRotation(wall.TransformPoint(Vector3.right * localX + offset), turn * t.rotation);
                    PrefabUtility.RecordPrefabInstancePropertyModifications(t);
                }
                DockPart(desk, Vector3.zero);
                DockPart(sign, new Vector3(.26f, .823615f, .294f));
                DockPart(station, new Vector3(0, 0, .56f));
                DockPart(documents, new Vector3(.55f, .751f, -.071f));
                var trigger = station.GetComponent<BoxCollider>();
                trigger.size = new Vector3(1.63f, 1.41f, .67f);
                trigger.center = Vector3.up * .705f;
                var lamp = new GameObject(kind + " wash").AddComponent<Light>();
                lamp.transform.SetParent(wall, false);
                lamp.transform.localPosition = new Vector3(localX, 2.92f, .84f);
                lamp.transform.LookAt(wall.TransformPoint(localX, 1.04f, -.13f));
                lamp.type = LightType.Spot;
                lamp.range = 4.65f;
                lamp.intensity = 11;
                lamp.innerSpotAngle = 53; lamp.spotAngle = 86;
                lamp.color = kind == "Coffee" ? new Color(1f, .83f, .62f) : new Color(.83f, .93f, 1f);
            }

            Dock(-2.5f, "Coffee");
            Dock(2.5f, "ToolSupply");
            for (int i = -3; i <= 3; i += 2)
                Detail("Floor2_CAD/f2_oak_slat_panel", i, 0, -.54f);
            Detail("Environment/prop_coffee_automatic_countertop", -2.96f, .75f, -.044f);
            Detail("Floor1_AAA/Arch_Detail/porcelain_cup", -2.50f, .750f, .038f, 27);
            Detail("Floor2_CAD/f2_matcha_shelf", -2.5f, 1.43f, -.48f);
            Detail("Floor1_AAA/f1_prop_toolbox", 2.03f, .75f, -.048f, 9);
            Detail("Floor1_AAA/f1_pc_tower", 2.53f, .75f, -.036f);
            var cabinet = Detail("Floor2_CAD/f2_credenza", 0, 0, -.18f);
            var body = cabinet.gameObject.AddComponent<BoxCollider>();
            body.center = new Vector3(0, .51f, 0);
            body.size = new Vector3(2.45f, 1.02f, .52f);
            Floor2PlantDiversityBuilder.Plant(wall, "potted_plant_04",
                wall.TransformPoint(-.81f, 1.025f, -.19f), .31f, 36, finishes);
            var cart = Detail("Environment/prop_server_cart", 4.15f, 0, .12f, -21);
            body = cart.gameObject.AddComponent<BoxCollider>();
            body.center = new Vector3(0, .48f, 0);
            body.size = new Vector3(.79f, .96f, .51f);
            StockShelf(wall);
        }

        static void StockShelf(Transform wall)
        {
            if (wall.Find("Tea service")) return;
            var shelf = wall.Find("f2_matcha_shelf");
            shelf.localPosition = new Vector3(-2.50f, 1.43f, -.48f);
            PrefabUtility.RecordPrefabInstancePropertyModifications(shelf);
            var cup = wall.Find("porcelain_cup");
            cup.localPosition = new Vector3(-2.50f, .750f, .038f);
            PrefabUtility.RecordPrefabInstancePropertyModifications(cup);
            var root = new GameObject("Tea service").transform;
            root.SetParent(wall, false);
            root.localPosition = shelf.localPosition;
            // Measured oak shelf tops. The trays are 26 cm deep on a 28 cm lip.
            void Put(string model, float x, float y, float yaw)
            {
                var asset = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Models/" + model + ".glb");
                var item = ((GameObject)PrefabUtility.InstantiatePrefab(asset, root)).transform;
                item.localPosition = new Vector3(x, y, .128f);
                item.localRotation = Quaternion.Euler(0, yaw, 0);
                PrefabUtility.RecordPrefabInstancePropertyModifications(item);
            }
            Put("Floor2_CAD/f2_matcha_set", .65f, .1375f, 0);
            for (int i = 0; i < 4; i++)
                Put("Floor1_AAA/Arch_Detail/porcelain_cup", -.82f + i * .17f, .1375f, 17f * i);
            Put("Floor2_CAD/f2_matcha_set", -.37f, .6775f, 180);
            Floor2PlantDiversityBuilder.Plant(root, "potted_plant_04",
                root.TransformPoint(.86f, .6775f, .13f), .265f, 145, new Floor2PlantDiversityBuilder.PlantFinishes());
        }

        static GameObject Load(string name)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(Directory + name + ".glb");
            if (!prefab || prefab.GetComponentInChildren<Collider>()) throw new InvalidDataException(name);
            return prefab;
        }

        static void Place(Transform parent, GameObject prefab, string name, Vector3 position)
        {
            var part = parent.Find(name);
            if (!part)
            {
                part = ((GameObject)PrefabUtility.InstantiatePrefab(prefab, parent)).transform;
                part.name = name;
            }
            part.position = position;
            PrefabUtility.RecordPrefabInstancePropertyModifications(part);
        }

        public static void Refresh()
        {
            if (!Application.isBatchMode || Application.isPlaying ||
                Environment.GetEnvironmentVariable("HTVC_AGENT_REVIEW") != "1")
                throw new InvalidOperationException("Run the concourse refresh in a muted review session.");
            AudioListener.volume = 0f;
            var scene = EditorSceneManager.OpenScene(ScenePath);
            Transform Architecture() => scene.GetRootGameObjects().Single(o => o.name == "Floor3_Architecture").transform;
            foreach (var light in scene.GetRootGameObjects().SelectMany(o => o.GetComponentsInChildren<Light>(true))
                         .Where(l => l.name == "TradingAisleCove"))
            {
                light.transform.LookAt(new Vector3(-5.1f, .7f, light.transform.position.z));
                light.color = new Color(1f, .93f, .82f);
                light.intensity = 16f;
                light.range = 8f;
                light.spotAngle = 106;
                light.innerSpotAngle = 106 * .62f;
            }
            Apply(Architecture());
            if (!EditorSceneManager.SaveScene(scene)) throw new IOException(ScenePath);
            scene = EditorSceneManager.OpenScene(ScenePath);
            Transform hall = Architecture().Find(Group);
            if (hall.childCount != Centres.Length * 3 + 2 || hall.GetComponentsInChildren<Collider>().Length != 0 ||
                hall.GetComponentsInChildren<MeshRenderer>().Length != Centres.Length * 2 ||
                hall.GetComponentsInChildren<Light>().Length != Centres.Length + 2)
                throw new InvalidDataException("Concourse verification failed.");
            Debug.Log("[Concourse] Six illuminated bays verified");
        }
    }
}
#endif
