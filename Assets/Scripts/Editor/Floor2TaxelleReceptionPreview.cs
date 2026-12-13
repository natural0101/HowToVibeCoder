#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using HowToVibeCoder.Floor2;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace HowToVibeCoder.Editor
{
    /// <summary>Explicit, reversible preview in the already-loaded Floor2 scene. Never saves or rebuilds.</summary>
    public static class Floor2TaxelleReceptionPreview
    {
        const string RootName = "F2_TaxelleReceptionPreview";
        const string Assets = "Assets/Models/Floor2_Taxelle/";
        static readonly string[] Required = {"f2_taxelle_felt_arch", "f2_taxelle_reception_counter", "f2_taxelle_side_table", "f2_taxelle_document_cabinet", "f2_taxelle_floor_lamp"};
        static readonly Vector3 Briefing = new(-12,0,9), Intake = new(-10,0,8), Alisa = new(-12,0,11.6f);

        public static string Preview(string chairAssetPath = null)
        {
            var scene = SceneManager.GetActiveScene();
            if (Application.isPlaying || scene.path != Floor2SceneBuilder.ScenePath) throw new InvalidOperationException("Load Floor2_HR outside Play first.");
            if (Application.isBatchMode) AudioListener.volume = 0f;
            var built = scene.GetRootGameObjects().SingleOrDefault(go => go.name == RootName);
            if (built && built.transform.Find("f2_taxelle_felt_arch"))
                throw new InvalidOperationException("A Taxelle preview already exists. Undo that operation before another preview.");
            foreach (string id in Required)
                if (!AssetDatabase.LoadAssetAtPath<GameObject>(Assets+id+".glb")) throw new FileNotFoundException(Assets+id+".glb");
            GameObject chair = string.IsNullOrEmpty(chairAssetPath) ? null : AssetDatabase.LoadAssetAtPath<GameObject>(chairAssetPath);
            if (!string.IsNullOrEmpty(chairAssetPath) && !chair) throw new FileNotFoundException(chairAssetPath);
            var stations = Object.FindObjectsByType<Floor2InteractableStation>(FindObjectsInactive.Include,FindObjectsSortMode.None).Where(s=>s.gameObject.scene==scene).ToArray();
            var before = stations.ToDictionary(s=>s, s=>(s.transform.position,s.Kind,s.StationId));
            if (!built)
            {
                CheckStation(stations,Floor2StationKind.Briefing,Briefing);
                CheckStation(stations,Floor2StationKind.Intake,Intake);
            }
            else TaxelleIntake.Verify(scene);
            var expected = built ? TaxelleIntake.Actor : Alisa;
            var alisa = Exact("f2_hr_alisa",expected,.30f);
            if (Mathf.Abs(alisa.transform.position.x-expected.x)>.05f || Mathf.Abs(alisa.transform.position.z-expected.z)>.05f) throw new InvalidOperationException("Alisa moved; re-evaluate composition first.");
            var alisaPosition=alisa.transform.position;
            var counter=Exact("f2_intake_desk",new Vector3(-12,0,10));
            var namePlate=Exact("F2_AlisaName",built ? TaxelleIntake.Plate : new Vector3(-12,1.1492963f,9.25f),.01f);
            if (counter.GetComponents<BoxCollider>().Length!=3) throw new InvalidOperationException("Expected three existing counter collision sections.");
            var cabinets=new[]{Exact("f2_credenza",new Vector3(-13,0,4.48f)),Exact("f2_credenza",new Vector3(-10.4f,0,4.48f))};
            var shelves=new[]{Exact("f2_matcha_shelf",new Vector3(-13,1.10f,4.32f)),Exact("f2_matcha_shelf",new Vector3(-10.4f,1.10f,4.32f))};
            // Verify every exact target before the first mutation. No room-wide object-name deletion.
            var clutter=new[]{Exact("f2_lounge_sofa",new Vector3(-5.05f,0,13)),Exact("f2_low_table",new Vector3(-6.55f,0,13)),Exact("intake_folders",new Vector3(-6.55f,.435f,13)),Exact("f2_laptop",new Vector3(-6.55f,.435f,13.2f),.15f)};
            Undo.IncrementCurrentGroup(); int undo=Undo.GetCurrentGroup(); Undo.SetCurrentGroupName("Preview Taxelle reception");
            try
            {
                var root=built ? built : new GameObject(RootName);
                if (!built) Undo.RegisterCreatedObjectUndo(root,"Create reception preview");
                foreach(var go in new[]{counter}.Concat(cabinets).Concat(shelves)) HideRenderers(go);
                foreach(var go in clutter) { Undo.RecordObject(go,"Hide replaced waiting furniture"); go.SetActive(false); }
                // The old desk was deeper at its centre. Seat the existing label on the new top.
                if (!built)
                {
                    Undo.RecordObject(namePlate.transform,"Seat Alisa nameplate on new counter");
                    namePlate.transform.position+=Vector3.forward*.28f;
                    Model("f2_taxelle_reception_counter",new Vector3(-12,0,10),180,root.transform);
                }
                // Existing counter / storage colliders remain, as do all original stations, documents and terminal.
                BuildDeskProps(root.transform);
                LightReception(root.transform);
                Model("f2_taxelle_felt_arch",new Vector3(-7.3f,.025f,4.13f),0,root.transform);
                Model("f2_taxelle_document_cabinet",new Vector3(-13,0,4.48f),0,root.transform);
                Model("f2_taxelle_document_cabinet",new Vector3(-10.4f,0,4.48f),0,root.transform);
                var table=Model("f2_taxelle_side_table",new Vector3(-7.3f,.020f,5.45f),0,root.transform); Solid(table,new Vector3(.49f,.555f,.41f),new Vector3(0,.2775f,0));
                Model("f2_taxelle_floor_lamp",new Vector3(-8.85f,.020f,4.65f),0,root.transform);
                foreach(var p in new[]{new Vector3(-8.1f,0,5.10f),new Vector3(-6.5f,0,5.10f)})
                {
                    var anchor=new GameObject(p.x < -7.3f ? "TaxelleChair_Left" : "TaxelleChair_Right");Undo.RegisterCreatedObjectUndo(anchor,"Create chair anchor");anchor.transform.SetParent(root.transform,false);anchor.transform.position=p;
                    anchor.transform.rotation=Quaternion.Euler(0,p.x < -7.3f ? 12 : -12,0);
                    if (!chair) continue; // An explicit empty anchor, never a placeholder cube/old sofa.
                    var go = Place(chair, anchor.transform);
                    var renderers = go.GetComponentsInChildren<Renderer>().Where(r => r.enabled).ToArray();
                    var bounds = Floor2CloudChairBuilder.ChairBoundsInAnchor(renderers, anchor.transform);
                    var lift = Vector3.up * (.02f - bounds.min.y);
                    go.transform.localPosition += lift;
                    Solid(anchor, bounds.size, bounds.center + lift);
                }
                foreach(var pair in before)
                    if (!pair.Key || pair.Key.transform.position!=pair.Value.Item1 || pair.Key.Kind!=pair.Value.Item2 || pair.Key.StationId!=pair.Value.Item3)
                        throw new InvalidOperationException("A quest station changed during preview.");
                if(alisa.transform.position!=alisaPosition) throw new InvalidOperationException("Alisa moved during preview.");
                FramePreview(root);
                Undo.CollapseUndoOperations(undo);
                return chair ? "Taxelle reception staged in loaded scene; all quest stations and Alisa preserved; scene NOT saved." : "Architecture-only preview staged; chair anchors EMPTY pending authored model; scene NOT saved.";
            }
            catch { Undo.RevertAllDownToGroup(undo); throw; }
        }

        static void Beam(Transform parent, string id, Vector3 pos, Vector3 target, Color color, float power, float radius, float cone)
        {
            var socket = parent.Find(id);
            if (!socket) { socket = new GameObject(id).transform; socket.SetParent(parent, false); }
            socket.position = pos;
            socket.rotation = Quaternion.LookRotation(target - pos);
            if (!socket.TryGetComponent<Light>(out var light)) light = socket.gameObject.AddComponent<Light>();
            light.type = LightType.Spot;
            light.shadows = LightShadows.None;
            light.color = color;
            light.range = radius;
            light.intensity = power;
            light.spotAngle = cone;
            light.innerSpotAngle = cone * .48f;
        }

        // The lens and local bounce follow the island; aisle, archive and waiting
        // spots belong to the room and must keep their world-space aim.
        internal static void LightIsland(Transform parent)
        {
            var counter = parent.Find("f2_taxelle_reception_counter");
            var mount = counter.rotation * Quaternion.Euler(0, -180f, 0);
            Vector3 At(Vector3 source) => counter.position + mount * (source - TaxelleIntake.Pivot);
            void Pool(string id, Vector3 pos, Vector3 target, Color color, float power, float radius, float cone) =>
                Beam(parent, id, At(pos), At(target), color, power, radius, cone);
            Pool("Reception_Counter", new Vector3(-12.4f, 4.1f, 8.6f), new Vector3(-12.7f, 1f, 11.6f),
                new Color(1f, .94f, .86f), 18f, 7.6f, 106f);
            Pool("Reception_Front", new Vector3(-12f, 2.64f, 9.93f), new Vector3(-12f, 1.52f, 11.8f),
                new Color(1f, .925f, .86f), 6f, 4.7f, 115f);
            Pool("Reception_SoftCeiling", new Vector3(-11.85f, 2.87f, 9.3f), new Vector3(-11.85f, 4.3f, 9.3f),
                new Color(1f, .92f, .83f), 1.4f, 8f, 164f);
            var halo = parent.Find("f2_halo");
            if (!halo) halo = Model("f2_halo", counter.position, 0, parent).transform;
            halo.SetPositionAndRotation(counter.position + Vector3.up * 2.71f, mount);
            if (PrefabUtility.IsPartOfPrefabInstance(halo))
                PrefabUtility.RecordPrefabInstancePropertyModifications(halo);
        }

        internal static void LightReception(Transform parent)
        {
            LightIsland(parent);
            Beam(parent, "Reception_Aisle", new Vector3(-9.4f, 4.1f, 11.2f), new Vector3(-10f, 0f, 8.4f),
                new Color(.93f, .97f, 1f), 14f, 7f, 116f);
            Beam(parent, "Reception_Records", new Vector3(-16.5f, 4.1f, 9.5f), new Vector3(-16f, 1.1f, 12.5f),
                new Color(1f, .94f, .86f), 19f, 7.2f, 118f);
            Beam(parent, "Reception_Waiting", new Vector3(-8.85f, 1.65f, 4.65f), new Vector3(-7.3f, .48f, 5.2f),
                new Color(1f, .84f, .64f), 2f, 3.6f, 128f);
            Beam(parent, "Reception_Oak", new Vector3(-12.84f, 4.12f, 15.75f), new Vector3(-12.84f, 1.72f, 17.81f),
                new Color(1f, .85f, .71f), 25f, 6.8f, 112f);
            Beam(parent, "Reception_Arch", new Vector3(-8.5f, 4.14f, 6.35f), new Vector3(-7.7f, 1.48f, 4.2f),
                new Color(1f, .96f, .91f), 19f, 6f, 100f);
            Beam(parent, "Reception_Documents", new Vector3(-12.25f, 4.14f, 6.6f), new Vector3(-11.8f, 1.35f, 4.5f),
                new Color(1f, .96f, .9f), 18f, 6f, 108f);
            Beam(parent, "Reception_Archive", new Vector3(-19f, 4.2f, 10.1f), new Vector3(-20f, 1.35f, 12.35f),
                new Color(.93f, .97f, 1f), 19f, 7.5f, 116f);
            Beam(parent, "Reception_Matcha", new Vector3(-19.1f, 3.78f, 10.86f), new Vector3(-18.15f, .85f, 8.82f),
                new Color(1f, .89f, .74f), 18f, 6.5f, 97f);
            Beam(parent, "Reception_Files", new Vector3(-19.6f, 3.52f, 11.6f), new Vector3(-20f, 1.36f, 14.8f),
                new Color(1f, .945f, .86f), 31f, 8.6f, 102f);
            Beam(parent, "Reception_Stone", new Vector3(-21f, 3.6f, 10.4f), new Vector3(-23.8f, 1.32f, 10.4f),
                new Color(1f, .93f, .83f), 18f, 7.2f, 105f);
            Beam(parent, "Reception_FilingFront", new Vector3(-15.65f, 3.75f, -1.1f), new Vector3(-15.6f, .96f, -4f),
                new Color(1f, .95f, .87f), 19f, 8f, 110f);
            Beam(parent, "Reception_FilingRear", new Vector3(-18.5f, 3.75f, -14.9f), new Vector3(-18.5f, 1f, -18f),
                new Color(1f, .95f, .87f), 19f, 8f, 110f);
        }

        // The fitout exists already in the authored scene. Update its fixtures
        // without rebuilding the bake, the layout or the quest stations.
        public static void RefreshReceptionLights()
        {
            if (!Application.isBatchMode || Application.isPlaying)
                throw new InvalidOperationException("Run the reception refresh in a clean batch session.");
            AudioListener.volume = 0f;
            var scene = UnityEditor.SceneManagement.EditorSceneManager.OpenScene(Floor2SceneBuilder.ScenePath);
            var parent = scene.GetRootGameObjects().Single(go => go.name == RootName);
            LightReception(parent.transform);
            Floor2StanleyBakeOverhaul.RefreshWaitingSeats(scene.GetRootGameObjects().Single(go => go.name == "Floor2_HR_Props"));
            OfficeGrounding.Bake(scene, 2);
            if (!UnityEditor.SceneManagement.EditorSceneManager.SaveScene(scene))
                throw new IOException("Unable to save reception lighting");
            Debug.Log("[Reception] Saved local lighting");
        }

        // The visitor signs at the front; Alisa's phone and call log sit on the right return.
        internal static void BuildDeskProps(Transform parent)
        {
            const string groupName = "ReceptionCallStation";
            bool stagingPreview = parent.name == RootName;
            string otherRootName = stagingPreview ? "F2_ArrivalAndWaiting" : RootName;
            var other = parent.gameObject.scene.GetRootGameObjects().SingleOrDefault(go => go.name == otherRootName);
            var existing = other ? other.transform.Find(groupName) : null;
            float top = stagingPreview || other != null ? 1.095f : 1.09f;
            var island = stagingPreview ? parent : other ? other.transform : null;
            var counter = island ? island.Find("f2_taxelle_reception_counter") : null;
            var heading = counter ? counter.rotation * Quaternion.Euler(0, -180, 0) : Quaternion.identity;
            var origin = new Vector3(-12f, top, 10f);
            if (existing)
            {
                if (stagingPreview)
                {
                    Undo.RecordObject(existing, "Seat call station on Taxelle counter");
                    existing.SetPositionAndRotation(origin, heading);
                }
                return;
            }

            var group = new GameObject(groupName).transform;
            group.SetParent(parent, false);
            group.SetPositionAndRotation(origin, heading);
            if (stagingPreview) Undo.RegisterCreatedObjectUndo(group.gameObject, "Create reception call station");
            DeskProp(group, "f1_prop_desk_phone", new Vector3(1.46f, 0, .315f), -84f, stagingPreview);
            DeskProp(group, "Arch_Detail/spiral_ledger", new Vector3(1.32f, 0, .055f), -9f, stagingPreview);
        }

        static void DeskProp(Transform group, string asset, Vector3 offset, float yaw, bool recordUndo)
        {
            string path = "Assets/Models/Floor1_AAA/" + asset + ".glb";
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (!prefab) throw new FileNotFoundException(path);
            var prop = Place(prefab, group, recordUndo);
            prop.name = Path.GetFileName(asset);
            prop.transform.SetLocalPositionAndRotation(offset, Quaternion.Euler(0, yaw, 0));
            PrefabUtility.RecordPrefabInstancePropertyModifications(prop.transform);
        }

        static void CheckStation(Floor2InteractableStation[] all,Floor2StationKind kind,Vector3 position)
        { var found=all.Where(s=>s.Kind==kind).ToArray(); if(found.Length!=1 || Vector3.Distance(found[0].transform.position,position)>.02f)throw new InvalidOperationException("Unexpected "+kind+" station position"); }
        static GameObject Exact(string name,Vector3 position,float tolerance=.03f)
        { var scene=SceneManager.GetActiveScene();var hits=Object.FindObjectsByType<Transform>(FindObjectsInactive.Include,FindObjectsSortMode.None).Where(t=>t.gameObject.scene==scene && t.name==name && Vector3.Distance(t.position,position)<tolerance).ToArray();if(hits.Length!=1)throw new InvalidOperationException("Expected unique "+name+" at "+position+", got "+hits.Length);return hits[0].gameObject; }
        static void HideRenderers(GameObject go)
        { foreach(var r in go.GetComponentsInChildren<Renderer>(true)){Undo.RecordObject(r,"Replace legacy reception visual");r.enabled=false;} }
        static GameObject Model(string id,Vector3 p,float yaw,Transform root)
        {
            var go = Place(AssetDatabase.LoadAssetAtPath<GameObject>(Assets+id+".glb"), root);
            go.name = id;
            go.transform.SetPositionAndRotation(p, Quaternion.Euler(0,yaw,0));
            return go;
        }
        static GameObject Place(GameObject prefab, Transform parent, bool recordUndo = true)
        {
            var go = PrefabUtility.InstantiatePrefab(prefab, parent) as GameObject;
            if (!go) throw new InvalidOperationException("Cannot place reception prefab: " + prefab.name);
            if (recordUndo) Undo.RegisterCreatedObjectUndo(go, "Place reception model");
            if (!go.activeInHierarchy || !go.GetComponentsInChildren<Renderer>().Any(r => r.enabled))
                throw new InvalidOperationException("Reception model has no visible renderer: " + prefab.name);
            return go;
        }
        static void Solid(GameObject go,Vector3 size,Vector3 center)
        { var c=Undo.AddComponent<BoxCollider>(go);c.size=size;c.center=center; }
        // The saved floor already contains the preview. Inspect it without staging another copy.
        [MenuItem("HowToVibeCoder/Frame Floor 2 Reception Preview")]
        static void FrameExistingPreview()
        {
            var scene = SceneManager.GetActiveScene();
            if (Application.isPlaying || scene.path != Floor2SceneBuilder.ScenePath) return;
            var root = scene.GetRootGameObjects().SingleOrDefault(go => go.name == RootName);
            if (root && root.activeInHierarchy) FramePreview(root);
        }

        static void FramePreview(GameObject root)
        {
            var view = Application.isBatchMode ? null : SceneView.lastActiveSceneView;
            if (!view) return;
            var bounds = new Bounds();
            bool found = false;
            foreach (var renderer in root.GetComponentsInChildren<Renderer>())
            {
                if (!renderer.enabled) continue;
                var part = renderer.bounds;
                if (!float.IsFinite(part.min.sqrMagnitude) || !float.IsFinite(part.max.sqrMagnitude))
                    throw new InvalidOperationException("Invalid reception bounds: " + renderer.name);
                if (part.size == Vector3.zero) continue;
                if (found) bounds.Encapsulate(part);
                else bounds = part;
                found = true;
            }
            if (!found) throw new InvalidOperationException("Reception preview has no visible geometry to frame.");
            view.Frame(bounds, true);
        }
    }
}
#endif
