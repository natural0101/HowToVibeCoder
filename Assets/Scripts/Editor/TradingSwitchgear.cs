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
    // Dress only the four working cabinets. The service row uses the same shell.
    // Keep these inserts on the fixed cabinets, never on a consumed pickup.
    public static class TradingSwitchgear
    {
        internal static void Fit(Transform props, bool verifyOnly = false)
        {
            var shells = props.Cast<Transform>().Where(t => t.name == "f3_power_cabinet").ToArray();
            int found = 0;
            foreach (var station in props.GetComponentsInChildren<Floor3Station>(true))
            {
                bool master = station.Kind == Floor3StationKind.PowerPanel;
                if (!master && station.Kind != Floor3StationKind.GpuFuse) continue;
                var shell = shells.Single(t => (t.position - station.transform.position).sqrMagnitude < .32f);
                string id = master ? "f3_switch_bank" : "f3_fuse_cradle";
                var cad = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Models/Floor3_CAD/" + id + ".glb");
                if (!cad || cad.GetComponentInChildren<Collider>()) throw new InvalidDataException(id);
                var child = shell.Find(id);
                if (!child && !verifyOnly)
                {
                    var model = (GameObject)PrefabUtility.InstantiatePrefab(cad, shell);
                    model.name = id;
                    child = model.transform;
                    child.localPosition = Vector3.zero;
                    child.localRotation = Quaternion.identity;
                    PrefabUtility.RecordPrefabInstancePropertyModifications(child);
                }
                if (!child || !child.gameObject.activeSelf || child.localPosition.sqrMagnitude > .000001f ||
                    Quaternion.Angle(child.rotation, shell.rotation) > .01f || child.lossyScale != Vector3.one ||
                    child.GetComponentInChildren<Collider>() || shell.IsChildOf(station.transform) ||
                    PrefabUtility.GetCorrespondingObjectFromSource(child.gameObject) != cad)
                    throw new InvalidDataException("Misaligned panel: " + id);
                if (Vector3.Dot(shell.forward, station.transform.position - shell.position) < .29f)
                    throw new InvalidDataException("Panel faces away from " + station.name);
                found++;
            }
            if (found != 4) throw new InvalidDataException("Expected four stations, found " + found);
        }

        public static void Refresh()
        {
            if (Application.isPlaying) throw new InvalidOperationException("Edit Mode only");
            AudioListener.volume = 0f;
            const string path = UpperFloorSceneBuilder.Floor3Path;
            Transform Open() => EditorSceneManager.OpenScene(path).GetRootGameObjects()
                .Single(x => x.name == "Floor3_Props").transform;
            var props = Open();
            Fit(props);
            EditorSceneManager.MarkSceneDirty(props.gameObject.scene);
            if (!EditorSceneManager.SaveScene(props.gameObject.scene)) throw new IOException(path);
            Fit(Open(), true);
            Debug.Log("TRADING_SWITCHGEAR_OK");
        }
    }
}
#endif
