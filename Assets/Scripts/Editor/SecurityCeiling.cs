#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace HowToVibeCoder.Editor
{
    // Install pairs of acoustic rafts below the original roof. Do not replace
    // the service tiles: the passage light sources are registered to their lenses.
    public static class SecurityCeiling
    {
        const string Group = "SecurityAcousticRafts";
        const string Asset = "Assets/Models/Floor4_CAD/f4_security_raft.glb";
        static readonly int[] Centres = { 18, 14, 10, 6, 2, -2, -6 };

        static void Require(bool condition, string reason)
        {
            if (!condition) throw new InvalidDataException("Security ceiling: " + reason);
        }

        static Vector3 Soffit(Transform architecture, int z)
        {
            // Both the plain and service slabs are 120 mm thick. Renderer bounds
            // on a service slab also include the lower air grille, so use the
            // two plain neighbouring undersides to determine the mounting plane.
            Transform Tile(int x) => architecture.Cast<Transform>().Single(t =>
                (t.name == "f2_ceiling_plain" || t.name == "f4_service_ceiling") &&
                Mathf.Abs(t.position.x - x) < .001f && Mathf.Abs(t.position.z - z) < .001f);
            var centre = Tile(0);
            float left = Tile(-4).GetComponentInChildren<MeshRenderer>().bounds.min.y;
            float right = Tile(4).GetComponentInChildren<MeshRenderer>().bounds.min.y;
            Require(Mathf.Abs(left - right) < .001f && Mathf.Abs(left - 7.14f) < .001f &&
                Mathf.Abs(centre.position.y - left - .06f) < .001f, "unexpected roof at " + z);
            return new Vector3(0, left, z);
        }

        internal static void Apply(Transform architecture)
        {
            Require(!Application.isPlaying && architecture.name == "Floor4_Architecture", "invalid target");
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(Asset);
            Require(model && !model.GetComponentInChildren<Collider>(true) &&
                !model.GetComponentInChildren<Light>(true), "expected a decorative prefab");
            var anchors = Centres.Select(z => Soffit(architecture, z)).ToArray();
            var group = architecture.Find(Group);
            if (!group)
            {
                group = new GameObject(Group).transform;
                group.SetParent(architecture, false);
            }
            for (int i = 0; i < anchors.Length; i++)
            {
                string name = "Raft" + i;
                var part = group.Find(name);
                if (!part)
                {
                    part = ((GameObject)PrefabUtility.InstantiatePrefab(model, group)).transform;
                    part.name = name;
                }
                part.SetPositionAndRotation(anchors[i], Quaternion.identity);
                PrefabUtility.RecordPrefabInstancePropertyModifications(part);
                var body = part.GetComponentsInChildren<MeshRenderer>().Single();
                body.shadowCastingMode = ShadowCastingMode.Off;
                PrefabUtility.RecordPrefabInstancePropertyModifications(body);
            }
            Verify(architecture);
        }

        static void Verify(Transform architecture)
        {
            var group = architecture.Find(Group);
            Require(group && group.childCount == Centres.Length &&
                !group.GetComponentInChildren<Collider>(true) && !group.GetComponentInChildren<Light>(true),
                "unexpected components");
            for (int i = 0; i < Centres.Length; i++)
            {
                var part = group.Find("Raft" + i);
                var anchor = Soffit(architecture, Centres[i]);
                Require(part && PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(part) == Asset &&
                    Vector3.Distance(part.position, anchor) < .001f, "misplaced bay " + i);
                var body = part.GetComponentsInChildren<MeshRenderer>().Single();
                var b = body.bounds;
                // Gate glazing reaches 6.60 m. Preserve the head clearance,
                // clear the east roof lantern and avoid casting onto the signage.
                Require(body.shadowCastingMode == ShadowCastingMode.Off &&
                    body.sharedMaterials.Any(m => m && m.name == "Prismatic recessed lens") &&
                    Mathf.Abs(b.max.y - anchor.y) < .002f && Mathf.Abs(b.min.y - 6.892f) < .002f &&
                    Mathf.Abs(b.size.x - 11.96f) < .002f && Mathf.Abs(b.size.z - 3.996f) < .002f,
                    "invalid finish or clearance at " + Centres[i]);
            }
        }

        public static void Refresh()
        {
            Require(Application.isBatchMode && !Application.isPlaying &&
                Environment.GetEnvironmentVariable("HTVC_AGENT_REVIEW") == "1", "muted batch session required");
            AudioListener.volume = 0;
            for (int i = 0; i < SceneManager.sceneCount; i++)
                Require(!SceneManager.GetSceneAt(i).isDirty, "unsaved editor scene");
            const string path = UpperFloorSceneBuilder.Floor4Path;
            Transform Open() => EditorSceneManager.OpenScene(path).GetRootGameObjects()
                .Single(o => o.name == "Floor4_Architecture").transform;
            var root = Open();
            Apply(root);
            EditorSceneManager.MarkSceneDirty(root.gameObject.scene);
            Require(EditorSceneManager.SaveScene(root.gameObject.scene), "save failed");
            Verify(Open());
            Debug.Log("SECURITY_CEILING_OK: seven paired rafts; 292 mm glass head clearance");
        }
    }
}
#endif
