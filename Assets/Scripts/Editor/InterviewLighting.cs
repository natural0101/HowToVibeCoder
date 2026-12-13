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
    // Both wings have long, double-sided shells and shared plaster, trim and baseboard UVs.
    // Sample the occupied room, not the centre of a solid wall.
    public static class InterviewLighting
    {
        const string Sample = "Interview light sample";
        internal static bool UsesRoomSample(MeshRenderer renderer) =>
            renderer.probeAnchor && renderer.probeAnchor.name == Sample;

        static MeshRenderer[] Walls(Scene scene)
        {
            var shell = scene.GetRootGameObjects().Single(r => r.name == "Floor2_HR_Architecture");
            var walls = shell.GetComponentsInChildren<MeshRenderer>().Where(r =>
                r.name == "f2_wall_panel" && r.bounds.size.x > r.bounds.size.z &&
                ((r.bounds.min.x > 3.9f && (Mathf.Abs(r.transform.position.z + 10) < .01f ||
                                           Mathf.Abs(r.transform.position.z - 2) < .01f)) ||
                 (r.bounds.max.x < -3.9f && Mathf.Abs(r.transform.position.z - 4) < .01f))).ToArray();
            if (walls.Length != 6 || walls.Count(r => r.bounds.center.x < 0) != 2)
                throw new InvalidDataException("Unexpected interview and archive partition layout");
            return walls;
        }

        internal static void Fit(Scene scene)
        {
            foreach (var original in Walls(scene))
            {
                var panel = original.transform;
                var go = panel.gameObject;
                var anchor = panel.Find(Sample);
                if (!anchor)
                {
                    anchor = new GameObject(Sample).transform;
                    anchor.SetParent(panel, false);
                }
                float roomZ = panel.position.z + (panel.position.z < 0 ? 1.2f : -1.2f);
                anchor.position = new Vector3(original.bounds.center.x, 1.85f, roomZ);
                var renderer = original;
                // Existing lighting data binds by renderer ID on reopen. Replacing only the
                // stale binding leaves the imported mesh, finishes and collision object intact.
                if (original.lightmapIndex >= 0 && original.lightmapIndex < LightmapSettings.lightmaps.Length)
                {
                    var finishes = original.sharedMaterials;
                    var shadows = original.shadowCastingMode;
                    var receive = original.receiveShadows;
                    UnityEngine.Object.DestroyImmediate(original);
                    renderer = go.AddComponent<MeshRenderer>();
                    renderer.sharedMaterials = finishes;
                    renderer.shadowCastingMode = shadows;
                    renderer.receiveShadows = receive;
                }
                renderer.probeAnchor = anchor;
                renderer.realtimeLightmapIndex = -1;
                Floor2StanleyBakeOverhaul.UseBakedProbes(renderer);
            }
        }

        static void Verify(Scene scene)
        {
            foreach (var wall in Walls(scene))
                if (wall.receiveGI != ReceiveGI.LightProbes || wall.lightProbeUsage != LightProbeUsage.BlendProbes ||
                    !wall.probeAnchor || wall.probeAnchor.name != Sample || wall.sharedMaterials.Length != 3 ||
                    (wall.lightmapIndex >= 0 && wall.lightmapIndex < LightmapSettings.lightmaps.Length))
                    throw new InvalidDataException("Wrong wall lighting: " + wall.transform.position);
        }

        public static void Refresh()
        {
            if (!Application.isBatchMode || Application.isPlaying ||
                Environment.GetEnvironmentVariable("HTVC_AGENT_REVIEW") != "1")
                throw new InvalidOperationException("Muted batch only");
            AudioListener.volume = 0;
            for (int i = 0; i < SceneManager.sceneCount; i++)
                if (SceneManager.GetSceneAt(i).isDirty) throw new InvalidOperationException("Unsaved changes");
            var scene = EditorSceneManager.OpenScene(Floor2SceneBuilder.ScenePath);
            Fit(scene);
            Verify(scene);
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene)) throw new IOException(scene.path);
            Verify(EditorSceneManager.OpenScene(Floor2SceneBuilder.ScenePath));
            Debug.Log("INTERVIEW_LIGHT_OK");
        }
    }
}
#endif
