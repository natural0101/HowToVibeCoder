#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace HowToVibeCoder.Editor
{
    internal static class TradingRackService
    {
        // The four submerged shaft racks deliberately remain open. No covers on
        // their probes, no duplicated station triggers, no extra collision.
        internal static void Fit(Transform props, bool verifyOnly = false)
        {
            const string id = "f3_rack_service_skin";
            var module = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Models/Floor3_CAD/" + id + ".glb");
            if (!module || module.GetComponentInChildren<Collider>()) throw new InvalidDataException(id);
            int count = 0;
            foreach (Transform rack in props)
            {
                if (rack.name != "f3_gpu_rack") continue;
                var child = rack.Find(id);
                if (!rack.TryGetComponent<BoxCollider>(out var box))
                {
                    if (child) throw new InvalidDataException("Shrouded shaft rack");
                    continue;
                }
                if (!child && !verifyOnly)
                {
                    child = ((GameObject)PrefabUtility.InstantiatePrefab(module, rack)).transform;
                    child.name = id;
                    child.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
                    PrefabUtility.RecordPrefabInstancePropertyModifications(child);
                }
                if (!child || !child.gameObject.activeSelf || child.localPosition != Vector3.zero ||
                    child.localRotation != Quaternion.identity || child.lossyScale != Vector3.one ||
                    child.GetComponentInChildren<Collider>() || rack.position.y != 0 ||
                    PrefabUtility.GetCorrespondingObjectFromSource(child.gameObject) != module)
                    throw new InvalidDataException("Service cover at " + rack.position);

                var enclosure = new Bounds(box.center, box.size + .001f * Vector3.one);
                var mesh = child.GetComponentsInChildren<MeshRenderer>().Single().localBounds;
                if (!enclosure.Contains(mesh.min) || !enclosure.Contains(mesh.max))
                    throw new InvalidDataException($"Cover {mesh} exceeds rack {enclosure}");
                count++;
            }
            if (count != 16) throw new InvalidDataException("Expected 16 racks, found " + count);
        }
    }
}
#endif
