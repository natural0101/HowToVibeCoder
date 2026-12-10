#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace HowToVibeCoder.Editor
{
    /// <summary>
    /// Rolls out the $0 "The Stanley Parable: Ultra Deluxe" visual standard
    /// (2K PBR material refinement, downward Baked Area Lights, Baked ReflectionProbes,
    /// LightProbeGroup, SMAA High, and Progressive GPU Lightmap Baking) to Floors 1, 3, and 4 —
    /// strictly ONE floor per execution to stay safely inside RAM/OOM budgets.
    /// </summary>
    public static class MultiFloorStanleyBakeOverhaul
    {
        private const string ShotDir = @"C:\Users\se-20\.gemini\antigravity\brain\fca70d60-4996-49ee-ad82-7bcc86980de1";

        [MenuItem("Tools/HowToVibeCoder/Bake Floor 1 (Stanley GPU GI)")]
        public static void BakeFloor1()
        {
            RunFloorBake(
                floorNum: 1,
                scenePath: "Assets/Scenes/Floor1_Entropic.unity",
                lightingSettingsPath: "Assets/Settings/Floor1_Stanley_LightingSettings.lighting",
                rigName: "F1_Stanley_BakedLighting",
                interiorBoundsExtent: 38f,
                ambientSky: new Color32(118, 124, 136, 255),
                ambientEq: new Color32(132, 126, 118, 255),
                ambientGnd: new Color32(80, 76, 72, 255),
                areaLights: new[]
                {
                    ("BA_F1_LobbyCenter", new Vector3( 0.0f, 5.2f,  4.0f), new Vector2(4.5f, 6.0f), new Color(1.0f, 0.96f, 0.90f), 5.5f, 15f),
                    ("BA_F1_Reception",   new Vector3( 0.0f, 4.6f, 12.5f), new Vector2(4.2f, 4.2f), new Color(1.0f, 0.93f, 0.84f), 4.8f, 14f),
                    ("BA_F1_EastWing",    new Vector3(13.5f, 4.6f,  2.0f), new Vector2(5.0f, 6.5f), new Color(0.96f, 0.98f, 1.0f), 5.2f, 15f),
                    ("BA_F1_WestWing",    new Vector3(-13.5f,4.6f,  2.0f), new Vector2(5.0f, 6.5f), new Color(0.96f, 0.98f, 1.0f), 5.2f, 15f),
                    ("BA_F1_SouthEntry",  new Vector3( 0.0f, 4.6f, -7.5f), new Vector2(4.5f, 4.5f), new Color(1.0f, 0.95f, 0.88f), 4.6f, 14f),
                },
                probes: new[]
                {
                    // Across the wing thresholds at x=±9.6, overlap the fade bands rather than exposing the sky reflection.
                    ("RP_F1_Lobby",    new Vector3(0f, 2.2f, 6f),   new Vector3(-10.1f, 0f, 0.5f), new Vector3(10.1f, 11.2f, 20f)),
                    ("RP_F1_EastWing", new Vector3(14f, 2.2f, 1f),  new Vector3(9.1f, 0f, -38f), new Vector3(38f, 11.2f, 20f)),
                    ("RP_F1_WestWing", new Vector3(-14f, 2.2f, 1f), new Vector3(-38f, 0f, -38f), new Vector3(-9.1f, 11.2f, 20f)),
                },
                lpgMin: new Vector3(-20f, 0.7f, -14f),
                lpgMax: new Vector3( 20f, 3.8f,  18f),
                lpgStep: new Vector3(5.0f, 1.55f, 5.0f),
                shots: new[]
                {
                    ("f1_stanley_lobby_after.png", new Vector3(-1.35f, 1.65f, 9.8f),  new Vector3( 0.35f, 1.70f, 14.8f), 66f),
                    ("f1_stanley_wing_after.png",  new Vector3(11.5f,  1.80f, 6.8f),  new Vector3(18.5f,  1.35f, -5.5f), 66f),
                },
                disableExistingNonDirLights: false // Preserve Veronika hero light & Floor 1 authored accents
            );
        }

        [MenuItem("Tools/HowToVibeCoder/Bake Floor 3 (Stanley GPU GI)")]
        public static void BakeFloor3()
        {
            RunFloorBake(
                floorNum: 3,
                scenePath: "Assets/Scenes/Floor3_Fintech.unity",
                lightingSettingsPath: "Assets/Settings/Floor3_Stanley_LightingSettings.lighting",
                rigName: "F3_Stanley_BakedLighting",
                interiorBoundsExtent: 28f,
                ambientSky: new Color32(114, 134, 152, 255),
                ambientEq: new Color32(108, 122, 138, 255),
                ambientGnd: new Color32(74, 82, 94, 255),
                areaLights: new[]
                {
                    ("BA_F3_Spine_N",  new Vector3(  0.0f, 4.25f, 14.5f), new Vector2(4.2f, 6.2f), new Color(0.88f, 0.96f, 1.0f), 11.8f, 16f),
                    ("BA_F3_Spine_MN", new Vector3(  0.0f, 4.25f,  6.5f), new Vector2(4.2f, 6.2f), new Color(0.88f, 0.96f, 1.0f), 12.2f, 16f),
                    ("BA_F3_Spine_C",  new Vector3(  0.0f, 4.25f, -1.5f), new Vector2(4.2f, 6.5f), new Color(0.90f, 0.96f, 1.0f), 12.2f, 16f),
                    ("BA_F3_Spine_S",  new Vector3(  0.0f, 4.25f, -9.5f), new Vector2(4.2f, 6.5f), new Color(1.0f, 0.90f, 0.76f), 11.8f, 16f),
                    ("BA_F3_WestRacks",new Vector3(-12.5f, 4.25f,  4.0f), new Vector2(5.2f, 8.5f), new Color(0.82f, 0.94f, 1.0f), 11.5f, 16f),
                    ("BA_F3_EastRacks",new Vector3( 12.5f, 4.25f,  4.0f), new Vector2(5.2f, 8.5f), new Color(0.82f, 0.94f, 1.0f), 11.5f, 16f),
                    ("BA_F3_WestSouth",new Vector3(-12.5f, 4.25f, -8.0f), new Vector2(4.8f, 7.5f), new Color(0.86f, 0.94f, 1.0f), 10.8f, 16f),
                    ("BA_F3_EastSouth",new Vector3( 12.5f, 4.25f, -8.0f), new Vector2(4.8f, 7.5f), new Color(0.86f, 0.94f, 1.0f), 10.8f, 16f),
                    ("BA_F3_Arena",    new Vector3(  0.0f, 4.35f,-17.5f), new Vector2(5.5f, 5.5f), new Color(1.0f, 0.86f, 0.70f), 12.5f, 18f),
                },
                probes: new[]
                {
                    ("RP_F3_North", new Vector3(0f, 2.2f, 10f),  new Vector3(-26f, 0f, -1f),  new Vector3(26f, 4.8f, 24f)),
                    ("RP_F3_South", new Vector3(0f, 2.2f, -10f), new Vector3(-26f, 0f, -24f), new Vector3(26f, 4.8f, 1f)),
                },
                lpgMin: new Vector3(-18f, 0.65f, -20f),
                lpgMax: new Vector3( 18f, 3.45f,  18f),
                lpgStep: new Vector3(4.5f, 1.4f, 4.8f),
                shots: new[]
                {
                    ("f3_stanley_fintech_after.png", new Vector3(0.0f, 2.15f, 16.5f), new Vector3(0.0f, 1.35f, -6.0f), 68f),
                },
                disableExistingNonDirLights: false
            );
        }

        [MenuItem("Tools/HowToVibeCoder/Bake Floor 4 (Stanley GPU GI)")]
        public static void BakeFloor4()
        {
            RunFloorBake(
                floorNum: 4,
                scenePath: "Assets/Scenes/Floor4_Security.unity",
                lightingSettingsPath: "Assets/Settings/Floor4_Stanley_LightingSettings.lighting",
                rigName: "F4_Stanley_BakedLighting",
                interiorBoundsExtent: 28f,
                ambientSky: new Color32(94, 108, 124, 255),
                ambientEq: new Color32(88, 96, 108, 255),
                ambientGnd: new Color32(60, 64, 72, 255),
                areaLights: new[]
                {
                    ("BA_F4_Entry",    new Vector3(  0.0f, 4.35f, 13.0f), new Vector2(4.0f, 6.0f), new Color(0.92f, 0.96f, 1.0f), 6.2f, 14f),
                    ("BA_F4_Center",   new Vector3(  0.0f, 5.60f,  1.5f), new Vector2(4.6f, 6.8f), new Color(0.94f, 0.97f, 1.0f), 6.6f, 16f),
                    ("BA_F4_WestSec",  new Vector3(-12.5f, 4.35f,  2.0f), new Vector2(4.5f, 7.0f), new Color(0.88f, 0.94f, 1.0f), 5.8f, 14f),
                    ("BA_F4_EastSec",  new Vector3( 12.5f, 4.35f,  2.0f), new Vector2(4.5f, 7.0f), new Color(0.88f, 0.94f, 1.0f), 5.8f, 14f),
                    ("BA_F4_UpperDeck",new Vector3(  0.0f, 7.40f, -6.0f), new Vector2(5.0f, 5.5f), new Color(1.0f, 0.92f, 0.80f), 6.0f, 15f),
                    ("BA_F4_Vault",    new Vector3(  0.0f, 4.45f,-16.5f), new Vector2(5.0f, 5.0f), new Color(1.0f, 0.84f, 0.72f), 6.8f, 16f),
                },
                probes: new[]
                {
                    ("RP_F4_Main",  new Vector3(0f, 2.6f, 6f),   new Vector3(-26f, 0f, -6f),  new Vector3(26f, 7.2f, 24f)),
                    ("RP_F4_Vault", new Vector3(0f, 2.6f, -12f), new Vector3(-26f, 0f, -24f), new Vector3(26f, 7.2f, -2f)),
                    // The polygraph and archives have their own lower soffits inside the hall.
                    ("RP_F4_Polygraph", new Vector3(-18f, 1.8f, -7f),  new Vector3(-24f, 0f, -12f), new Vector3(-12f, 3.35f, -4f)),
                    ("RP_F4_Archive",   new Vector3(19f, 1.8f, -12f), new Vector3(14f, 0f, -18f),  new Vector3(26f, 3.45f, -6f)),
                },
                lpgMin: new Vector3(-18f, 0.7f, -20f),
                lpgMax: new Vector3( 18f, 5.5f,  18f),
                lpgStep: new Vector3(4.5f, 1.6f, 4.8f),
                shots: new[]
                {
                    ("f4_stanley_security_after.png", new Vector3(0.0f, 2.25f, 16.5f), new Vector3(0.0f, 1.50f, -6.0f), 68f),
                },
                disableExistingNonDirLights: false
            );
        }

        private static void RunFloorBake(
            int floorNum,
            string scenePath,
            string lightingSettingsPath,
            string rigName,
            float interiorBoundsExtent,
            Color32 ambientSky,
            Color32 ambientEq,
            Color32 ambientGnd,
            (string name, Vector3 pos, Vector2 size, Color col, float intensity, float range)[] areaLights,
            (string name, Vector3 capture, Vector3 min, Vector3 max)[] probes,
            Vector3 lpgMin,
            Vector3 lpgMax,
            Vector3 lpgStep,
            (string fileName, Vector3 pos, Vector3 aim, float fov)[] shots,
            bool disableExistingNonDirLights)
        {
            AudioListener.volume = 0f;
            Debug.Log($"[MultiFloorStanley] === Starting Floor {floorNum} ({scenePath}) ===");
            var scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);

            // 0. Repair any scene-embedded materials (URPCalibrated OR glTF-pbrMetallicRoughness) whose GLB sub-asset texture fileIDs broke after GLB reimport
            RepairBrokenSceneEmbeddedGlbTextures();

            // 1. Configure Static GI flags safely (primitives/UV2 -> Lightmaps, GLBs without UV2 -> LightProbes)
            //    Explicitly keep ALL NPCs, characters, and skinned rigs (including inactive) non-static (ReceiveGI.LightProbes only).
            foreach (var smr in UnityEngine.Object.FindObjectsByType<SkinnedMeshRenderer>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (smr == null) continue;
                GameObjectUtility.SetStaticEditorFlags(smr.gameObject, 0);
                EditorUtility.SetDirty(smr.gameObject);
            }

            int lmCount = 0, lpCount = 0, excludedNpcCount = 0;
            foreach (var mr in UnityEngine.Object.FindObjectsByType<MeshRenderer>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (mr == null) continue;
                string nm = mr.name.ToLowerInvariant();
                if (IsCharacterOrDynamicHierarchy(mr.transform))
                {
                    GameObjectUtility.SetStaticEditorFlags(mr.gameObject, 0);
                    mr.receiveGI = ReceiveGI.LightProbes;
                    EditorUtility.SetDirty(mr.gameObject);
                    EditorUtility.SetDirty(mr);
                    excludedNpcCount++;
                    continue;
                }

                if (!mr.gameObject.activeInHierarchy) continue;

                var b = mr.bounds;
                if (Mathf.Abs(b.center.x) > interiorBoundsExtent || Mathf.Abs(b.center.z) > interiorBoundsExtent)
                {
                    GameObjectUtility.SetStaticEditorFlags(mr.gameObject, 0);
                    continue;
                }

                bool isTransparent = nm.Contains("glass") || nm.Contains("frosted") || nm.Contains("window") || nm.Contains("mirror") || nm.Contains("laser");
                if (isTransparent)
                {
                    GameObjectUtility.SetStaticEditorFlags(mr.gameObject, StaticEditorFlags.ReflectionProbeStatic);
                    continue;
                }

                var mf = mr.GetComponent<MeshFilter>();
                var mesh = mf != null ? mf.sharedMesh : null;
                if (mesh == null) continue;

                GameObjectUtility.SetStaticEditorFlags(mr.gameObject,
                    StaticEditorFlags.ContributeGI | StaticEditorFlags.ReflectionProbeStatic);

                bool isPrimitive = mesh.name == "Cube" || mesh.name == "Quad" || mesh.name == "Plane" ||
                                   mesh.name == "Cylinder" || mesh.name == "Sphere" || mesh.name == "Capsule";
                bool hasUv2 = mesh.uv2 != null && mesh.uv2.Length == mesh.vertexCount;

                if (isPrimitive || hasUv2)
                {
                    mr.receiveGI = ReceiveGI.Lightmaps;
                    float maxDim = Mathf.Max(b.size.x, Mathf.Max(b.size.y, b.size.z));
                    var so = new SerializedObject(mr);
                    var sp = so.FindProperty("m_ScaleInLightmap");
                    if (sp != null)
                    {
                        sp.floatValue = maxDim < 0.5f ? 0.25f : (maxDim < 1.8f ? 0.55f : 0.9f);
                        so.ApplyModifiedPropertiesWithoutUndo();
                    }
                    lmCount++;
                }
                else
                {
                    mr.receiveGI = ReceiveGI.LightProbes;
                    lpCount++;
                }
            }
            Debug.Log($"[MultiFloorStanley] Floor {floorNum} Static GI: {lmCount} lightmapped, {lpCount} probe-lit, {excludedNpcCount} dynamic/NPC non-static.");

            // 2. Build Baked Area Lights + Baked ReflectionProbes + LightProbeGroup
            var oldRig = GameObject.Find(rigName);
            if (oldRig != null) UnityEngine.Object.DestroyImmediate(oldRig);

            if (disableExistingNonDirLights)
            {
                foreach (var l in UnityEngine.Object.FindObjectsByType<Light>(FindObjectsSortMode.None))
                {
                    if (l != null && l.type != LightType.Directional) l.gameObject.SetActive(false);
                }
            }

            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = ambientSky;
            RenderSettings.ambientEquatorColor = ambientEq;
            RenderSettings.ambientGroundColor = ambientGnd;
            RenderSettings.reflectionIntensity = 0.95f;

            var rig = new GameObject(rigName).transform;
            foreach (var a in areaLights)
            {
                var go = new GameObject(a.name);
                go.transform.SetParent(rig, false);
                go.transform.position = a.pos;
                go.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
                var light = go.AddComponent<Light>();
                light.type = LightType.Rectangle;
                light.areaSize = a.size;
                light.lightmapBakeType = LightmapBakeType.Baked;
                light.color = a.col;
                light.intensity = a.intensity;
                light.range = a.range;
                light.shadows = LightShadows.Soft;
                light.bounceIntensity = 1.25f;
            }

            foreach (var p in probes)
            {
                StanleyBakeLighting.AddBoxProbe(rig, p.name, p.capture, p.min, p.max, 0.85f);
            }

            var lpgGo = new GameObject($"F{floorNum}_LightProbeGroup");
            lpgGo.transform.SetParent(rig, false);
            var lpg = lpgGo.AddComponent<LightProbeGroup>();
            var pts = new List<Vector3>();
            for (float x = lpgMin.x; x <= lpgMax.x + 0.01f; x += lpgStep.x)
                for (float z = lpgMin.z; z <= lpgMax.z + 0.01f; z += lpgStep.z)
                    for (float y = lpgMin.y; y <= lpgMax.y + 0.01f; y += lpgStep.y)
                        pts.Add(new Vector3(x, y, z));
            lpg.probePositions = pts.ToArray();

            // 3. Enable SMAA High on Camera.main
            var cam = Camera.main ?? UnityEngine.Object.FindFirstObjectByType<Camera>();
            if (cam != null)
            {
                var urp = cam.GetUniversalAdditionalCameraData();
                if (urp != null)
                {
                    urp.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
                    urp.antialiasingQuality = AntialiasingQuality.High;
                    urp.renderPostProcessing = true;
                    EditorUtility.SetDirty(urp);
                }
            }

            SceneShadowBudget.Apply(floorNum);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);

            // 4. Progressive GPU Lightmap Bake
            StanleyBakeLighting.BakeGpuLightmaps(lightingSettingsPath, floorNum);

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();

            // 5. Capture fresh 1920x1080 verification screenshots
            CaptureShots(cam, shots);
            Debug.Log($"[MultiFloorStanley] === Floor {floorNum} COMPLETE! ===");
        }

        internal static void TuneRoomReflectionProbes(Transform rig)
        {
            const float blendDistance = 0.5f;
            foreach (var probe in rig.GetComponentsInChildren<ReflectionProbe>(true))
            {
                if (probe.mode != ReflectionProbeMode.Baked || !probe.boxProjection) continue;

                // URP weights the nearest of all six faces. With the lower face on the slab,
                // marble and brass at shoe height sample the sky rather than the room cubemap.
                // Extend only that face, leaving the capture point, soffit and plan bounds intact.
                var size = probe.size;
                var center = probe.center;
                float lowerFace = probe.transform.position.y + center.y - size.y * 0.5f;
                float extension = lowerFace - (rig.position.y - blendDistance);
                if (lowerFace <= rig.position.y + 0.001f && extension > 0.001f)
                {
                    size.y += extension;
                    center.y -= extension * 0.5f;
                    probe.size = size;
                    probe.center = center;
                }

                probe.blendDistance = blendDistance;
                // Local captures outrank the broad architectural fallback; smaller rooms
                // (e.g. the archive inside the vault) win ties in URP's probe ordering.
                probe.importance = Mathf.Max(probe.importance, 2);
            }
        }

        internal static void TuneArchitecturalFinishes(int floor)
        {
            // Only the builders' shared architectural finishes; leave glass, screens and characters alone.
            switch (floor)
            {
                case 1:
                    SetFinish("Generated/EntropicSatinBrass.mat", metallic: 0.84f, roughness: 0.47f);
                    SetFinish("Generated/marble_black.mat", metallic: 0f, roughness: 0.44f);
                    break;
                case 2:
                    SetFinish("PBR_2026/PBR_SatinBrass.mat", metallic: 0.84f, roughness: 0.43f);
                    SetFinish("PBR_2026/PBR_ConferenceWalnut.mat", metallic: 0f, roughness: 0.58f);
                    break;
                case 3:
                    SetFinish("UpperFloors/FintechBasaltWall.asset", metallic: 0f, roughness: 0.68f);
                    break;
                case 4:
                    SetFinish("UpperFloors/SecurityPartitionBacking.asset", metallic: 0.24f, roughness: 0.55f);
                    break;
            }
        }

        private static void SetFinish(string relativePath, float metallic, float roughness)
        {
            var material = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/" + relativePath);
            DepartmentWallMaterialBuilder.RequirePbr(material, relativePath);
            bool gltf = DepartmentWallMaterialBuilder.UsesGltfPbr(material);
            string metalProperty = gltf ? "metallicFactor" : "_Metallic";
            string finishProperty = gltf ? "roughnessFactor" : "_Smoothness";
            float finish = gltf ? roughness : 1f - roughness;
            if (Mathf.Approximately(material.GetFloat(metalProperty), metallic) &&
                Mathf.Approximately(material.GetFloat(finishProperty), finish)) return;

            material.SetFloat(metalProperty, metallic);
            material.SetFloat(finishProperty, finish);
            EditorUtility.SetDirty(material);
        }

        [MenuItem("Tools/HowToVibeCoder/Repair Broken GLB Textures (Floors 2-4)")]
        public static void RepairFloors2To4GlbTextures()
        {
            AudioListener.volume = 0f;
            string[] scenes =
            {
                "Assets/Scenes/Floor2_HR.unity",
                "Assets/Scenes/Floor3_Fintech.unity",
                "Assets/Scenes/Floor4_Security.unity",
            };
            foreach (string scenePath in scenes)
            {
                var scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
                int count = RepairBrokenSceneEmbeddedGlbTextures();
                if (count > 0)
                {
                    EditorSceneManager.MarkSceneDirty(scene);
                    EditorSceneManager.SaveScene(scene);
                    Debug.Log($"[MultiFloorStanley] Saved {scenePath} after repairing {count} broken GLB material(s).");
                }
                else
                {
                    Debug.Log($"[MultiFloorStanley] {scenePath}: 0 broken GLB materials found.");
                }
            }
            AssetDatabase.SaveAssets();
        }

        private static bool IsCharacterOrDynamicHierarchy(Transform t)
        {
            if (t == null) return false;

            // 1. Explicit dynamic/character component check (works regardless of GameObject naming)
            if (t.GetComponentInParent<Animator>(true) != null ||
                t.GetComponentInParent<Animation>(true) != null ||
                t.GetComponentInParent<CharacterController>(true) != null ||
                t.GetComponentInParent<UnityEngine.AI.NavMeshAgent>(true) != null ||
                t.GetComponentInParent<Rigidbody>(true) != null)
            {
                return true;
            }

            // 2. Check if any ancestor is an architectural container first (so e.g. Floor1_Architecture/ArtDeco_CeilingCoves/BossCoveRun
            //    is not misclassified as a boss NPC), while still allowing explicit characters/destructibles inside.
            bool inArchitectureContainer = false;
            for (Transform cur = t; cur != null; cur = cur.parent)
            {
                string nm = cur.name.ToLowerInvariant();
                if (nm.Contains("destructible") ||
                    nm.Contains("veronika_aaa") || nm.Contains("char_hr_veronika") || nm.Contains("f1_char_") ||
                    nm.Contains("veronika_body") || nm.Contains("veronikahead") || nm.Contains("veronikaarm") ||
                    nm.Contains("veronika_hands") || nm.Contains("vibecoder") || nm.Contains("npc"))
                {
                    return true;
                }
                if (nm.Contains("architecture") || nm.Contains("sanctuary") || nm.Contains("ceilingcoves") || nm.Contains("wallbay"))
                {
                    inArchitectureContainer = true;
                }
            }
            if (inArchitectureContainer) return false;

            // 3. Fallback name-based check for non-architectural dynamic/character hierarchies
            for (Transform cur = t; cur != null; cur = cur.parent)
            {
                string nm = cur.name.ToLowerInvariant();
                if (nm.Contains("player") || nm.Contains("hero") || nm.Contains("character") ||
                    nm.Contains("frog") || nm.Contains("boss") || nm.Contains("drone") ||
                    nm.Contains("manager") || nm.Contains("canvas") || nm.Contains("camera"))
                {
                    return true;
                }
            }
            return false;
        }

        internal static int RepairBrokenSceneEmbeddedGlbTextures()
        {
            int repaired = 0;
            var processedMats = new HashSet<Material>();
            foreach (var rend in UnityEngine.Object.FindObjectsByType<Renderer>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (rend == null) continue;
                var mats = rend.sharedMaterials;
                if (mats == null || mats.Length == 0) continue;

                bool changed = false;
                for (int i = 0; i < mats.Length; i++)
                {
                    var m = mats[i];
                    if (m == null || processedMats.Contains(m)) continue;

                    // Only touch scene-embedded materials (not shared .mat assets on disk)
                    string matAssetPath = AssetDatabase.GetAssetPath(m);
                    if (!string.IsNullOrEmpty(matAssetPath) && !matAssetPath.EndsWith(".unity", StringComparison.OrdinalIgnoreCase))
                    {
                        continue;
                    }

                    bool isUrpCalibrated = m.name.EndsWith("_URPCalibrated", StringComparison.Ordinal);
                    string origMatName = isUrpCalibrated
                        ? m.name.Substring(0, m.name.Length - "_URPCalibrated".Length)
                        : m.name;

                    Material srcMat = ResolveSourceMaterial(rend, i, origMatName);
                    if (srcMat == null) continue;

                    bool matChanged = false;

                    // Base Color channel
                    Texture srcBase = ExtractTexture(srcMat, "baseColorTexture", "_BaseMap", "_MainTex");
                    if (srcBase != null)
                    {
                        matChanged |= RepairTextureSlotsIfNull(m, srcBase, "baseColorTexture", "_BaseMap", "_MainTex");
                    }

                    // Normal channel
                    Texture srcNorm = ExtractTexture(srcMat, "normalTexture", "_BumpMap");
                    if (srcNorm != null)
                    {
                        matChanged |= RepairTextureSlotsIfNull(m, srcNorm, "normalTexture", "_BumpMap");
                    }

                    // glTF packs roughness/metal into G/B; URP Lit packs metal/smoothness into R/A.
                    // Keep the calibrated scalar finish when the source uses a different packing.
                    string mrProperty = m.HasProperty("metallicRoughnessTexture") ? "metallicRoughnessTexture" : "_MetallicGlossMap";
                    Texture srcMR = ExtractTexture(srcMat, mrProperty);
                    if (srcMR != null)
                    {
                        matChanged |= RepairTextureSlotsIfNull(m, srcMR, mrProperty);
                    }
                    else if (isUrpCalibrated && mrProperty == "_MetallicGlossMap" && m.HasProperty(mrProperty))
                    {
                        // Older repairs copied the GLB map verbatim. Remove only that exact texture.
                        var oldMap = m.GetTexture(mrProperty);
                        if (oldMap != null && oldMap == ExtractTexture(srcMat, "metallicRoughnessTexture"))
                        {
                            m.SetTexture(mrProperty, null);
                            m.DisableKeyword("_METALLICSPECGLOSSMAP");
                            matChanged = true;
                        }
                    }

                    // Occlusion channel
                    Texture srcOcc = ExtractTexture(srcMat, "occlusionTexture", "_OcclusionMap");
                    if (srcOcc != null)
                    {
                        matChanged |= RepairTextureSlotsIfNull(m, srcOcc, "occlusionTexture", "_OcclusionMap");
                    }

                    // Emission channel
                    Texture srcEm = ExtractTexture(srcMat, "emissiveTexture", "_EmissionMap");
                    if (srcEm != null)
                    {
                        matChanged |= RepairTextureSlotsIfNull(m, srcEm, "emissiveTexture", "_EmissionMap");
                    }
                    else if (isUrpCalibrated && srcBase != null && m.HasProperty("_EmissionMap") && m.HasProperty("_EmissionColor"))
                    {
                        Color emCol = m.GetColor("_EmissionColor");
                        if (emCol.maxColorComponent > 0.01f && m.GetTexture("_EmissionMap") == null)
                        {
                            m.SetTexture("_EmissionMap", srcBase);
                            matChanged = true;
                        }
                    }

                    if (matChanged)
                    {
                        EditorUtility.SetDirty(m);
                        processedMats.Add(m);
                        changed = true;
                        repaired++;
                    }
                }
                if (changed) EditorUtility.SetDirty(rend);
            }
            if (repaired > 0)
            {
                Debug.Log($"[MultiFloorStanley] Repaired {repaired} scene-embedded GLB material(s) with live textures.");
            }
            return repaired;
        }

        private static Material ResolveSourceMaterial(Renderer rend, int slotIndex, string origMatName)
        {
            var srcRend = PrefabUtility.GetCorrespondingObjectFromSource(rend);
            if (srcRend != null && srcRend.sharedMaterials != null && slotIndex < srcRend.sharedMaterials.Length && srcRend.sharedMaterials[slotIndex] != null)
            {
                return srcRend.sharedMaterials[slotIndex];
            }

            string assetPath = PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(rend.gameObject);
            if (!string.IsNullOrEmpty(assetPath))
            {
                foreach (var sub in AssetDatabase.LoadAllAssetsAtPath(assetPath))
                {
                    if (sub is Material subMat && string.Equals(subMat.name, origMatName, StringComparison.OrdinalIgnoreCase))
                    {
                        return subMat;
                    }
                }
            }
            return null;
        }

        private static bool RepairTextureSlotsIfNull(Material mat, Texture liveTex, params string[] props)
        {
            bool changed = false;
            foreach (string prop in props)
            {
                if (mat.HasProperty(prop) && mat.GetTexture(prop) == null)
                {
                    mat.SetTexture(prop, liveTex);
                    changed = true;
                }
            }
            return changed;
        }

        private static Texture ExtractTexture(Material mat, params string[] props)
        {
            if (mat == null) return null;
            foreach (string prop in props)
            {
                if (mat.HasProperty(prop))
                {
                    var t = mat.GetTexture(prop);
                    if (t != null) return t;
                }
            }
            return null;
        }

        private static void CaptureShots(Camera camera, (string fileName, Vector3 pos, Vector3 aim, float fov)[] shots)
        {
            if (camera == null || shots == null || shots.Length == 0) return;
            Directory.CreateDirectory(ShotDir);

            var allProbes = UnityEngine.Object.FindObjectsByType<ReflectionProbe>(FindObjectsSortMode.None);
            var prevEnabled = new bool[allProbes.Length];
            for (int i = 0; i < allProbes.Length; i++)
            {
                prevEnabled[i] = allProbes[i].enabled;
                if (allProbes[i].mode == ReflectionProbeMode.Realtime) allProbes[i].enabled = false;
            }

            Vector3 origPos = camera.transform.position;
            Quaternion origRot = camera.transform.rotation;
            float origFov = camera.fieldOfView;
            var rt = RenderTexture.GetTemporary(1920, 1080, 24);
            var pixels = new Texture2D(1920, 1080, TextureFormat.RGB24, false);

            try
            {
                foreach (var s in shots)
                {
                    camera.transform.SetPositionAndRotation(s.pos, Quaternion.LookRotation(s.aim - s.pos));
                    camera.targetTexture = rt;
                    camera.aspect = 16f / 9f;
                    camera.fieldOfView = s.fov;
                    Canvas.ForceUpdateCanvases();
                    camera.Render();

                    RenderTexture.active = rt;
                    pixels.ReadPixels(new Rect(0, 0, 1920, 1080), 0, 0);
                    pixels.Apply();
                    File.WriteAllBytes(Path.Combine(ShotDir, s.fileName), pixels.EncodeToPNG());
                    Debug.Log($"[MultiFloorStanley] Saved {s.fileName}");
                }
            }
            finally
            {
                camera.transform.SetPositionAndRotation(origPos, origRot);
                camera.fieldOfView = origFov;
                camera.targetTexture = null;
                RenderTexture.active = null;
                RenderTexture.ReleaseTemporary(rt);
                UnityEngine.Object.DestroyImmediate(pixels);
                for (int i = 0; i < allProbes.Length; i++) { if (allProbes[i] != null) allProbes[i].enabled = prevEnabled[i]; }
            }
        }
    }
}
#endif
