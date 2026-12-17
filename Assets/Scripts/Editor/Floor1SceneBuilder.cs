#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using HowToVibeCoder.Audio;
using HowToVibeCoder.Coop;
using HowToVibeCoder.Core;
using HowToVibeCoder.Entities;
using HowToVibeCoder.Player;
using HowToVibeCoder.UI;
using HowToVibeCoder.VFX;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace HowToVibeCoder.Editor
{
    /// <summary>
    /// AAA Unity 6 URP Forward+ Scene Builder for Floor 1 («ЭНТРОПИК»):
    ///   - Switches active UniversalRendererData to RenderingMode.ForwardPlus (m_RenderingMode = 2)
    ///     so ALL 36+ interior warm tungsten pendant lights & architectural accents illuminate cleanly with ZERO popping
    ///   - Configures URP HDR, MSAA 4x, Soft Shadows, 65m ShadowDistance, ACES + Bloom + ColorAdjustments + Vignette
    ///   - Generates crisp Moscow-City twilight skyline window emission map & indigo twilight sky dome
    ///   - Assembles complete 10/10 HR Veronika Tarot Reception Sanctuary (behind Tarot table, both articulated arms,
    ///     5 neck-aligned viseme heads, glowing amethyst crystal ball, candles, walnut-brass executive wings & velvet alcove)
    ///   - Wires Player, Weapons, Vibe Coders, Frogs, Boss, Wardrobe Atelier, Audio, VFX, Co-op & UI
    ///   - Strips any missing scripts recursively before saving so Play Mode has 0 errors / 0 warnings.
    /// </summary>
    public static partial class Floor1SceneBuilder
    {
        public const string ScenePath = "Assets/Scenes/Floor1_Entropic.unity";
        public const string MaterialsDir = "Assets/Materials/Generated";
        public const string ProfilePath = "Assets/Settings/Floor1_PostProcessProfile.asset";

        [MenuItem("HowToVibeCoder/Build Floor 1 Scene & URP Setup")]
        public static void BuildAll() => BuildAll(false);

        public static void BuildAll(bool skipBake)
        {
            MuteBatchAudio();
            Debug.Log("[Floor1SceneBuilder] Starting AAA Floor 1 («ЭНТРОПИК») URP Forward+ scene generation...");
            var layout = LoadFloor1Layout();
            EnsureFolder("Assets/Scenes");
            EnsureFolder("Assets/Materials");
            EnsureFolder(MaterialsDir);
            EnsureFolder("Assets/Settings");

            ConfigureUrpPipelineSettings();
            Floor1AAAUpgradeIngestor.SyncIncomingGlbs();
            GameAssetRegistryBuilder.RebuildRegistry();

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            var mats = CreateArchitecturalMaterials();

            // 1. Lighting, Twilight Atmosphere & Global Post-Processing Volume
            BuildLightingAndPostProcessing();

            // 2. Architecture, Carpets, Walls, Pillars, Tech Doors, Moscow-City Illuminated Night Skyline & Elevators
            var archRoot = new GameObject("Floor1_Architecture");
            GameObject bossWallObj;
            Transform northDoorLeft, northDoorRight;
            BuildFloorArchitecture(archRoot.transform, layout, mats, out bossWallObj, out northDoorLeft, out northDoorRight);

            // 3. Props, Furniture, Interactive Stations & Architectural Accent Lights
            var propsRoot = new GameObject("Floor1_Props_And_Stations");
            BuildLandmarksAndProps(propsRoot.transform, layout, mats);
            BuildArchitecturalAccentLights(propsRoot.transform);
            FurnishParity(propsRoot.transform, layout, mats);
            LobbyFitout.Furnish(propsRoot.transform);
            BuildSunlitAir(archRoot.transform);
            CitySkylineLife.EnsureInScene();

            // 4. Core Systems (State, Audio, VFX, Co-op, Managers, UI)
            var systemsRoot = new GameObject("GameSystems");
            systemsRoot.AddComponent<GameStateManager>();
            systemsRoot.AddComponent<StudioAudioSystem>();
            systemsRoot.AddComponent<CombatJuiceVFX>();
            systemsRoot.AddComponent<LanCoopSession>();
            systemsRoot.AddComponent<VibeCoderManager>();
            systemsRoot.AddComponent<BugFrogManager>();
            systemsRoot.AddComponent<BossIntroCutsceneController>();
            var threats = systemsRoot.AddComponent<FloorThreatDirector>();
            threats.WestServiceDoor = RequireChild(archRoot.transform, "WestStaffDoor");
            int serviceDoor = Array.FindIndex(layout.roomDoors, door => door.kind == "tech_staff");
            threats.ServiceDoor = RequireChild(archRoot.transform, $"TechDoor_{serviceDoor}");
            threats.CommissionStations = new[] {
                RequireStation(propsRoot.transform, "Bug_Tracker_Terminal", StationKind.BugTerminal),
                RequireStation(propsRoot.transform, "WestLineRack", StationKind.ServerRack),
                RequireStation(propsRoot.transform, "EastLineRack", StationKind.ServerRack)
            };

            var uiMgr = systemsRoot.AddComponent<GameUIManager>();
            uiMgr.BodyFont = AssetDatabase.LoadAssetAtPath<Font>("Assets/Resources/Fonts/03_Golos_Text.ttf");
            uiMgr.DisplayFont = AssetDatabase.LoadAssetAtPath<Font>("Assets/Resources/Fonts/01_Unbounded.ttf");

            // 5. Player FPS Rig + Weapons
            BuildPlayerRig(layout);

            // 6. Complete 10/10 HR Veronika Tarot Reception Sanctuary + Language-Agnostic PCM Lip-Sync Rig
            BuildVeronikaRig(mats);

            // 7. North Elevator Boss («ИИ-АГЕНТ v0.1»)
            BuildBossRig(bossWallObj, northDoorLeft, northDoorRight, mats);

            // 8. Isolated 3D Character Wardrobe Atelier Stage (at Y = -40m)
            var wardrobeGo = new GameObject("CharacterWardrobeStage");
            wardrobeGo.transform.position = new Vector3(0f, -40f, 0f);
            var stage = wardrobeGo.AddComponent<CharacterWardrobeStage>();
            stage.FloorMarbleTexture = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Textures/Architecture/marble_black_albedo.png");
            stage.BuildStageIfNeeded();
            // The isolated fitting room keeps its approved neutral grade, not the amber atrium look.
            var studioVolume = new GameObject("WardrobeStudioGrade").AddComponent<Volume>();
            studioVolume.transform.SetParent(stage.transform, false);
            studioVolume.gameObject.layer = LayerMask.NameToLayer("Ignore Raycast");
            studioVolume.isGlobal = true;
            studioVolume.sharedProfile = AssetDatabase.LoadAssetAtPath<VolumeProfile>("Assets/Settings/Wardrobe_StudioProfile.asset");
            stage.WardrobeCamera.GetUniversalAdditionalCameraData().volumeLayerMask = 1 << studioVolume.gameObject.layer;

            ApplySprint2Layout(scene, layout);

            // 9. Reflection Probes & Light Probe Group
            BuildProbes(archRoot.transform, layout);
            PrepareStaticLighting(archRoot, propsRoot, bossWallObj);
            SceneShadowBudget.Apply(1);
            ConfigureBakeSettings();

            // 10. Guarantee 0 missing script warnings across entire scene
            int stripped = StripMissingScriptsInScene(scene);
            if (stripped > 0)
            {
                Debug.Log($"[Floor1SceneBuilder] Stripped {stripped} missing script component(s) for clean Play Mode.");
            }

            EditorSceneManager.MarkSceneDirty(scene);
            foreach (var root in scene.GetRootGameObjects())
                foreach (var prop in root.GetComponentsInChildren<Transform>())
                    HowToVibeCoder.EnvironmentFX.DestructibleOfficeProp.Bind(prop);
            if (!EditorSceneManager.SaveScene(scene, ScenePath))
                throw new IOException("Cannot save Floor 1 before baking.");
            if (!skipBake) BakeFloorLighting(scene);
            RegisterSceneInBuildSettings(ScenePath);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            Debug.Log($"[Floor1SceneBuilder] DONE — Saved complete AAA URP Forward+ Floor 1 scene to {ScenePath}");
        }

        private static void MuteBatchAudio()
        {
            if (!Application.isBatchMode) return;
            AudioListener.pause = true;
            AudioListener.volume = 0f;
        }

        private static Transform RequireChild(Transform parent, string name)
        {
            var child = parent.Find(name);
            if (!child)
                throw new InvalidOperationException($"Floor 1 is missing {parent.name}/{name}.");
            return child;
        }

        private static InteractableStation RequireStation(Transform parent, string name, StationKind kind)
        {
            var child = RequireChild(parent, name);
            if (!child.TryGetComponent(out InteractableStation station) || station.Kind != kind)
                throw new InvalidOperationException($"Floor 1 needs a {kind} station on {name}.");
            return station;
        }

        private static void ConfigureUrpPipelineSettings()
        {
            // Prefer PC_RPAsset if present so desktop lighting/shadows/Forward+ are always active
            var urp = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>("Assets/Settings/PC_RPAsset.asset");
            if (!urp) throw new InvalidOperationException("Missing project-local PC render pipeline: Assets/Settings/PC_RPAsset.asset");

            GraphicsSettings.defaultRenderPipeline = urp;
            QualitySettings.renderPipeline = urp;

            urp.supportsHDR = true;
            urp.msaaSampleCount = 4;
            urp.renderScale = 1.0f;
            urp.shadowDistance = 65f;
            urp.shadowCascadeCount = 3;

            var urpSo = new SerializedObject(urp);
            SetSerializedBool(urpSo, "m_MainLightShadowsSupported", true);
            SetSerializedInt(urpSo, "m_MainLightShadowmapResolution", 2048);
            SetSerializedInt(urpSo, "m_AdditionalLightsRenderingMode", 1); // PerPixel
            SetSerializedInt(urpSo, "m_AdditionalLightsPerObjectLimit", 8);
            SetSerializedBool(urpSo, "m_AdditionalLightsShadowsSupported", true);
            SetSerializedInt(urpSo,"m_AdditionalLightsShadowmapResolution",4096);
            SetSerializedBool(urpSo, "m_SoftShadowsSupported", true);
            urpSo.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(urp);


            ForceRendererForwardPlus(AssetDatabase.LoadAssetAtPath<UniversalRendererData>("Assets/Settings/PC_Renderer.asset"));

            Debug.Log("[Floor1SceneBuilder] Configured URP Forward+ (m_RenderingMode=2), HDR=true, MSAA=4x, Soft Shadows, ShadowDist=65m");
        }

        private static void ForceRendererForwardPlus(UniversalRendererData rd)
        {
            string path = AssetDatabase.GetAssetPath(rd);
            if (rd == null || !path.StartsWith("Assets/Settings/", StringComparison.Ordinal) ||
                !Path.GetFileName(path).Contains("Renderer") || !path.EndsWith(".asset", StringComparison.Ordinal)) return;
            ConfigureAmbientOcclusion(rd);
            var so = new SerializedObject(rd);
            var modeProp = so.FindProperty("m_RenderingMode");
            if (modeProp != null && modeProp.intValue != (int)RenderingMode.ForwardPlus)
            {
                // URP 17 RenderingMode enum: Forward = 0, Deferred = 1, ForwardPlus = 2
                modeProp.intValue = (int)RenderingMode.ForwardPlus;
                so.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(rd);
            }
        }

        private static void ConfigureAmbientOcclusion(UniversalRendererData renderer)
        {
            var feature = renderer.rendererFeatures.Find(f => f is ScreenSpaceAmbientOcclusion) as ScreenSpaceAmbientOcclusion;
            if (!feature)
            {
                feature = ScriptableObject.CreateInstance<ScreenSpaceAmbientOcclusion>();
                feature.name = nameof(ScreenSpaceAmbientOcclusion);
                AssetDatabase.AddObjectToAsset(feature, renderer);
                renderer.rendererFeatures.Add(feature);
                AssetDatabase.TryGetGUIDAndLocalFileIdentifier(feature, out string _, out long localId);
                var data = new SerializedObject(renderer);
                var ids = data.FindProperty("m_RendererFeatureMap");
                ids.arraySize = renderer.rendererFeatures.Count;
                ids.GetArrayElementAtIndex(ids.arraySize - 1).longValue = localId;
                data.ApplyModifiedPropertiesWithoutUndo();
            }
            feature.SetActive(true);
            var serialized = new SerializedObject(feature);
            var settings = serialized.FindProperty("m_Settings");
            // Match PC_Renderer. Reconstruct from depth so the GLB and Lit
            // surfaces share the same contacts without another normals pass.
            settings.FindPropertyRelative("AOMethod").intValue = 0;
            settings.FindPropertyRelative("Downsample").boolValue = false;
            settings.FindPropertyRelative("Source").intValue = 0;
            settings.FindPropertyRelative("NormalSamples").intValue = 1;
            settings.FindPropertyRelative("Samples").intValue = 1;
            settings.FindPropertyRelative("BlurQuality").intValue = 0;
            settings.FindPropertyRelative("AfterOpaque").boolValue = true;
            settings.FindPropertyRelative("Intensity").floatValue = .53f;
            settings.FindPropertyRelative("Radius").floatValue = .25f;
            settings.FindPropertyRelative("DirectLightingStrength").floatValue = .15f;
            settings.FindPropertyRelative("Falloff").floatValue = 38f;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(feature);
            EditorUtility.SetDirty(renderer);
        }

        private static void SetSerializedBool(SerializedObject so, string propName, bool value)
        {
            var p = so.FindProperty(propName);
            if (p != null) p.boolValue = value;
        }

        private static void SetSerializedInt(SerializedObject so, string propName, int value)
        {
            var p = so.FindProperty(propName);
            if (p != null) p.intValue = value;
        }

        private static void BuildLightingAndPostProcessing()
        {
            // Clean neutral-warm architectural ambient (zero lavender/purple cast on white ceilings!)
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color32(108, 112, 120, 255);
            RenderSettings.ambientEquatorColor = new Color32(146, 124, 102, 255);
            RenderSettings.ambientGroundColor = new Color32(66, 58, 52, 255);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = new Color32(36, 42, 56, 255);
            RenderSettings.fogDensity = 0.0046f;

            // Warm low golden-hour Moscow-City sunset slicing cleanly through panoramic glass
            var dirGo = new GameObject("DirectionalLight_Sunset");
            var dir = dirGo.AddComponent<Light>();
            dir.type = LightType.Directional;
            dir.color = new Color32(255, 182, 116, 255);
            dir.lightmapBakeType = LightmapBakeType.Mixed;
            RenderSettings.sun = dir;
            dir.intensity = 1.58f;
            dir.shadows = LightShadows.Soft;
            dir.shadowStrength = .70f;
            dirGo.transform.rotation = Quaternion.Euler(14f, 114f, 0f);

            // Global URP Post-Processing Volume (ACES + Calibrated Bloom + ColorAdjustments + Subtle Vignette)
            var volGo = new GameObject("GlobalPostProcessVolume");
            var vol = volGo.AddComponent<Volume>();
            vol.isGlobal = true;
            vol.priority = 1f;

            var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(ProfilePath);
            if (profile == null)
            {
                profile = ScriptableObject.CreateInstance<VolumeProfile>();
                AssetDatabase.CreateAsset(profile, ProfilePath);
            }
            profile.components.RemoveAll(component => component == null);

            var tonemapping = GetVolumeOverride<Tonemapping>(profile);
            tonemapping.mode.overrideState = true;
            tonemapping.mode.value = TonemappingMode.ACES;

            var bloom = GetVolumeOverride<Bloom>(profile);
            bloom.threshold.Override(1.15f);
            bloom.intensity.Override(.24f);
            bloom.scatter.Override(.48f);
            bloom.tint.Override(new Color32(255, 228, 190, 255));

            var split = GetVolumeOverride<SplitToning>(profile);
            split.shadows.Override(new Color32(128, 128, 128, 255));
            split.highlights.Override(new Color32(146, 134, 118, 255));
            split.balance.Override(4f);
            var colorAdj = GetVolumeOverride<ColorAdjustments>(profile);
            colorAdj.postExposure.Override(.17f);
            colorAdj.contrast.Override(12f);
            colorAdj.saturation.Override(7f);

            var vignette = GetVolumeOverride<Vignette>(profile);
            vignette.intensity.Override(.16f);
            vignette.smoothness.Override(.48f);
            var grain = GetVolumeOverride<FilmGrain>(profile);
            grain.type.Override(FilmGrainLookup.Thin1);
            grain.intensity.Override(.07f);

            var lgg = GetVolumeOverride<LiftGammaGain>(profile);
            lgg.lift.overrideState = true;
            lgg.lift.value = new Vector4(1f, 1f, 1.003f, .003f);
            lgg.gamma.overrideState = true;
            lgg.gamma.value = new Vector4(1.008f, 1.002f, .996f, .060f);
            lgg.gain.overrideState = true;
            lgg.gain.value = new Vector4(1.035f, 1.015f, 0.985f, 0.015f);

            foreach (var effect in profile.components) EditorUtility.SetDirty(effect);
            EditorUtility.SetDirty(profile);
            vol.sharedProfile = profile;
        }

        private static T GetVolumeOverride<T>(VolumeProfile profile) where T : VolumeComponent
        {
            if (profile.TryGet<T>(out var existing)) return existing;
            var component = profile.Add<T>(true);
            AssetDatabase.AddObjectToAsset(component, profile);
            return component;
        }

        private static Dictionary<string, Material> CreateArchitecturalMaterials()
        {
            if (!RuntimeModelLoader.UrpLitShader)
                throw new InvalidOperationException("No supported shader for Floor 1 architectural materials.");
            var dict = new Dictionary<string, Material>(StringComparer.OrdinalIgnoreCase);
            dict["marble_lobby_cream"] = BuildPbrArchMat("marble_lobby_cream", new Color32(226, 220, 208, 255), 0.025f, 0.63f, new Vector2(20f, 20f));
            dict["marble_black"] = BuildPbrArchMat("marble_black", new Color32(34, 36, 42, 255), 0.04f, 0.61f, new Vector2(8f, 8f));
            dict["lobby_runner_burgundy"] = BuildPbrArchMat("lobby_runner_burgundy", new Color32(118, 26, 40, 255), 0.02f, 0.24f, new Vector2(2f, 6f));
            dict["office_carpet_modular"] = BuildPbrArchMat("office_carpet_modular", new Color32(66, 68, 76, 255), 0.02f, 0.20f, new Vector2(12f, 24f));
            dict["concrete_boardformed"] = BuildPbrArchMat("concrete_boardformed", new Color32(118, 114, 110, 255), 0.04f, 0.30f, new Vector2(4f, 2f));
            dict["travertine_honed"] = BuildPbrArchMat("travertine_honed", new Color32(208, 194, 172, 255), 0.02f, 0.27f, new Vector2(1.5f, 4f));
            dict["walnut_wood_slat"] = BuildPbrArchMat("walnut_wood_slat", new Color32(108, 68, 44, 255), 0.06f, 0.46f, new Vector2(3f, 2f));
            dict["brushed_steel"] = BuildPbrArchMat("brushed_steel", new Color32(162, 168, 174, 255), 0.86f, 0.64f, new Vector2(2f, 2f));
            dict["architectural_bronze"] = BuildPbrArchMat("architectural_bronze", new Color32(184, 146, 82, 255), 0.88f, 0.70f, new Vector2(2f, 2f));

            // Clean warm-neutral architectural ceiling plaster (zero cool blue-lavender cast!)
            var ceilingMat = SaveGeneratedMat("CeilingArchitecturalPlaster",
                RuntimeModelLoader.CreateUrpLitMaterial(new Color32(204, 198, 190, 255), 0.03f, 0.24f, new Color(0.022f, 0.018f, 0.014f)));
            dict["ceiling_plaster"] = ceilingMat;

            // Emissive Art-Deco Opal Pendant Diffuser & Warm Ceiling Cove Strip
            dict["pendant_opal"] = SaveGeneratedMat("PendantOpalDiffuser",
                RuntimeModelLoader.CreateUrpLitMaterial(new Color32(255, 244, 220, 255), 0.05f, 0.5f, new Color(1.65f, 1.38f, 1.06f)));
            dict["ceiling_cove"] = SaveGeneratedMat("CeilingCoveWarmGlow",
                RuntimeModelLoader.CreateUrpLitMaterial(new Color32(255, 224, 172, 255), 0.05f, 0.4f, new Color(2.4f, 1.85f, 1.15f)));
            dict["velvet_wine"] = SaveGeneratedMat("VeronikaVelvetWine",
                RuntimeModelLoader.CreateUrpLitMaterial(new Color32(124, 19, 43, 255), 0.02f, 0.22f));
            dict["dark_walnut"] = SaveGeneratedMat("DarkWalnutExecutive",
                RuntimeModelLoader.CreateUrpLitMaterial(new Color32(76, 46, 28, 255), 0.06f, 0.42f));
            dict["plaque"] = SaveGeneratedMat("EntropicPatinatedBronze",
                RuntimeModelLoader.CreateUrpLitMaterial(new Color32(49, 33, 25, 255), 0.65f, 0.40f));
            dict["letter_brass"] = SaveGeneratedMat("EntropicSatinBrass",
                RuntimeModelLoader.CreateUrpLitMaterial(new Color32(204, 158, 86, 255), 0.82f, 0.56f,
                    new Color(0.06f, 0.032f, 0.010f)));
            var beaconShader = Shader.Find("HowToVibeCoder/AviationBeacon");
            dict["aviation_beacon"] = SaveGeneratedMat("AviationBeacon", beaconShader && beaconShader.isSupported
                ? new Material(beaconShader)
                : RuntimeModelLoader.CreateUrpLitMaterial(new Color(1f, .165f, .102f), emission: new Color(1f, .165f, .102f)));
            dict["banker_green"] = SaveGeneratedMat("BankerLampGreen",
                RuntimeModelLoader.CreateUrpLitMaterial(new Color32(26, 112, 66, 255), 0.1f, 0.65f, new Color(0.25f, 0.95f, 0.45f)));

            // Translucent URP Curtain-Wall Skyscraper Glass with real specular & reflection probe response
            var glass = new Material(RuntimeModelLoader.UrpLitShader);
            glass.name = "CurtainGlass";
            if (glass.HasProperty("_Surface")) glass.SetFloat("_Surface", 1f);
            if (glass.HasProperty("_Blend")) glass.SetFloat("_Blend", 0f);
            if (glass.HasProperty("_SrcBlend")) glass.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            if (glass.HasProperty("_DstBlend")) glass.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            if (glass.HasProperty("_ZWrite")) glass.SetFloat("_ZWrite", 0f);
            glass.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            if (glass.HasProperty("_BaseColor")) glass.SetColor("_BaseColor", new Color(0.14f, 0.22f, 0.34f, 0.095f));
            if (glass.HasProperty("_Metallic")) glass.SetFloat("_Metallic", 0.18f);
            if (glass.HasProperty("_Smoothness")) glass.SetFloat("_Smoothness", 0.97f);
            glass.SetFloat("_SpecularHighlights", 1f);
            glass.DisableKeyword("_SPECULARHIGHLIGHTS_OFF");
            glass.renderQueue = 3000;
            dict["glass"] = SaveGeneratedMat("CurtainGlass", glass);
            var architecturalGlass = new Material(dict["glass"]);
            architecturalGlass.SetColor("_BaseColor", new Color(.36f, .67f, .60f, .15f));
            architecturalGlass.SetFloat("_SrcBlend", (float)BlendMode.One);
            architecturalGlass.EnableKeyword("_ALPHAPREMULTIPLY_ON");
            architecturalGlass.SetOverrideTag("RenderType", "Transparent");
            architecturalGlass.SetFloat("_Metallic", .02f);
            architecturalGlass.SetShaderPassEnabled("ShadowCaster", false);
            dict["architectural_glass"] = SaveGeneratedMat("Floor1_Glass_Architectural", architecturalGlass);
            var edgeGlass = new Material(dict["architectural_glass"]);
            edgeGlass.SetColor("_BaseColor", new Color(.21f, .62f, .52f, .64f));
            edgeGlass.SetFloat("_Smoothness", .93f);
            dict["glass_edge"] = SaveGeneratedMat("Floor1_Glass_CutEdge", edgeGlass);
            var transomGlass = new Material(dict["glass"]);
            transomGlass.SetColor("_BaseColor", new Color(.22f, .34f, .40f, .24f));
            dict["transom_glass"] = SaveGeneratedMat("OfficeTransomGlass", transomGlass);
            dict["black_steel"] = SaveGeneratedMat("BlackenedTransomSteel",
                RuntimeModelLoader.CreateUrpLitMaterial(new Color32(47, 49, 47, 255), .48f, .32f));
            var smokedWalnut = new Material(dict["walnut_wood_slat"]);
            smokedWalnut.SetColor("_BaseColor", new Color32(164, 149, 135, 255));
            dict["smoked_walnut"] = SaveGeneratedMat("SmokedWalnutPanels", smokedWalnut);

            // Real Illuminated Moscow-City Night Skyscraper Window Texture + HDR Emission Materials
            Texture2D skylineTex = GenerateAndSaveSkylineWindowsTexture();
            var skylineWarm = new Material(RuntimeModelLoader.UrpLitShader);
            skylineWarm.name = "MoscowCitySkyline";
            if (skylineWarm.HasProperty("_BaseColor")) skylineWarm.SetColor("_BaseColor", new Color32(22, 26, 38, 255));
            if (skylineWarm.HasProperty("_Metallic")) skylineWarm.SetFloat("_Metallic", 0.42f);
            if (skylineWarm.HasProperty("_Smoothness")) skylineWarm.SetFloat("_Smoothness", 0.65f);
            if (skylineTex != null)
            {
                if (skylineWarm.HasProperty("_BaseMap"))
                {
                    skylineWarm.SetTexture("_BaseMap", skylineTex);
                    skylineWarm.SetTextureScale("_BaseMap", new Vector2(1.65f, 2.25f));
                }
                if (skylineWarm.HasProperty("_EmissionMap"))
                {
                    skylineWarm.EnableKeyword("_EMISSION");
                    skylineWarm.SetTexture("_EmissionMap", skylineTex);
                    skylineWarm.SetTextureScale("_EmissionMap", new Vector2(1.65f, 2.25f));
                    skylineWarm.SetColor("_EmissionColor", new Color(.94f,.79f,.67f));
                }
            }
            dict["skyline"] = SaveGeneratedMat("MoscowCitySkyline", skylineWarm);

            var skylineCool = new Material(dict["skyline"]);
            skylineCool.name = "MoscowCitySkyline_Cool";
            if (skylineCool.HasProperty("_EmissionColor"))
            {
                skylineCool.SetColor("_EmissionColor", new Color(.62f,.84f,1.04f));
            }
            dict["skyline_cool"] = SaveGeneratedMat("MoscowCitySkyline_Cool", skylineCool);

            var crown=new Material(dict["skyline_cool"]);
            crown.SetTextureScale("_BaseMap",new Vector2(1.3f,.13f));
            crown.SetTextureScale("_EmissionMap",new Vector2(1.3f,.13f));
            dict["skyline_crown"]=SaveGeneratedMat("SkylineCrown",crown);
            var skyShader = Shader.Find("Skybox/Moscow City Twilight");
            if (!skyShader || !skyShader.isSupported) skyShader = Shader.Find("Skybox/Procedural");
            if (skyShader && skyShader.isSupported)
                RenderSettings.skybox = SaveGeneratedMat("MoscowTwilightSky", new Material(skyShader));
            RenderSettings.defaultReflectionMode = DefaultReflectionMode.Skybox;
            return dict;
        }

        private static Material SaveGeneratedMat(string assetName, Material mat)
        {
            // URP revalidates material keywords on import. EmissiveIsBlack would
            // disable the visible emission even when the HDR color and map are set.
            if (mat.IsKeywordEnabled("_EMISSION"))
                mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.BakedEmissive;
            string path = $"{MaterialsDir}/{assetName}.mat";
            var existing = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (existing != null)
            {
                EditorUtility.CopySerialized(mat, existing);
                existing.name = assetName;
                EditorUtility.SetDirty(existing);
                UnityEngine.Object.DestroyImmediate(mat);
                return existing;
            }
            AssetDatabase.CreateAsset(mat, path);
            return mat;
        }

        /// <summary>
        /// Procedurally generates a crisp 1024x2048 Moscow-City 2026 Class-A glass curtain-wall facade PNG
        /// with realistic continuous lit open-office floor strips, dark mirror spandrels, thin aluminum mullions,
        /// and twilight sky sheen so the panoramic skyline outside Floor 1 looks genuinely architectural!
        /// </summary>
        private static Texture2D GenerateAndSaveSkylineWindowsTexture()
        {
            const int W = 1024;
            const int H = 2048;
            string assetPath = $"{MaterialsDir}/SkylineWindows.png";
            string fullPath = Path.Combine(Application.dataPath, "Materials", "Generated", "SkylineWindows.png");

            var tex = new Texture2D(W, H, TextureFormat.RGBA32, false);
            var mullionDark = new Color32(10, 14, 22, 255);
            var spandrelDark = new Color32(16, 22, 34, 255);
            var pixels = new Color32[W * H];

            var rng = new System.Random(2026);
            const int cols = 24;   // sleek vertical curtain-wall bays (~42px each)
            const int rows = 56;   // crisp office floors (~36px each)
            int cellW = W / cols;
            int cellH = H / rows;

            for (int r = 0; r < rows; r++)
            {
                bool mechanicalFloor = (r % 15 == 0);
                bool skyLobby = (r == rows - 2 || r == rows - 1 || r == rows / 2);
                // Real skyscrapers have coherent lit office suites (multi-bay contiguous strips!), not random polka dots
                int suiteRemaining = 0;
                bool suiteLit = false;
                Color32 suiteCol = new Color32(255, 222, 168, 255);
                float suiteIntensity = 1f;

                for (int c = 0; c < cols; c++)
                {
                    if (suiteRemaining <= 0)
                    {
                        suiteRemaining = skyLobby ? cols : (2 + rng.Next(5));
                        double pLit = skyLobby ? 0.88 : (mechanicalFloor ? 0.06 : 0.34);
                        suiteLit = rng.NextDouble() < pLit;
                        double roll = rng.NextDouble();
                        if (skyLobby)
                            suiteCol = new Color32(255, 228, 178, 255);
                        else if (roll < 0.44)
                            suiteCol = new Color32(255, 214, 152, 255); // warm 3000K architectural office
                        else if (roll < 0.72)
                            suiteCol = new Color32(246, 238, 224, 255); // neutral 4200K open-space
                        else if (roll < 0.90)
                            suiteCol = new Color32(182, 218, 248, 255); // cool cyan tech / conference floor
                        else
                            suiteCol = new Color32(255, 178, 108, 255); // warm golden executive suite
                        suiteIntensity = 0.72f + 0.28f * (float)rng.NextDouble();
                    }
                    suiteRemaining--;

                    // Slight per-bay variation (blinds / monitors / desk shadow)
                    bool bayLit = suiteLit && (rng.NextDouble() > 0.14);
                    float bayDim = 0.82f + 0.18f * (float)rng.NextDouble();

                    int x0 = c * cellW;
                    int y0 = r * cellH;
                    float heightNorm = r / (float)rows;
                    // Unlit mirror-glass reflects twilight sky gradient (warmer low, cool cobalt higher)
                    byte unlitR = (byte)Mathf.Clamp(22 + (1f - heightNorm) * 20 + rng.Next(6), 0, 255);
                    byte unlitG = (byte)Mathf.Clamp(26 + (1f - heightNorm) * 14 + rng.Next(6), 0, 255);
                    byte unlitB = (byte)Mathf.Clamp(42 + heightNorm * 18 + rng.Next(8), 0, 255);

                    for (int dy = 0; dy < cellH; dy++)
                    {
                        int py = y0 + dy;
                        if (py >= H) continue;
                        // Bottom 28% = opaque floor slab spandrel glass; top 6% = horizontal transom
                        bool isSpandrel = (dy < (int)(cellH * 0.28f));
                        bool isTransom = (dy >= cellH - 2);
                        for (int dx = 0; dx < cellW; dx++)
                        {
                            int px = x0 + dx;
                            if (px >= W) continue;
                            bool isMullion = (dx == 0 || dx == cellW - 1);
                            if (isMullion || isTransom)
                            {
                                pixels[py * W + px] = mullionDark;
                            }
                            else if (isSpandrel)
                            {
                                pixels[py * W + px] = spandrelDark;
                            }
                            else if (bayLit)
                            {
                                // Realistic ceiling troffer brightness at top of glass, softer warm desk zone below
                                float t = (dy - cellH * 0.28f) / Mathf.Max(1f, cellH * 0.66f);
                                float shade = (0.58f + 0.42f * t * t) * suiteIntensity * bayDim;
                                pixels[py * W + px] = new Color32(
                                    (byte)Mathf.Clamp(suiteCol.r * shade, 0, 255),
                                    (byte)Mathf.Clamp(suiteCol.g * shade, 0, 255),
                                    (byte)Mathf.Clamp(suiteCol.b * shade, 0, 255),
                                    255);
                            }
                            else
                            {
                                float sheen = 0.85f + 0.22f * (dy / (float)cellH);
                                pixels[py * W + px] = new Color32(
                                    (byte)Mathf.Clamp(unlitR * sheen, 0, 255),
                                    (byte)Mathf.Clamp(unlitG * sheen, 0, 255),
                                    (byte)Mathf.Clamp(unlitB * sheen, 0, 255),
                                    255);
                            }
                        }
                    }
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply();
            File.WriteAllBytes(fullPath, tex.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(tex);

            AssetDatabase.ImportAsset(assetPath, ImportAssetOptions.ForceUpdate);
            var imp = AssetImporter.GetAtPath(assetPath) as TextureImporter;
            if (imp != null)
            {
                imp.wrapMode = TextureWrapMode.Repeat;
                imp.filterMode = FilterMode.Trilinear;
                imp.anisoLevel = 8;
                imp.sRGBTexture = true;
                imp.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(assetPath);
        }

        private static Material BuildPbrArchMat(string texPrefix, Color fallbackColor, float metallic, float smoothness, Vector2 tiling)
        {
            var mat = new Material(RuntimeModelLoader.UrpLitShader);
            mat.name = texPrefix;
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", fallbackColor);
            if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", metallic);
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", smoothness);

            string texBase = $"Assets/Textures/Architecture/{texPrefix}";
            var albedo = AssetDatabase.LoadAssetAtPath<Texture2D>($"{texBase}_albedo.png");
            var normal = AssetDatabase.LoadAssetAtPath<Texture2D>($"{texBase}_normal.png");
            var metSmooth = AssetDatabase.LoadAssetAtPath<Texture2D>($"{texBase}_metallic_smoothness.png");

            if (albedo != null && mat.HasProperty("_BaseMap"))
            {
                mat.SetTexture("_BaseMap", albedo);
                mat.SetTextureScale("_BaseMap", tiling);
                mat.SetColor("_BaseColor", Color.white);
            }
            if (normal != null && mat.HasProperty("_BumpMap"))
            {
                EnsureNormalMapImporter($"{texBase}_normal.png");
                mat.EnableKeyword("_NORMALMAP");
                mat.SetTexture("_BumpMap", normal);
                mat.SetTextureScale("_BumpMap", tiling);
                bool silkyStone = texPrefix.Contains("travertine") || texPrefix.Contains("marble");
                mat.SetFloat("_BumpScale", silkyStone ? 0.34f : 0.75f);
            }
            if (metSmooth != null && mat.HasProperty("_MetallicGlossMap"))
            {
                mat.EnableKeyword("_METALLICSPECGLOSSMAP");
                mat.SetTexture("_MetallicGlossMap", metSmooth);
                mat.SetTextureScale("_MetallicGlossMap", tiling);
            }

            return SaveGeneratedMat(texPrefix, mat);
        }

        private static void EnsureNormalMapImporter(string assetPath)
        {
            var importer = AssetImporter.GetAtPath(assetPath) as TextureImporter;
            if (importer != null && importer.textureType != TextureImporterType.NormalMap)
            {
                importer.textureType = TextureImporterType.NormalMap;
                importer.SaveAndReimport();
            }
        }

        private static void BuildFloorArchitecture(Transform parent, Floor1LayoutDto layout, Dictionary<string, Material> mats,
            out GameObject bossWallObj, out Transform northDoorLeft, out Transform northDoorRight)
        {
            float w = layout.bounds.width;
            float d = layout.bounds.depth;
            float h = layout.bounds.ceilingHeight;

            // Satin stone and the opaque ceiling bound the interior bounce.
            CreateBoxMesh(parent, "MarbleFloor", new Vector3(0f, -0.15f, 0f), new Vector3(w, 0.3f, d), mats["marble_lobby_cream"], true);
            CreateBoxMesh(parent, "CeilingSlab", new Vector3(0f, h + 0.15f, 0f), new Vector3(w, 0.3f, d), mats["ceiling_plaster"], true);

            // Art-Deco recessed warm ceiling light coves over Lobby Atrium & North Boss Atrium
            BuildCeilingLightCoves(parent, h, mats);

            // 2026 Moscow-City Architectural Dark-Charcoal Runners + Modular Office Carpets
            CreateBoxMesh(parent, "SouthLobbyRunner", new Vector3(0f, 0.013f, 9.78f), new Vector3(4.8f, 0.024f, 11.16f), mats["office_carpet_modular"], false);
            CreateBoxMesh(parent, "NorthBossRunner", new Vector3(0f, 0.013f, -18.35f), new Vector3(4.8f, 0.024f, 12.30f), mats["office_carpet_modular"], false);
            CreateBoxMesh(parent, "WestOpenspaceCarpet", new Vector3(-24.2f, 0.011f, -9.5f), new Vector3(22.4f, 0.018f, 53.0f), mats["office_carpet_modular"], false);
            CreateBoxMesh(parent, "EastWingCarpet", new Vector3(24.2f, 0.011f, -9.5f), new Vector3(22.4f, 0.018f, 53.0f), mats["office_carpet_modular"], false);
            CreateBoxMesh(parent, "NorthWingCarpet", new Vector3(0f, 0.011f, -30.5f), new Vector3(26.0f, 0.018f, 12.2f), mats["office_carpet_modular"], false);

            // Panoramic Moscow-City Curtain-Wall Perimeter Glass + Steel Mullions + Illuminated Night Skyscrapers + Twilight Sky Dome
            BuildPerimeterSkyline(parent, w * 0.5f, d * 0.5f, h, mats);

            // 19 Interior Concrete Wall Bays from Floor1_Layout.json + Walnut Wood-Slat Feature Panels
            if (layout.interiorWallBays != null)
            {
                for (int i = 0; i < layout.interiorWallBays.Length; i++)
                {
                    var bay = layout.interiorWallBays[i];
                    BuildDetailedArchitecturalWall(parent, i, bay, mats);
                }
            }

            // 10 Travertine Columns with Architectural Bronze Base & Crown Trim
            if (layout.pillars != null)
            {
                for (int i = 0; i < layout.pillars.Length; i++)
                {
                    var pil = layout.pillars[i];
                    Vector3 c = ToV3(pil.center);
                    CreateBoxMesh(parent, $"TravertinePillar_{i}", new Vector3(c.x, h * 0.5f, c.z),
                        new Vector3(pil.halfW * 2f, h, pil.halfD * 2f), mats["travertine_honed"], true);
                    CreateBoxMesh(parent, $"PillarBronzeBase_{i}", new Vector3(c.x, 0.35f, c.z),
                        new Vector3(pil.halfW * 2.10f, 0.7f, pil.halfD * 2.10f), mats["architectural_bronze"], false);
                    CreateBoxMesh(parent, $"PillarBronzeCrown_{i}", new Vector3(c.x, h - 0.35f, c.z),
                        new Vector3(pil.halfW * 2.12f, 0.55f, pil.halfD * 2.12f), mats["architectural_bronze"], false);
                    // The two junction columns straddle a partition running along Z.
                    bool acrossX = Mathf.Abs(c.z + 4f) < .1f;
                    foreach (int side in new[] { -1, 1 })
                    {
                        Vector3 normal = (acrossX ? Vector3.right : Vector3.forward) * side;
                        BuildDecoSconce(parent, c + Vector3.up * 2.9f + normal * (acrossX ? pil.halfW : pil.halfD), normal, mats);
                    }
                }
            }

            // Point the reader and its accent light toward the signed corridor face.
            if (layout.roomDoors != null)
            {
                for (int i = 0; i < layout.roomDoors.Length; i++)
                {
                    var rd = layout.roomDoors[i];
                    Vector3 dp = ToV3(rd.position);
                    var door = PlaceModel(parent, "tech_door_aaa", dp, rd.exitSignZ < 0 ? 180f : 0f);
                    door.name = $"TechDoor_{i}";
                    var blocker = door.AddComponent<BoxCollider>();
                    blocker.center = new Vector3(0f, 1.41f, 0f);
                    blocker.size = new Vector3(2.32f, 2.82f, .20f);
                    var frieze = CreateBoxMesh(parent, $"DoorWalnutFrieze_{i}", dp + Vector3.up * 3.025f,
                        new Vector3(2.29f, .39f, .32f), mats["dark_walnut"], false);
                    CreateBoxMesh(parent, $"DoorSteppedCap_{i}", dp + Vector3.up * 3.25f,
                        new Vector3(2.40f, .06f, .38f), mats["architectural_bronze"], false);
                    string key = rd.kind == "tech_utility" ? "decal_door_tech" : rd.kind == "tech_staff" ? "decal_door_service" : rd.kind;
                    var outward = frieze.transform.forward * rd.exitSignZ;
                    var mount = frieze.transform.TransformPoint(Vector3.forward * (rd.exitSignZ * .5f));
                    ArchPlate(parent, key, rd.plaqueRu, mount + outward * (SatinPlateThickness * .5f),
                        rd.exitSignZ < 0 ? 0 : 180, 1.30f, .23f, mats);
                    if (key == rd.kind) CreateBoxMesh(parent, $"TechDoorExitSign_{i}", dp + new Vector3(0, 3.38f, rd.exitSignZ * .15f), new Vector3(.46f, .16f, .08f), mats["banker_green"], false);

                    var lightGo = new GameObject($"TechDoorCorridorLight_{i}");
                    lightGo.transform.SetParent(parent, false);
                    lightGo.transform.position = dp + new Vector3(0f, 2.7f, rd.exitSignZ * 1.25f);
                    var pl = lightGo.AddComponent<Light>();
                    pl.type = LightType.Point;
                    pl.color = new Color(1f, 0.82f, 0.56f);
                    pl.intensity = .65f;
                    pl.range = 8.5f;
                    pl.shadows = LightShadows.None;
                }
            }

            // Staff-only west exit. The wall remains solid behind this door; the
            // squad emerges on the signed side, six metres from the west workstations.
            Vector3 exitPosition = new Vector3(-9.78f,0,8.35f);
            var westExit=PlaceModel(parent,"tech_door_aaa",exitPosition,270);
            westExit.name="WestStaffDoor";
            ArchPlate(parent,"decal_door_service","СЛУЖЕБНЫЙ ВХОД",exitPosition + new Vector3(-.19f,3.02f,0),90,1.92f,.35f,mats);

            // Central Armored Elevator Core (9m x 9m) + Sliding North Doors
            var coreRoot = new GameObject("CentralElevatorCore");
            coreRoot.transform.SetParent(parent, false);
            var walls = layout.landmarks.centralElevatorCore.walls;
            for (int i = 0; i < walls.Length; i++)
            {
                CreateBoxMesh(coreRoot.transform, $"ElevatorCoreWall_{i}_{walls[i].role}",
                    ToV3(walls[i].center), ToV3(walls[i].size), mats["marble_black"], true);
            }

            BuildLiftPortals(coreRoot.transform, mats, out northDoorLeft, out northDoorRight);
            // Destructible Boss Arena Partition Wall (0, 2.1, -15.8)
            bossWallObj = CreateBoxMesh(parent, "DestructibleBossArenaWall", new Vector3(0f, 2.1f, -15.8f), new Vector3(8.2f, 4.2f, 0.24f), mats["glass"], true);

            // ALL 36 Warm Art-Deco Architectural Pendant Fixtures with Emissive Opal Diffusers + Warm Tungsten Point Lights!
            // (URP Forward+ handles all 36 interior lights cleanly with ZERO 4-light popping!)
            var pendantCoords = ParsePendantLightsXZ();
            if (pendantCoords.Count > 0)
            {
                var pendantRoot = new GameObject("ArtDeco_Pendants_36");
                pendantRoot.transform.SetParent(parent, false);

                for (int i = 0; i < pendantCoords.Count; i++)
                {
                    Vector2 xz = pendantCoords[i];
                    var fixtureRoot = PlaceModel(pendantRoot.transform,"prop_pendant_lamp",new Vector3(xz.x,h,xz.y));
                    // Warm tungsten PointLight illuminating every wing evenly (Forward+)
                    var lGo = new GameObject($"PendantLight_{i}");
                    lGo.transform.SetParent(fixtureRoot.transform, false);
                    lGo.transform.localPosition = new Vector3(0f,-1.33f,0f);
                    var pl = lGo.AddComponent<Light>();
                    pl.type = LightType.Point;
                    pl.color = new Color(1,.95f,.88f);
                    pl.intensity = 2.3f;
                    pl.range = 19.5f;
                    pl.shadows = LightShadows.None;
                }
            }
        }

        private static Transform FixtureRoot(Transform parent, string name, Vector3 position, Vector3 outward)
        {
            var root = new GameObject(name).transform;
            root.SetParent(parent, false);
            root.SetPositionAndRotation(position, Quaternion.LookRotation(outward));
            return root;
        }

        private static void FixtureBox(Transform root, string name, Vector3 offset, Vector3 size, Material mat)
        {
            CreateBoxMesh(root, name, root.TransformPoint(offset), size, mat, false);
        }

        private static void BuildDetailedArchitecturalWall(Transform parent, int index, WallBayDto bay, Dictionary<string, Material> mats)
        {
            Vector3 size = ToV3(bay.size);
            float length = Mathf.Max(size.x, size.z), depth = Mathf.Min(size.x, size.z), h = size.y;
            var root = FixtureRoot(parent, $"WallBay_{index}_{bay.zone}", ToV3(bay.center) - Vector3.up * (h / 2),
                size.x >= size.z ? Vector3.forward : Vector3.right);
            bool transom = h < 4.5f;
            var collider = root.gameObject.AddComponent<BoxCollider>();
            float envelope = h + (transom ? 1.45f : 0);
            collider.center = Vector3.up * (envelope / 2);
            collider.size = new Vector3(length, envelope, depth);
            void Course(string name, float bottom, float top, float projection, string material)
            {
                FixtureBox(root, name, Vector3.up * ((bottom + top) / 2),
                    new Vector3(length, top - bottom, depth + 2 * projection), mats[material]);
            }
            Course("BronzePlinth", 0, .16f, .03f, "plaque");
            Course("RecessedWalnut", .16f, 1.18f, -.012f, "smoked_walnut");
            for (float x = 0.45f; x < length - .03f; x += .90f)
                FixtureBox(root, "WalnutBatten", new Vector3(x - length / 2, .67f, 0),
                    new Vector3(.048f, 1.02f, depth + .018f), mats["dark_walnut"]);
            Course("BrassDadoRail", 1.18f, 1.25f, .035f, "architectural_bronze");

            float upper = h - .10f - 1.25f;
            int panels = Mathf.Max(1, Mathf.RoundToInt(length / 2.8f));
            float pitch = length / panels;
            for (int p = 0; p < panels; p++)
            {
                float x = -length / 2 + pitch * p;
                FixtureBox(root, "TravertinePanel", new Vector3(x + pitch / 2, 1.25f + upper / 2, 0),
                    new Vector3(pitch, upper, depth), mats["travertine_honed"]);
                if (p > 0)
                    FixtureBox(root, "PilasterReveal", new Vector3(x, 1.25f + upper / 2, 0),
                        new Vector3(.055f, upper, depth + .045f), mats["architectural_bronze"]);
            }
            Course("CorniceBed", h - .10f, h - .048f, .022f, "plaque");
            Course("CorniceLip", h - .048f, h, .04f, "architectural_bronze");
            if (transom)
            {
                FixtureBox(root, "TintedOfficeGlass", Vector3.up * (h + .725f),
                    new Vector3(length - .04f, 1.40f, .022f), mats["transom_glass"]);
                foreach (float y in new[] { .028f, 1.09f, 1.422f })
                    FixtureBox(root, "TransomRail", Vector3.up * (h + y),
                        new Vector3(length, .055f, .073f), mats["black_steel"]);
                for (int p = 0; p <= panels; p++)
                    FixtureBox(root, "TransomMullion", new Vector3(Mathf.Lerp(.025f - length / 2, length / 2 - .025f, (float)p / panels), h + .725f, 0),
                        new Vector3(.05f, 1.45f, .068f), mats["black_steel"]);
            }

            // The tarot booth already has its own two lit pilasters; keep its banner unobstructed.
            if (bay.zone == "veronika_backwall") return;
            for (int face = -1; face <= 1; face += 2)
            {
                Vector3 normal = root.forward * face;
                float surface = face * depth / 2;
                float lampX = panels == 1 ? 0 : .5f * (pitch - length);
                if (bay.zone == "north_partition_inner") lampX = Mathf.Sign(root.position.x) * (length / 2 - pitch / 2);
                BuildDecoSconce(root, root.TransformPoint(new Vector3(lampX, 2.72f, surface)), normal, mats);
                if (panels >= 4)
                    BuildDecoSconce(root, root.TransformPoint(new Vector3(-lampX - pitch * .53f, 2.72f, surface)), normal, mats);
                // Only the two long partitions have a spare travertine panel over a lobby sofa.
                bool westLounge = bay.zone == "west_atrium_partition" && face == 1;
                bool eastLounge = bay.zone == "east_atrium_partition" && face == -1;
                if (panels == 4 && (westLounge || eastLounge))
                {
                    var mount = root.TransformPoint(new Vector3(-pitch / 2, 2.15f, surface + face * .002f));
                    BuildLoungeManifesto(root, mount, normal, eastLounge);
                }
                if (length > 4)
                {
                    float artX = panels == 1 ? -1 : -lampX;
                    // Keep art clear of the atrium columns at the inner ends.
                    if (bay.zone == "north_partition_inner") artX = 0;
                    float artHeight = bay.zone == "arsenal_glass_sidelight" ? 2.91f : 2.29f;
                    BuildFramedPoster(root, root.TransformPoint(new Vector3(artX, artHeight, surface + face * .025f)),
                        normal, (index + face + 1) % 2 == 0, mats);
                }
            }
        }

        private static void BuildDecoSconce(Transform parent, Vector3 anchor, Vector3 normal, Dictionary<string, Material> mats)
        {
            var root = FixtureRoot(parent, "DecoWallSconce", anchor, normal);
            FixtureBox(root, "SteppedBackplate", new Vector3(0, 0, .036f), new Vector3(.30f, .78f, .072f), mats["plaque"]);
            FixtureBox(root, "BrassBracket", new Vector3(0, -.20f, .12f), new Vector3(.19f, .23f, .24f), mats["architectural_bronze"]);
            for (int rib = -1; rib <= 1; rib++)
            {
                float height = rib == 0 ? .61f : .43f;
                float x = rib * .085f;
                FixtureBox(root, "OpalFin", new Vector3(x, height / 2 - .15f, .185f),
                    new Vector3(.072f, height, .085f), mats["pendant_opal"]);
                FixtureBox(root, "BrassFerrule", new Vector3(x, height - .14f, .185f),
                    new Vector3(.078f, .025f, .095f), mats["architectural_bronze"]);
            }
            CreatePointLight(root, "OpalLight", new Vector3(0, .14f, .62f),
                new Color32(255, 179, 107, 255), .24f, 3.6f, scaleForScene: false);
        }

        private static void BuildFramedPoster(Transform parent, Vector3 anchor, Vector3 normal, bool city, Dictionary<string, Material> mats)
        {
            float yaw = Quaternion.LookRotation(normal).eulerAngles.y;
            var frame = PlaceModel(parent, city ? "prop_wall_art" : "prop_poster_frame", anchor, yaw);
            if (city) frame.transform.localScale = new Vector3(.75f, 1.47f, 1);
            BuildSign(parent, city ? "decal_poster_moscow_city" : "decal_poster_option",
                city ? "ТЕХНО-СИТИ" : "РАБОТАЕМ ЗА ОПЦИОН", anchor + normal * .046f, yaw + 180, .8f, 1.10f, mats);
        }

        private static void BuildLoungeManifesto(Transform wall, Vector3 mount, Vector3 normal, bool promptEdition)
        {
            var frame = PlaceModel(wall, "prop_poster_frame", mount, Quaternion.LookRotation(normal).eulerAngles.y);
            frame.name = promptEdition ? "Manifesto_Prompts" : "Manifesto_StockOptions";
            if (!promptEdition) return; // The framed payroll print has its own RU/EN/ZH artwork.

            // Same brass fillet and matboard, with a second broadside printed in midnight blue.
            Floor1AAAUpgradeIngestor.ReplaceFinish(frame, "Poster_EditorialPrint", LobbyFinish("BookNavy"));
            var paper = frame.transform;
            var ivory = LobbyFinish("A4Paper");
            FixtureBox(paper, "TabShadow", new Vector3(-.018f, .14f, .021f), new Vector3(.45f, .25f, .002f), LobbyFinish("BookTerra"));
            FixtureBox(paper, "TabKey", new Vector3(0, .16f, .024f), new Vector3(.45f, .25f, .002f), ivory);

            var font = OfficeSignageBuilder.LoadUnboundedPlateFont();
            void PrintLine(string name, string copy, float y, float width, float height, float typeSize, Color32 ink)
            {
                var line = new GameObject(name, typeof(RectTransform)).AddComponent<TMPro.TextMeshPro>();
                line.transform.SetParent(paper, false);
                line.transform.localPosition = new Vector3(0, y, .028f);
                line.transform.localRotation = Quaternion.Euler(0, 180f, 0);
                line.rectTransform.sizeDelta = new Vector2(width, height);
                line.font = font;
                line.fontSizeMax = line.fontSize = typeSize;
                line.fontSizeMin = .1f;
                line.enableAutoSizing = true;
                line.textWrappingMode = TMPro.TextWrappingModes.NoWrap;
                line.alignment = TMPro.TextAlignmentOptions.Center;
                line.color = ink;
                line.text = copy;
                line.ForceMeshUpdate();
            }
            PrintLine("KeyLegend", "TAB", .16f, .37f, .19f, 1.8f, new Color32(32, 44, 58, 255));
            PrintLine("TitleInscription", "ПИШИ КОД ПРОМПТАМИ", -.16f, .66f, .10f, .65f, new Color32(249, 235, 203, 255));
            PrintLine("FooterInscription", "ДУМАТЬ ВРЕДНО - ЖМИ TAB!", -.34f, .63f, .07f, .40f, new Color32(226, 204, 172, 255));
        }

        private static void BuildCeilingLightCoves(Transform parent, float h, Dictionary<string, Material> mats)
        {
            var coveRoot = new GameObject("ArtDeco_CeilingCoves");
            coveRoot.transform.SetParent(parent, false);

            // Recessed bronze coffer ribs + warm glowing cove strips over South Lobby & North Boss Atrium
            float coveY = h - 0.18f;
            float[] zStrips = { 13.0f, 8.0f, 3.0f, -11.5f, -16.5f, -21.5f };
            for (int i = 0; i < zStrips.Length; i++)
            {
                float z = zStrips[i];
                CreateBoxMesh(coveRoot.transform, $"CeilingBeam_{i}", new Vector3(0f, h - 0.10f, z), new Vector3(14.5f, 0.24f, 0.45f), mats["architectural_bronze"], false);
                CreateBoxMesh(coveRoot.transform, $"CeilingCoveGlow_{i}", new Vector3(0f, coveY - 0.06f, z), new Vector3(13.8f, 0.08f, 0.22f), mats["ceiling_cove"], false);
            }

            // Longitudinal Lobby & Boss Atrium perimeter cornice cove strips
            foreach (float side in new[] { -7.2f, 7.2f })
            {
                CreateBoxMesh(coveRoot.transform, $"LobbyCoveRun_{side}", new Vector3(side, coveY, 8.0f), new Vector3(0.22f, 0.09f, 13.5f), mats["ceiling_cove"], false);
                CreateBoxMesh(coveRoot.transform, $"BossCoveRun_{side}", new Vector3(side, coveY, -16.5f), new Vector3(0.22f, 0.09f, 15.0f), mats["ceiling_cove"], false);
            }

            // A lower coffered canopy over the desk stays in the player's sightline;
            // the tall atrium coffers remain visible beyond its open sides.
            Transform ceiling = coveRoot.transform;
            CreateBoxMesh(ceiling, "ReceptionCanopySoffit", new Vector3(0f, 4.83f, 13.65f), new Vector3(9.2f, 0.18f, 5.5f), mats["dark_walnut"], false);
            for (int i = -2; i <= 2; i++)
            {
                float x = i * 2.2f;
                CreateBoxMesh(ceiling, $"WalnutCofferRail_{i}", new Vector3(x, 4.65f, 13.65f), new Vector3(0.18f, 0.24f, 5.5f), mats["walnut_wood_slat"], false);
                CreateBoxMesh(ceiling, $"BrassRailInlay_{i}", new Vector3(x, 4.52f, 13.65f), new Vector3(0.04f, 0.025f, 5.5f), mats["architectural_bronze"], false);
            }
            for (int i = 0; i < 4; i++)
            {
                float z = 11.02f + 1.74f * i;
                CreateBoxMesh(ceiling, $"WalnutCofferCross_{i}", new Vector3(0f, 4.63f, z), new Vector3(9.2f, 0.26f, 0.22f), mats["dark_walnut"], false);
                CreateBoxMesh(ceiling, $"BrassCrossInlay_{i}", new Vector3(0f, 4.49f, z), new Vector3(9.2f, 0.02f, 0.04f), mats["architectural_bronze"], false);
                Area(ceiling, "Reception strip", new Vector3(0, 4.45f, z - .12f), Vector3.down,
                    new Vector2(7.8f, .36f), WarmStrip, 4.2f);
                CreateBoxMesh(ceiling, $"CofferLamp_{i}", new Vector3(0f, 4.59f, z - 0.12f), new Vector3(8.8f, 0.025f, 0.018f), mats["ceiling_cove"], false);
            }
            // Set the plaster fields back above the brass rails, with a walnut reveal on every edge.
            for (int row = 0; row < 3; row++)
            {
                for (int column = 0; column < 4; column++)
                {
                    var center = new Vector3(-3.3f + 2.2f * column, 4.74f, 11.89f + 1.74f * row);
                    CreateBoxMesh(ceiling, "CofferReveal", center, new Vector3(2.04f,.09f,1.53f), mats["dark_walnut"], false);
                    CreateBoxMesh(ceiling, "CofferInsetPlaster", center - .051f * Vector3.up,
                        new Vector3(1.88f,.018f,1.37f), mats["ceiling_plaster"], false);
                }
            }
            foreach (float x in new[] { -2.2f, 2.2f })
            {
                var uplight = CreatePointLight(ceiling, $"CofferUplight_{x}", new Vector3(x, 3.5f, 13.2f), new Color(1f, 0.73f, 0.46f), 5f, 4.5f);
                uplight.type = LightType.Spot;
                uplight.spotAngle = 128f;
                uplight.transform.rotation = Quaternion.LookRotation(Vector3.up, Vector3.forward);
            }

            // Soft uplight fill in the South Lobby Atrium so ceiling architectural coffers glow warmly
            CreatePointLight(coveRoot.transform, "LobbyCeilingUplight_S", new Vector3(0f, 8.6f, 9.5f), new Color(1.0f, 0.86f, 0.66f), 22f, 24f);
            CreatePointLight(coveRoot.transform, "LobbyCeilingUplight_W", new Vector3(-16f, 8.6f, 6.0f), new Color(1.0f, 0.88f, 0.72f), 18f, 22f);
            CreatePointLight(coveRoot.transform, "LobbyCeilingUplight_E", new Vector3(16f, 8.6f, 6.0f), new Color(1.0f, 0.88f, 0.72f), 18f, 22f);
            CreatePointLight(coveRoot.transform, "BossAtriumCeilingUplight", new Vector3(0f, 8.6f, -16.5f), new Color(.22f,.38f,.55f), 3f, 13f);
        }

        private static void BuildPerimeterSkyline(Transform parent, float hw, float hd, float h, Dictionary<string, Material> mats)
        {
            // Panoramic transparent glass curtain walls
            CreateBoxMesh(parent, "CurtainWall_North", new Vector3(0f, h * 0.5f, -hd), new Vector3(hw * 2f, h, 0.22f), mats["glass"], true);
            CreateBoxMesh(parent, "CurtainWall_South", new Vector3(0f, h * 0.5f, hd), new Vector3(hw * 2f, h, 0.22f), mats["glass"], true);
            CreateBoxMesh(parent, "CurtainWall_West", new Vector3(-hw, h * 0.5f, 0f), new Vector3(0.22f, h, hd * 2f), mats["glass"], true);
            CreateBoxMesh(parent, "CurtainWall_East", new Vector3(hw, h * 0.5f, 0f), new Vector3(0.22f, h, hd * 2f), mats["glass"], true);

            // Brushed-steel curtain wall vertical mullions every 7.6m for skyscraper glazing scale
            var mullionRoot = new GameObject("CurtainWall_Mullions");
            mullionRoot.transform.SetParent(parent, false);
            for (float pos = -hw; pos <= hw + 0.1f; pos += 4.5f)
            {
                CreateBoxMesh(mullionRoot.transform, $"MullionN_{pos:F0}", new Vector3(pos, h * 0.5f, -hd + 0.08f), new Vector3(.105f,h,.17f), mats["brushed_steel"], false);
                CreateBoxMesh(mullionRoot.transform, $"MullionS_{pos:F0}", new Vector3(pos, h * 0.5f, hd - 0.08f), new Vector3(.105f,h,.17f), mats["brushed_steel"], false);
                CreateBoxMesh(mullionRoot.transform, $"MullionW_{pos:F0}", new Vector3(-hw + 0.08f, h * 0.5f, pos), new Vector3(.17f,h,.105f), mats["brushed_steel"], false);
                CreateBoxMesh(mullionRoot.transform, $"MullionE_{pos:F0}", new Vector3(hw - 0.08f, h * 0.5f, pos), new Vector3(.17f,h,.105f), mats["brushed_steel"], false);
            }

            foreach(float level in new[]{.08f,3.88f,7.60f,h-.08f})
                foreach(int side in new[]{-1,1})
                {
                    CreateBoxMesh(parent,"WindowTransom",new Vector3(0,level,side*hd),new Vector3(2*hw,.075f,.24f),mats["brushed_steel"],false);
                    CreateBoxMesh(parent,"WindowTransom",new Vector3(side*hw,level,0),new Vector3(.24f,.075f,2*hd),mats["brushed_steel"],false);
                }
            for(int grid=-3;grid<=3;grid++)
            {
                float x=grid*10;
                CreateBoxMesh(parent,"CeilingSpine",new Vector3(x,h-.12f,0),new Vector3(.34f,.24f,hd*2),mats["brushed_steel"],false);
                CreateBoxMesh(parent,"CeilingCrossbeam",new Vector3(0,h-.16f,x),new Vector3(hw*2,.32f,.45f),mats["ceiling_plaster"],false);
                for (int row = -3; row <= 3; row++)
                {
                    var center = new Vector3(x + 3, h - .04f, row * 9f + 2);
                    CreateBoxMesh(parent, "RecessedTroffer", center, new Vector3(2.4f,.1f,.78f), mats["pendant_opal"], false);
                    Area(parent, "Troffer softbox", center + Vector3.down * .12f, Vector3.down,
                        new Vector2(2.4f, .78f), WarmStrip, 14f);
                }
            }
            for (int i = -2; i <= 2; i++)
            {
                float z = i * hd * .39f;
                foreach (int side in new[] { -1, 1 })
                    Area(parent, "Side window skylight", new Vector3(side * (hw - .36f), h * .48f, z),
                        Vector3.left * side, new Vector2(hd * .35f, h * .73f), PortalBlue, 1.85f);
                Area(parent, "North window skylight", new Vector3(i * hw * .39f, h * .48f, -hd + .36f),
                    Vector3.forward, new Vector2(hw * .35f, h * .73f), PortalBlue, 1.85f);
            }
            var skyRoot = new GameObject("MoscowCity_Skyline");
            skyRoot.transform.SetParent(parent, false);
            var city = skyRoot.transform;
            var urban = new System.Random(1994);
            float Sample() => (float)urban.NextDouble();
            float ClearAvenue(float value,float width)
            {
                float distance=Mathf.Abs(value),margin=3.5f+width*.5f;
                foreach(float center in new[]{56f,96f,132f})
                    if(Mathf.Abs(distance-center)<margin) distance=center+(distance<center?-margin:margin);
                return Mathf.Sign(value)*distance;
            }
            for(int face=0;face<4;face++)
            {
                bool alongX=face<2;
                float limit=alongX?hd:hw;
                int sign=(face%2==0)?-1:1;
                void Block(string name,float u,float y,float depth,float width,float height,float length,Material mat)
                {
                    var point=alongX?new Vector3(u,y,sign*depth):new Vector3(sign*depth,y,u);
                    var size=alongX?new Vector3(width,height,length):new Vector3(length,height,width);
                    var block=CreateBoxMesh(city,name,point,size,mat,false);
                    block.GetComponent<Renderer>().shadowCastingMode=ShadowCastingMode.Off;
                }
                // Keep West (face=2) and North (face=0) panoramic skyline windows completely unobstructed floor-to-ceiling!
                if (face == 1)
                {
                    Block("Mezzanine",0,6.35f,limit-2.2f,limit*2-4.4f,.22f,4.4f,mats["concrete_boardformed"]);
                    Block("Balustrade",0,6.95f,limit-4.35f,limit*2-8.7f,.95f,.04f,mats["glass"]);
                    Block("Handrail",0,7.45f,limit-4.35f,limit*2-8.7f,.06f,.08f,mats["brushed_steel"]);
                }
                bool hasHeroSkyline = Floor1AAAUpgradeIngestor.HasAaaAsset("f1_skyline_evolution.glb") ||
                                      Floor1AAAUpgradeIngestor.HasAaaAsset("f1_skyline_glass_tower.glb");
                for(int layer=0;layer<2;layer++)
                {
                    int count=layer==0?12:16;
                    float step=layer==0?10.8f:14;
                    for(int i=0;i<count;i++)
                    {
                        float u=(i-(count-1)*.5f)*step+Sample()*3;
                        float depth=limit+15+layer*38+Sample()*13;
                        float roof=-9+Sample()*(layer==0?21:40);
                        float w=5+Sample()*(step-6),d=6+Sample()*5;
                        u=ClearAvenue(u,w+2.85f);depth=ClearAvenue(depth,d+2.65f);
                        // Replace boxy procedural towers across full West & North panoramic skyline cones with crisp CAD Moscow-City skyscrapers!
                        if (hasHeroSkyline && ((face == 2 && u > -115f && u < 115f) || (face == 0 && u > -95f && u < 95f)))
                            continue;
                        var mat=mats[urban.Next(4)==0?"skyline_cool":"skyline"];
                        Block("OfficeTower",u,(roof-52)/2,depth,w,roof+52,d,mat);
                        float podium=4+Sample()*5;
                        Block("Podium",u,-52+podium/2,depth,w+2.8f,podium,d+2.6f,mats["brushed_steel"]);
                        float crown=1+Sample()*4;
                        Block("Crown",u,roof+crown*.5f,depth,w*.72f,crown,d*.75f,mats["skyline_crown"]);
                        if(i%3==0)
                        {
                            Block("Mast",u,roof+crown+.85f,depth,.09f,1.7f,.09f,mats["brushed_steel"]);
                            Block("AviationBeacon",u,roof+crown+1.75f,depth,.28f,.25f,.28f,mats["aviation_beacon"]);
                        }
                    }
                }
            }
            if (Floor1AAAUpgradeIngestor.HasAaaAsset("f1_skyline_evolution.glb"))
            {
                // Slender iconic Moscow-City spires at true urban skyline distance (210-255m) with generous golden sunset sky gaps!
                var evoW = Floor1AAAUpgradeIngestor.TryInstantiateNormalized("f1_skyline_evolution.glb", city, 178f, 24f);
                if (evoW != null) { evoW.name = "HeroSkyline_Evolution_West"; evoW.transform.localScale = new Vector3(0.62f, 1f, 0.62f); evoW.transform.position = new Vector3(-225f, -86f, 6f); }
                var evoN = Floor1AAAUpgradeIngestor.TryInstantiateNormalized("f1_skyline_evolution.glb", city, 185f, -32f);
                if (evoN != null) { evoN.name = "HeroSkyline_Evolution_North"; evoN.transform.localScale = new Vector3(0.62f, 1f, 0.62f); evoN.transform.position = new Vector3(36f, -86f, -228f); }
            }
            else
            {
                for(int tier=-8;tier<17;tier++)
                {
                    float y=-25+3.4f*tier;
                    var block=CreateBoxMesh(city,"TwistingTowerFloor",new Vector3(-78,y,-5),new Vector3(11.8f,3.42f,8.6f),mats["skyline_crown"],false);
                    block.transform.rotation=Quaternion.Euler(0,tier*.049f*Mathf.Rad2Deg,0);
                    var seam=CreateBoxMesh(city,"TwistingTowerSpandrel",new Vector3(-78,y+1.68f,-5),new Vector3(11.92f,.12f,8.72f),mats["brushed_steel"],false);
                    seam.transform.rotation=block.transform.rotation;
                }
            }

            if (Floor1AAAUpgradeIngestor.HasAaaAsset("f1_skyline_glass_tower.glb"))
            {
                // Full CAD Moscow-City West & North skyline ensemble (replaces all boxy pixel-window flank blocks!)
                var westSpecs = new[]
                {
                    ("HeroSkyline_GlassTower_W1", new Vector3(-248f, -86f, -54f), 204f, -18f, 0.58f),
                    ("HeroSkyline_GlassTower_W2", new Vector3(-242f, -86f,  68f), 192f,  26f, 0.58f),
                    ("HeroSkyline_GlassTower_W3", new Vector3(-285f, -86f, -14f), 218f,  12f, 0.54f),
                    ("HeroSkyline_GlassTower_W4", new Vector3(-220f, -86f, 128f), 174f, -28f, 0.62f),
                    ("HeroSkyline_GlassTower_W5", new Vector3(-262f, -86f, 182f), 160f,  18f, 0.60f),
                    ("HeroSkyline_GlassTower_W6", new Vector3(-232f, -86f,-124f), 182f,  34f, 0.60f),
                    ("HeroSkyline_GlassTower_W7", new Vector3(-278f, -86f,-178f), 164f, -15f, 0.58f),
                    ("HeroSkyline_GlassTower_N1", new Vector3( -42f, -86f,-240f), 198f,  15f, 0.58f),
                    ("HeroSkyline_GlassTower_N2", new Vector3(  98f, -86f,-232f), 180f, -22f, 0.60f),
                    ("HeroSkyline_GlassTower_N3", new Vector3(-108f, -86f,-236f), 176f,  28f, 0.60f),
                    ("HeroSkyline_GlassTower_E1", new Vector3( 230f, -86f, -22f), 190f, -40f, 0.58f),
                };
                foreach (var (tName, tPos, tH, tYaw, tW) in westSpecs)
                {
                    var t = Floor1AAAUpgradeIngestor.TryInstantiateNormalized("f1_skyline_glass_tower.glb", city, tH, tYaw);
                    if (t != null) { t.name = tName; t.transform.localScale = new Vector3(tW, 1f, tW); t.transform.position = tPos; }
                }
            }
            else
            {
                for(int wing=0;wing<2;wing++)
                {
                    var mast=new Vector3(-70+wing*8,0,-40);
                    float roof=19.5f-wing*4;
                    CreateBoxMesh(city,"FederationTower",mast+Vector3.up*((roof-52)/2),new Vector3(9,52+roof,10),mats["skyline"],false);
                    for(int ledge=0;ledge<5;ledge++)
                        CreateBoxMesh(city,"FederationCrown",mast+new Vector3(ledge*.65f,21-wing*4+ledge*2.8f,0),new Vector3(8.3f-ledge*1.2f,2.84f,9.5f),mats["skyline_crown"],false);
                }
            }

        }

        private static void BuildArchitecturalAccentLights(Transform parent)
        {
            var acc = new GameObject("ArchitecturalAccentLights");
            acc.transform.SetParent(parent, false);

            // Baked canopy bounce. DressReception aims the two live sources once the booth exists.
            Area(acc.transform, "Canopy front return", new Vector3(-.6f, 4.30f, 11.1f),
                new Vector3(.15f, -.64f, 1f).normalized, new Vector2(4.2f, .65f), WarmStrip, 4.5f);

            // 2. Coffee service lighting is mounted on the alcove in LobbyFitout.

            // 3. Veronika's Arsenal Shop Counter — warm brass spotlight/point wash
            CreatePointLight(acc.transform, "Accent_ArsenalCounter", new Vector3(-6.1f, 2.85f, 14.15f), new Color(1.0f, 0.84f, 0.56f), 5.0f, 9.0f);

            // Warm architectural bounce across both West & East workstation wings so computers & vibe-coders pop cleanly!
            foreach (var position in new[]
            {
                new Vector3(-30.5f, 3.4f, -16.7f), new Vector3(-25.2f, 3.4f, 5.1f), new Vector3(-17.5f, 3.6f, -4.0f),
                new Vector3(17.5f, 3.6f, -4.0f), new Vector3(25.2f, 3.4f, 5.1f), new Vector3(30.5f, 3.4f, -16.7f)
            })
                CreatePointLight(acc.transform, "WingWorkstationKey", position, Color.white, 5.8f, 11.5f, 3250);

            // 4. Bug-Tracker & MacBook Bait Desk — crisp cyan-mint monitor glow
            CreatePointLight(acc.transform, "Accent_BugTrackerMonitor", LobbyFitout.Tracker + new Vector3(0, 1.29f, -.29f), new Color(0.32f, 0.95f, 0.86f), .32f, 1.17f);
            CreatePointLight(acc.transform, "Accent_MacBookBaitGlow", new Vector3(-12.4f, 1.45f, 7.7f), new Color(0.38f, 0.92f, 1.0f), 1.6f, 4.5f);

            // 5. North Boss Elevator & Atrium — dramatic crimson-amber emergency wash!
            var rig = new GameObject("North lift combat lights");
            rig.transform.SetParent(acc.transform,false);
            rig.AddComponent<NorthLiftLighting>();
            void Spot(string name, Vector3 source, Vector3 focus, Color tint, float power,float angle)
            {
                var l=CreatePointLight(rig.transform,name,source,tint,power,12,scaleForScene:false);
                l.type=LightType.Spot;
                l.transform.LookAt(focus);
                l.spotAngle=angle;
                l.innerSpotAngle=angle*.62f;
                l.shadows=LightShadows.Soft;
            }
            Spot("Header steel rim",new Vector3(.9f,3.05f,-8.8f),new Vector3(-.3f,1,-12),new Color(.09f,.71f,1),54,67);
            Spot("Amber cross key",new Vector3(-3.3f,4,-13.4f),new Vector3(.1f,1,-10.8f),new Color(1,.49f,.2f),17,52);
            Spot("Crimson flank",new Vector3(3.7f,4.3f,-12.5f),new Vector3(1.5f,0,-11.6f),new Color(1,.075f,.036f),32,53);
        }

        private static void BuildLandmarksAndProps(Transform parent, Floor1LayoutDto layout, Dictionary<string, Material> mats)
        {
            // Core Interactive Landmarks (HR Veronika Tarot Sanctuary & Walnut Executive Counter are assembled cleanly inside BuildVeronikaRig!)
            SpawnStationLandmark(parent, "Arsenal_Shop_Counter", "prop_arsenal_counter", new Vector3(-6.1f, 0f, 14.7f), 0f, new Vector3(4.5f, 1.12f, 1.9f), mats["walnut_wood_slat"], StationKind.ArsenalCounter);
            SpawnStationLandmark(parent, "MacBook_WiFi_BaitDesk", "prop_macbook_trap_desk", new Vector3(-12.4f, 0f, 7.7f), 0f, new Vector3(1.1f, 0.85f, 0.8f), mats["brushed_steel"], StationKind.MacBookBaitDesk);
            SpawnStationLandmark(parent, "Bug_Tracker_Terminal", "prop_bug_terminal", LobbyFitout.Tracker, LobbyFitout.TrackerYaw, new Vector3(0.75f, 1.35f, 0.65f), mats["brushed_steel"], StationKind.BugTerminal);
            SpawnStationLandmark(parent, "Coffee_Machine_Station", "prop_coffee_machine", LobbyFitout.Coffee, 0f, new Vector3(0.85f, 1.39f, 0.68f), mats["architectural_bronze"], StationKind.CoffeeMachine);
            SpawnStationLandmark(parent, "Contract_Board", "prop_whiteboard", new Vector3(-3.16f, 0f, 14.38f), 180f, new Vector3(1.6f, 1.8f, 0.25f), mats["walnut_wood_slat"], StationKind.ContractBoard);

            // Iconic Floor 1 Main Office Entrance Diorama: Orange Voxel Claude Mascots & «КУС НЕ ПРОЙДЕН» Barricade
            var kycBarricade = TryInstantiateEditorGlb("Assets/Models/Environment/prop_kyc_barricade.glb", parent);
            if (kycBarricade != null)
            {
                kycBarricade.name = "KYC_Barricade_Setpiece";
                kycBarricade.transform.SetPositionAndRotation(new Vector3(3.15f, 0f, 9.65f), Quaternion.Euler(0f, 212f, 0f));
                var kycCol = kycBarricade.AddComponent<BoxCollider>();
                kycCol.center = new Vector3(0f, 1.15f, 0f);
                kycCol.size = new Vector3(3.4f, 2.3f, 1.85f);
                kycBarricade.AddComponent<EntranceClaudeReaction>();
                SceneShadowBudget.TuneKycHologram(kycBarricade);
                AddKycHologramGlow(kycBarricade.transform);
                if (LevelDesignStageConfig.HideAllCharacters)
                {
                    kycBarricade.SetActive(false);
                }
            }

            // 4 Playable Open-Space Workstations (seat captured Vibe Coders for +$12/s!)
            if (layout.galleyDesks != null)
            {
                for (int i = 0; i < layout.galleyDesks.Length; i++)
                {
                    Vector3 p = ToV3(layout.galleyDesks[i].deskPosition);
                    SpawnStationLandmark(parent, $"GalleyDesk_{i}", "prop_workstation_full", p, 0f, new Vector3(1.65f, 1.25f, 0.95f), mats["walnut_wood_slat"], StationKind.GalleyWorkstation);
                }
            }

            // 7 Interactive Water Coolers (kick -> water puddle -> Boss overheat / Soldering Iron shock!)
            if (layout.waterCoolerDispenserBays != null)
            {
                for (int i = 0; i < layout.waterCoolerDispenserBays.Length; i++)
                {
                    var wc = layout.waterCoolerDispenserBays[i];
                    SpawnStationLandmark(parent, $"WaterCooler_{i}", "prop_water_cooler", ToV3(wc.position), wc.yawDeg, new Vector3(0.55f, 1.42f, 0.55f), mats["brushed_steel"], StationKind.WaterCooler);
                }
            }

            // All 347 Office Props from Floor1_Layout.json (instantiating real GLBs when imported, or crisp scaled architectural meshes)
            if (layout.officeProps != null)
            {
                var propGroup = new GameObject("OfficeProps_347");
                propGroup.transform.SetParent(parent, false);
                int dressedDesks = 0;
                var placedWhiteboards = new List<Vector3>();
                for (int i = 0; i < layout.officeProps.Length; i++)
                {
                    var p = layout.officeProps[i];
                    if (p.kind == "WaterCooler" && layout.waterCoolerDispenserBays != null &&
                        Array.Exists(layout.waterCoolerDispenserBays,w => (ToV3(w.position)-ToV3(p.position)).sqrMagnitude < .001f))
                        continue; // The identical model and its usable collider were instantiated above.
                    if (p.kind == "RollingWhiteboard")
                    {
                        Vector3 wbPos = ToV3(p.position);
                        bool tooClose = false;
                        for (int wbi = 0; wbi < placedWhiteboards.Count; wbi++)
                        {
                            if ((placedWhiteboards[wbi] - wbPos).sqrMagnitude < 90.25f) { tooClose = true; break; }
                        }
                        if (tooClose) continue; // Eliminate identical Kanban whiteboard clone clusters within 9.5m
                        placedWhiteboards.Add(wbPos);
                    }
                    if ((p.kind == "MeetingDesk" || p.kind == "MeetingGlass") && Mathf.Abs(ToV3(p.position).x) > 29f)
                        continue; // Keep central West/East panoramic window sightlines & aisle completely free of orphaned desk/glass!
                    if (p.kind == "MeetingGlass" || p.kind == "CeilingDuct")
                    {
                        var size3 = ToV3(p.size);
                        CreateBoxMesh(propGroup.transform, p.kind, ToV3(p.position) + Vector3.up * size3.y * .5f,
                            size3, mats[p.kind == "MeetingGlass" ? "glass" : "brushed_steel"], p.hasCollision);
                        continue;
                    }
                    string model = MapPropKindToGlb(p.kind);
                    Vector3 pos = ToV3(p.position);
                    if (p.kind == "TrashBin")
                    {
                        // Nudge desk-side trash bins 0.36m outward toward partition so they never clip ergonomic chair casters
                        pos += new Vector3(-0.34f, 0f, 0.24f);
                    }
                    Vector3 size = ToV3(p.size);
                    if (size.sqrMagnitude < 0.01f) size = new Vector3(1.2f, 1.1f, 0.8f);

                    bool useAtomicDesk = p.kind == "DualMonitorDesk" || p.kind == "MeetingDesk";
                    GameObject inst = useAtomicDesk
                        ? Floor1AAAUpgradeIngestor.TryBuildAtomicWorkstation(propGroup.transform, includeChair: true, variantSeed: i, eastWing: pos.x > 0)
                        : null;
                    if (inst == null)
                        inst = TryInstantiateEditorGlb($"Assets/Models/Environment/{model}", propGroup.transform);
                    if (inst != null)
                    {
                        if (p.kind == "DualMonitorDesk" && dressedDesks < 8)
                        {
                            PlaceModel(inst.transform,"spiral_ledger",new Vector3(-.73f,.75f,-.17f),dressedDesks%3*8,"Floor1_AAA/Arch_Detail");
                            PlaceModel(inst.transform,"porcelain_cup",new Vector3(.68f,.75f,-.23f),dressedDesks*27,"Floor1_AAA/Arch_Detail");
                            dressedDesks++;
                        }
                        inst.name = $"Prop_{i}_{p.kind}";
                        inst.transform.position = pos;
                        float yaw=p.rotationYawDeg;
                        if(useAtomicDesk)
                        {
                            yaw=(yaw+180f)%360f;
                            inst.transform.localScale=Vector3.one*.92f;
                        }
                        else if (p.kind == "LeatherSofa")
                        {
                            yaw = SceneFixesUtility.ResolveCorrectSofaYaw(pos, yaw);
                        }
                        inst.transform.rotation = Quaternion.Euler(0f,yaw,0f);
                        if (p.kind == "DualMonitorDesk")
                            CreatePointLight(inst.transform, "ScreenBounce", new Vector3(0, 1.10f, -.36f), new Color(.64f,.88f,1f), .95f, 1.65f, 8500);
                        if (p.kind == "LeatherSofa" && Mathf.Abs(pos.x) > 32f)
                        {
                            // Seat front is local -Z after the 180° orientation fix, keeping toe light & floor pool on the room-facing side
                            Vector3 strip = inst.transform.TransformPoint(new Vector3(0, .03f, -.47f));
                            var inlay = CreateBoxMesh(propGroup.transform, "SeatToeLight", strip,
                                new Vector3(1.42f, .012f, .022f), mats["ceiling_cove"], false);
                            inlay.transform.rotation = inst.transform.rotation;
                            CreatePointLight(inst.transform, "SeatingPool", new Vector3(0, .23f, -.49f), Color.white, 1.5f, 2.1f, 2800);
                        }
                        if (p.kind == "DualMonitorDesk" && Mathf.Abs(pos.x + 31.2f) < .05f && Mathf.Abs(pos.z + 17.5f) < .05f)
                        {
                            var cup = PlaceModel(inst.transform, "proj_coffee_cup", inst.transform.TransformPoint(
                                new Vector3(-.88f, .915f, -.37f)), yaw + 12, "Weapons");
                            cup.transform.localScale = Vector3.one;
                        }
                        if (p.hasCollision && inst.GetComponentInChildren<Collider>() == null)
                        {
                            var bc = inst.AddComponent<BoxCollider>();
                            bc.center = new Vector3(0f, size.y * 0.5f, 0f);
                            bc.size = size;
                        }
                    }
                    else
                    {
                        Material m = p.kind == "LeatherSofa" ? mats["lobby_runner_burgundy"]
                            : p.kind == "DualMonitorDesk" || p.kind == "MeetingDesk" ? mats["walnut_wood_slat"]
                            : mats["brushed_steel"];
                        var box = CreateBoxMesh(propGroup.transform, $"Prop_{i}_{p.kind}", pos + new Vector3(0f, size.y * 0.5f, 0f), size, m, p.hasCollision);
                        box.transform.rotation = Quaternion.Euler(0f, p.rotationYawDeg, 0f);
                    }
                }
            }
        }

        internal static void InstallLoreScreen(Transform parent, string design, Vector3 position, float yaw, float width, float height)
        {
            if(design!="noc_server_telemetry")throw new InvalidOperationException("No manufactured monitor for "+design);
            var screen=TryInstantiateEditorGlb("Assets/Models/Floor1_AAA/f1_noc_display.glb",parent);
            if(!screen)throw new FileNotFoundException("Missing recessed NOC monitor CAD");
            screen.name="Display_"+design;
            screen.transform.localPosition=position;
            // CAD LCD faces +Z after glTFast conversion; the rack front faces -Z.
            screen.transform.localRotation=Quaternion.Euler(0,yaw+180,0);
            screen.transform.localScale=Vector3.one;
        }

        private static void FitWorkSeat(Transform desk)
        {
            var chair = Floor1AAAUpgradeIngestor.TryInstantiateNormalized("f1_ergo_chair.glb", desk, 1.18f);
            if (!chair) throw new InvalidOperationException("Missing ergonomic chair for " + desk.name);
            chair.name = InteractableStation.WorkSeat;
            chair.transform.localPosition = Vector3.back * InteractableStation.SeatDepth;
            var bounds = chair.AddComponent<BoxCollider>();
            bounds.center = Vector3.up * .59f;
            bounds.size = new Vector3(.696f, 1.18f, .683f);
        }

        private static void SpawnStationLandmark(Transform parent, string name, string glbBase, Vector3 pos, float yaw, Vector3 size, Material fallbackMat, StationKind? stationKind)
        {
            bool isAtomicGalley = glbBase == "prop_workstation_full" && Floor1AAAUpgradeIngestor.HasAaaAsset("f1_desk_empty.glb");
            GameObject go = isAtomicGalley
                ? Floor1AAAUpgradeIngestor.TryBuildAtomicWorkstation(parent, includeChair: false)
                : null;
            if (isAtomicGalley && go != null) yaw = (yaw + 180f) % 360f;
            if (go == null)
                go = TryInstantiateEditorGlb($"Assets/Models/Environment/{glbBase}.glb", parent);
            if (go == null)
            {
                go = CreateBoxMesh(parent, name, pos + new Vector3(0f, size.y * 0.5f, 0f), size, fallbackMat, true);
                go.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            }
            else
            {
                go.name = name;
                go.transform.position = pos;
                go.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
                if (go.GetComponentInChildren<Collider>() == null)
                {
                    var bc = go.AddComponent<BoxCollider>();
                    bc.center = new Vector3(0f, size.y * 0.5f, 0f);
                    bc.size = size;
                }
            }

            if (stationKind == StationKind.GalleyWorkstation)
                FitWorkSeat(go.transform);
            if (stationKind == StationKind.ServerRack)
                InstallLoreScreen(go.transform, "noc_server_telemetry", new Vector3(0, 1.51f, -.47f), 0, .64f, .32f);
            if (stationKind.HasValue)
            {
                if (!go.TryGetComponent(out InteractableStation st)) st = go.AddComponent<InteractableStation>();
                st.Kind = stationKind.Value;
            }
        }

        private static void BuildPlayerRig(Floor1LayoutDto layout)
        {
            Vector3 spawn = layout.playerSpawn != null && layout.playerSpawn.position != null && layout.playerSpawn.position.Length >= 3
                ? new Vector3(layout.playerSpawn.position[0], 0.05f, layout.playerSpawn.position[2])
                : new Vector3(0.55f, 0.05f, 7.05f);

            var playerGo = new GameObject("Player_FPS");
            playerGo.tag = "Player";
            playerGo.transform.position = spawn;

            var cc = playerGo.AddComponent<CharacterController>();
            cc.radius = 0.4f;
            cc.height = 1.82f;
            cc.center = new Vector3(0f, 0.91f, 0f);

            var pivot = new GameObject("CameraPivot");
            pivot.transform.SetParent(playerGo.transform, false);
            pivot.transform.localPosition = new Vector3(0f, 1.66f, 0f);

            var camGo = new GameObject("MainCamera");
            camGo.tag = "MainCamera";
            camGo.transform.SetParent(pivot.transform, false);
            var cam = camGo.AddComponent<Camera>();
            cam.nearClipPlane = 0.08f;
            cam.farClipPlane = 380f;
            cam.fieldOfView = 74f;
            cam.clearFlags = CameraClearFlags.Skybox;
            cam.backgroundColor = new Color32(12, 16, 28, 255);
            camGo.AddComponent<AudioListener>();

            var urpCam = camGo.AddComponent<UniversalAdditionalCameraData>();
            urpCam.renderPostProcessing = true;
            urpCam.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;

            var fps = playerGo.AddComponent<PlayerFPSController>();
            fps.PlayerCamera = cam;
            fps.CameraPivot = pivot.transform;

            var ws = playerGo.AddComponent<WeaponSystem>();
            ws.Player = fps;
        }

        /// <summary>
        /// Complete 10/10 HR Veronika Tarot Reception Sanctuary matching legacy LevelAndEntities.cs:
        /// - Centered at origin = (0, 0.025, 14.48), facing South (-Z) via 180° Y rotation
        /// - prop_veronika_tarot_table.glb cleanly in FRONT of Veronika (Z = 13.71..14.49)
        /// - Fluted walnut & black-marble executive reception wings flanking both sides + banker's lamp
        /// - Deep wine-burgundy velvet drapery + stepped brushed-brass Art-Deco sanctuary alcove + wall sconces behind her
        /// - Veronika standing cleanly BEHIND her Tarot table with BOTH articulated arms at exact shoulder pivots
        ///   (glTFast X-negation accounted for: arm_l at local X=-0.134, arm_r at local X=+0.134, Y=1.298, Z=0.032)
        /// - All 5 3D viseme heads aligned cleanly on VeronikaHeadPivot (0, 1.415, 0.045), only HeadClosed active at start
        /// - Glowing HDR amethyst crystal ball aura + 4 warm flickering HDR candle flames & point lights!
        /// </summary>
        private static void BuildVeronikaRig(Dictionary<string, Material> mats)
        {
            Vector3 boothPos = new Vector3(0f, 0f, 14.03f);
            Vector3 origin = boothPos + new Vector3(0f, 0.025f, 0f);

            var root = new GameObject("HR_Veronika_TarotBooth");
            root.transform.position = origin;
            root.transform.rotation = Quaternion.Euler(0f, 180f, 0f);

            FitReceptionCounter(root);

            // 1. Reception Desk: prefer Floor1_AAA/f1_reception_desk.glb when delivered, else legacy central table
            // 1. Legacy Tarot Table — automatically retired once sleek 2026 f1_reception_desk.glb replaces reception_counter_aaa in BuildVeronikaSanctuaryArchitecture!
            bool hasAaaReceptionDesk = Floor1AAAUpgradeIngestor.HasAaaAsset("f1_reception_desk.glb");
            if (!hasAaaReceptionDesk)
            {
                var tarotTable = TryInstantiateEditorGlb("Assets/Models/Environment/prop_veronika_tarot_table.glb", root.transform);
                if (tarotTable != null)
                {
                    tarotTable.name = "Veronika_TarotTable";
                    tarotTable.transform.localPosition = Vector3.zero;
                    tarotTable.transform.localRotation = Quaternion.identity;
                }
                else
                {
                    // Fallback curved reception desk (yaw=0 relative to world -> 180 relative to root!)
                    var fallbackDesk = TryInstantiateEditorGlb("Assets/Models/Environment/prop_hr_reception_desk.glb", root.transform);
                    if (fallbackDesk != null)
                    {
                        fallbackDesk.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
                    }
                }
            }

            // 2. Unified 2026 Fluted Walnut & Honed Travertine Executive Reception Counter Wings + Niche
            BuildVeronikaSanctuaryArchitecture(boothPos, mats);

            // 3. Veronika Character: prefer Floor1_AAA/f1_char_veronika.glb when delivered, else legacy split viseme rig
            var aaaVeronika = Floor1AAAUpgradeIngestor.TryInstantiateNormalized("f1_char_veronika.glb", root.transform, 1.74f, 0f);
            if (aaaVeronika != null)
            {
                aaaVeronika.name = "Veronika_AAA_Body";
                // Booth at Z=14.03 (rear edge Z=14.48), back wall at Z=15.24 -> 76cm executive walkway; center Veronika at Z=14.85!
                aaaVeronika.transform.localPosition = new Vector3(0f, 0f, -0.82f);
                if (LevelDesignStageConfig.HideAllCharacters)
                {
                    aaaVeronika.SetActive(false);
                }
            }

            // Clean executive reception desk accessories (CAD keyboard/mouse on Veronika's work shelf + RFID badge on counter, zero raw primitive blocks!)
            if (hasAaaReceptionDesk)
            {
                var kb = Floor1AAAUpgradeIngestor.TryInstantiateNormalized("f1_keyboard_75.glb", root.transform, 0.038f, 0f);
                if (kb != null) kb.transform.localPosition = new Vector3(0.02f, 0.855f, -0.18f);
                var ms = Floor1AAAUpgradeIngestor.TryInstantiateNormalized("f1_mouse.glb", root.transform, 0.040f, 180f);
                if (ms != null) ms.transform.localPosition = new Vector3(-0.26f, 0.855f, -0.18f);
                var badgeProp = Floor1AAAUpgradeIngestor.TryInstantiateNormalized("f1_acc_rfid_badge.glb", root.transform, 0.085f, 24f);
                if (badgeProp != null)
                {
                    badgeProp.transform.localPosition = new Vector3(0.74f, 1.106f, 0.06f);
                    badgeProp.transform.localRotation = Quaternion.Euler(90f, 24f, 0f);
                }
            }

            var body = aaaVeronika == null ? TryInstantiateEditorGlb("Assets/Models/Characters/char_hr_veronika_body.glb", root.transform) : null;
            if (body != null)
            {
                body.name = "Veronika_Body";
                body.transform.localPosition = Vector3.zero;
                body.transform.localRotation = Quaternion.identity;
            }

            // 4. Articulated Left & Right Arms at exact shoulder pivots (glTFast negates X: Left = -0.134, Right = +0.134)
            var armPivotL = new GameObject("VeronikaArmPivot_L");
            armPivotL.transform.SetParent(root.transform, false);
            armPivotL.transform.localPosition = new Vector3(-0.134f, 1.298f, 0.032f);
            var armL = aaaVeronika == null ? TryInstantiateEditorGlb("Assets/Models/Characters/char_hr_veronika_arm_l.glb", armPivotL.transform) : null;
            if (armL != null)
            {
                armL.name = "Veronika_ArmL";
                armL.transform.localPosition = Vector3.zero;
                armL.transform.localRotation = Quaternion.identity;
            }

            var armPivotR = new GameObject("VeronikaArmPivot_R");
            armPivotR.transform.SetParent(root.transform, false);
            armPivotR.transform.localPosition = new Vector3(0.134f, 1.298f, 0.032f);
            var armR = aaaVeronika == null ? TryInstantiateEditorGlb("Assets/Models/Characters/char_hr_veronika_arm_r.glb", armPivotR.transform) : null;
            if (armR != null)
            {
                armR.name = "Veronika_ArmR";
                armR.transform.localPosition = Vector3.zero;
                armR.transform.localRotation = Quaternion.identity;
            }

            // Only use legacy combined hands mesh if separate articulated arms are missing
            if (aaaVeronika == null && armL == null && armR == null)
            {
                var hands = TryInstantiateEditorGlb("Assets/Models/Characters/char_hr_veronika_hands.glb", root.transform);
                if (hands != null)
                {
                    hands.name = "Veronika_HandsFallback";
                    hands.transform.localPosition = new Vector3(0f, 1.310f, 0.320f);
                }
            }

            // 5. Head Pivot & All 5 3D Viseme Heads seamlessly aligned on neck (only HeadClosed active initially!)
            var headPivot = new GameObject("VeronikaHeadPivot");
            headPivot.transform.SetParent(root.transform, false);
            headPivot.transform.localPosition = new Vector3(0f, 1.415f, 0.045f);

            var lip = root.AddComponent<VeronikaAudioLipSync>();
            lip.HeadPivot = headPivot.transform;
            lip.LeftArmPivot = armPivotL.transform;
            lip.RightArmPivot = armPivotR.transform;

            if (aaaVeronika == null)
            {
                lip.HeadClosed = TryInstantiateEditorGlb("Assets/Models/Characters/char_hr_veronika_head.glb", headPivot.transform);
                lip.HeadBlink = TryInstantiateEditorGlb("Assets/Models/Characters/char_hr_veronika_head_blink.glb", headPivot.transform);
                lip.HeadTalkSlight = TryInstantiateEditorGlb("Assets/Models/Characters/char_hr_veronika_head_talk_slight.glb", headPivot.transform);
                lip.HeadTalkOpen = TryInstantiateEditorGlb("Assets/Models/Characters/char_hr_veronika_head_talk_open.glb", headPivot.transform);
                lip.HeadTalkRound = TryInstantiateEditorGlb("Assets/Models/Characters/char_hr_veronika_head_talk_round.glb", headPivot.transform);
            }

            if (lip.HeadClosed != null) lip.HeadClosed.SetActive(!LevelDesignStageConfig.HideAllCharacters);
            if (lip.HeadBlink != null) lip.HeadBlink.SetActive(false);
            if (lip.HeadTalkSlight != null) lip.HeadTalkSlight.SetActive(false);
            if (lip.HeadTalkOpen != null) lip.HeadTalkOpen.SetActive(false);
            if (lip.HeadTalkRound != null) lip.HeadTalkRound.SetActive(false);
            if (LevelDesignStageConfig.HideAllCharacters)
            {
                if (body != null) body.SetActive(false);
                if (armPivotL != null) armPivotL.SetActive(false);
                if (armPivotR != null) armPivotR.SetActive(false);
                if (headPivot != null) headPivot.SetActive(false);
            }

            // 6. Legacy Tarot Aura & Candles — skip when modern 2026 AAA Veronika is installed so arms never clip candles
            if (aaaVeronika == null)
            {
                var crystalGlowMat = SaveGeneratedMat("CrystalBallAmethystGlow",
                    RuntimeModelLoader.CreateAdditiveHdrMaterial(new Color(0.72f, 0.14f, 1.1f, 0.19f)));
                var candleFlameMat = SaveGeneratedMat("TarotCandleFlameHDR",
                    RuntimeModelLoader.CreateUrpLitMaterial(new Color(1f, 0.85f, 0.42f), 0f, 0.2f, new Color(5.2f, 2.8f, 0.75f)));

                var orbAura = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                orbAura.name = "CrystalBallAmethystAura";
                orbAura.transform.SetParent(root.transform, false);
                orbAura.transform.localPosition = new Vector3(0f, 1.115f, 0.357f);
                orbAura.transform.localScale = Vector3.one * 0.24f;
                UnityEngine.Object.DestroyImmediate(orbAura.GetComponent<Collider>());
                orbAura.GetComponent<Renderer>().sharedMaterial = crystalGlowMat;

                Vector3[] candleWicksLocal =
                {
                    new Vector3(-0.56f, 1.238f, 0.31f),
                    new Vector3(-0.64f, 1.188f, 0.44f),
                    new Vector3(0.56f, 1.228f, 0.31f),
                    new Vector3(0.64f, 1.178f, 0.44f)
                };
                for (int ci = 0; ci < candleWicksLocal.Length; ci++)
                {
                    var flame = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                    flame.name = $"TarotCandleFlame_{ci}";
                    flame.transform.SetParent(root.transform, false);
                    flame.transform.localPosition = candleWicksLocal[ci];
                    flame.transform.localScale = new Vector3(0.024f, 0.052f, 0.024f);
                    UnityEngine.Object.DestroyImmediate(flame.GetComponent<Collider>());
                    flame.GetComponent<Renderer>().sharedMaterial = candleFlameMat;
                }
            }

            Color deskKeyColor = (aaaVeronika != null || hasAaaReceptionDesk) ? new Color(1.0f, 0.88f, 0.72f) : new Color(0.76f, 0.48f, 1.0f);
            var crystal = CreatePointLight(root.transform, "CrystalBallLight", new Vector3(0f, 1.24f, 0.36f), deskKeyColor, 0.28f, 2.2f);
            var candleL = CreatePointLight(root.transform, "CandleLight_L", new Vector3(-0.60f, 1.28f, 0.38f), new Color(1.0f, 0.72f, 0.34f), 0.19f, 1.6f);
            var candleR = CreatePointLight(root.transform, "CandleLight_R", new Vector3(0.60f, 1.28f, 0.38f), new Color(1.0f, 0.72f, 0.34f), 0.19f, 1.6f);

            var booth = root.AddComponent<VeronikaBoothController>();
            booth.LipSync = lip;
            booth.CrystalBallLight = crystal;
            booth.LeftCandleLight = candleL;
            booth.RightCandleLight = candleR;
        }

        private static void BuildVeronikaSanctuaryArchitecture(Vector3 b, Dictionary<string, Material> mats)
        {
            var sanc = new GameObject("HR_Veronika_SanctuaryArchitecture");
            CreateBoxMesh(sanc.transform, "ArcanaWalnutNiche", new Vector3(0, 3.47f, 15.40f),
                new Vector3(3.00f, 2.04f, .09f), mats["dark_walnut"], false);
            ArchPlate(sanc.transform,"HRDepartmentPlate","ОТДЕЛ КАДРОВ",new Vector3(0,3.10f,15.19f),0,1.72f,.28f,mats);

            var counter = PlaceModel(sanc.transform, "reception_counter_aaa", b, 180f);
            if (Floor1AAAUpgradeIngestor.HasAaaAsset("f1_reception_desk.glb"))
            {
                const float workingSurface = .95f * 1.12f / 1.10f;
                PlaceStageProp(sanc.transform, "desk_phone", b + new Vector3(-.64f, workingSurface, .24f));
                PlaceModel(sanc.transform,"porcelain_cup",b+new Vector3(1.10f,workingSurface,.22f),18,"Floor1_AAA/Arch_Detail");
                PlaceModel(sanc.transform,"spiral_ledger",b+new Vector3(-1.12f,workingSurface,.20f),-11,"Floor1_AAA/Arch_Detail");
                BuildBankerLamp(sanc.transform,b+new Vector3(1.45f,workingSurface,.22f));
                ArchPlate(sanc.transform,"HRNameplate","HR  ВЕРОНИКА",b+new Vector3(.86f,workingSurface+.065f,-.22f),0,.51f,.13f,mats);
            }
            // Block the two L-shaped wings without filling the central interaction opening.
            foreach (int side in new[] { -1, 1 })
            {
                var wing = counter.AddComponent<BoxCollider>();
                wing.center = new Vector3(side * 1.48f, .50f, .17f);
                wing.size = new Vector3(1.18f, 1f, .66f);
                var sideReturn = counter.AddComponent<BoxCollider>();
                sideReturn.center = new Vector3(side * 1.99f, .50f, -.50f);
                sideReturn.size = new Vector3(.16f, 1f, .68f);
            }

            CreatePointLight(sanc.transform, "BankerLampPool", b + new Vector3(1.76f, 1.24f, -.28f),
                new Color(.85f, 1f, .78f), .35f, 2.8f, 2900f, scaleForScene: false);

            // 2026 Moscow-City Class-A Honed Travertine Monolith & Fluted Walnut Niche behind Veronika (Z = 15.22..15.32)
            CreateBoxMesh(sanc.transform, "VelvetSanctuaryBacking", new Vector3(0f, 1.66f, 15.31f), new Vector3(2.60f, 1.56f, 0.05f), mats["travertine_honed"], false);
            CreateBoxMesh(sanc.transform, "TravertineNicheGrooveH", new Vector3(0f, 1.66f, 15.28f), new Vector3(2.58f, 0.022f, 0.02f), mats["architectural_bronze"], false);
            foreach (int p in new[] { -7, -6, -5, 5, 6, 7 })
            {
                float px = p * 0.165f;
                CreateBoxMesh(sanc.transform, $"WalnutNicheRib_{p}", new Vector3(px, 1.66f, 15.265f),
                    new Vector3(0.065f, 1.52f, 0.055f), mats["walnut_wood_slat"], false);
            }

            // Clean Brushed-Bronze Architectural Frame + Warm 3000K Indirect Cove Light Strip
            CreateBoxMesh(sanc.transform, "SanctuaryCorniceTop", new Vector3(0f, 2.46f, 15.23f), new Vector3(2.70f, 0.065f, 0.10f), mats["architectural_bronze"], false);
            CreateBoxMesh(sanc.transform, "SanctuaryCorniceGlow", new Vector3(0f, 2.41f, 15.22f), new Vector3(2.46f, 0.025f, 0.05f), mats["pendant_opal"], false);
            CreateBoxMesh(sanc.transform, "SanctuaryDadoBottom", new Vector3(0f, 0.90f, 15.23f), new Vector3(2.70f, 0.025f, 0.035f), mats["black_steel"], false);

            foreach (int side in new[] { -1, 1 })
            {
                CreateBoxMesh(sanc.transform, $"SanctuaryPilaster_{side}", new Vector3(side * 1.31f, 1.67f, 15.23f), new Vector3(0.07f, 1.58f, 0.10f), mats["architectural_bronze"], false);

                Vector3 panel = new Vector3(side * 1.95f, 2.45f, 15.38f);
                CreateBoxMesh(sanc.transform, $"WalnutPilaster_{side}", panel, new Vector3(0.9f, 4.1f, 0.1f), mats["dark_walnut"], false);
                for (int j = -3; j <= 3; j++)
                    CreateBoxMesh(sanc.transform, $"WalnutPilasterFlute_{side}_{j}", panel + new Vector3(j * 0.11f, 0f, -0.065f), new Vector3(0.055f, 4.08f, 0.06f), mats["walnut_wood_slat"], false);

                // Symmetrical Art-Deco Frosted-Glass & Brass Wall Sconces flanking the booth
                Vector3 sconce = new Vector3(side * 1.95f, 2.55f, 15.22f);
                CreateBoxMesh(sanc.transform, $"WallSconceBack_{side}", sconce, new Vector3(0.24f, 0.60f, 0.06f), mats["architectural_bronze"], false);
                CreateBoxMesh(sanc.transform, $"WallSconceGlow_{side}", sconce + new Vector3(0f, 0f, -0.04f), new Vector3(0.14f, 0.44f, 0.055f), mats["pendant_opal"], false);
                CreatePointLight(sanc.transform, $"WallSconceLight_{side}", sconce + new Vector3(0f, 0f, -.62f), new Color32(255, 179, 107, 255), .38f, 3.4f);
            }
        }

        private static void DressReception(Scene scene)
        {
            var roots = scene.GetRootGameObjects();
            var sanctuary = Array.Find(roots, go => go.name == "HR_Veronika_SanctuaryArchitecture");
            if (!sanctuary) throw new InvalidOperationException("Floor 1 is missing Veronika's sanctuary.");
            if (RequireChild(sanctuary.transform, "HRDepartmentPlate/HRDepartmentPlateInscription") is not RectTransform lettering)
                throw new InvalidOperationException("Floor 1 reception: missing department lettering bounds.");
            FinishReceptionSpotlights(roots, lettering);
            var counter = sanctuary.transform.Find("f1_reception_desk");
            if (!counter) return; // The legacy tarot table has a different footprint and candle layout.

            if (!sanctuary.transform.Find("ReceptionQueue"))
                BuildReceptionQueue(sanctuary.transform, counter);

            // Preserve baked renderer bindings when patching a scene that is already dressed.
            if (!sanctuary.transform.Find("ReceptionIntakeFurniture"))
            {
                var furniture = FixtureRoot(sanctuary.transform, "ReceptionIntakeFurniture", counter.position, -counter.forward);
                try
                {
                    BuildReceptionIntakeFurniture(furniture);
                }
                catch
                {
                    UnityEngine.Object.DestroyImmediate(furniture.gameObject);
                    throw;
                }
            }

            // Keep the existing lamp and its two lights: one warm pool at the diffuser,
            // one much shorter bounce onto the adjacent visitor table, not across the HR sign.
            var lamp = RequireChild(sanctuary.transform, "f1_cad_desk_lamp");
            var lens = Array.Find(lamp.GetComponentsInChildren<Transform>(), t => t.name == "Warm inner lens");
            foreach (var light in sanctuary.GetComponentsInChildren<Light>())
            {
                if (light.name != "BankerLampPool") continue;
                if (light.type == LightType.Spot)
                {
                    var source = lens ? lens.position : lamp.TransformPoint(new Vector3(0, .203f, .042f));
                    light.transform.SetPositionAndRotation(source - lamp.up * .008f, Quaternion.LookRotation(-lamp.up, lamp.forward));
                    SetFixtureLight(light, .42f, .8f, 2850f);
                }
                else if (light.type == LightType.Point)
                {
                    SetFixtureLight(light, .09f, .85f, 2850f);
                }
            }
        }

        private static void FinishReceptionSpotlights(GameObject[] roots, RectTransform lettering)
        {
            var boothRoot = Array.Find(roots, go => go.name == "HR_Veronika_TarotBooth");
            var props = Array.Find(roots, go => go.name == "Floor1_Props_And_Stations");
            if (!boothRoot || !props) throw new InvalidOperationException("Floor 1 reception is missing its booth or fixtures.");
            var booth = boothRoot.transform;
            var fixtures = RequireChild(props.transform, "ArchitecturalAccentLights");
            var body = booth.Find("Veronika_AAA_Body");
            var face = body ? body.position + booth.up * 1.57f
                : RequireChild(booth, "VeronikaHeadPivot").position + booth.up * .12f;
            var keyboard = booth.Find("f1_keyboard_75");
            var desk = keyboard ? keyboard.position : booth.TransformPoint(new Vector3(0f, .97f, .15f));

            // Warm face key; feather the cooler cross-fill down onto the working surface.
            var key = Aim("Accent_VeronikaReceptionKey", new Vector3(1.15f, .90f, 1.78f),
                face, 2.4f, 3.8f, 3750f, 54f, 32f);
            var fill = Aim("Accent_VeronikaBackdropWash", new Vector3(-1.30f, .55f, 1.48f),
                Vector3.Lerp(face, desk, .44f), .68f, 3.2f, 4650f, 68f, 46f);

            // Old in-place scenes can have a third frontal key that flattens the face.
            var oldRig = Array.Find(roots, go => go.name == "Floor1_BrightOfficeLightRig");
            var oldKey = oldRig ? oldRig.transform.Find("VeronikaFaceHeroKey") : null;
            if (oldKey && oldKey.TryGetComponent<Light>(out var redundant)) redundant.enabled = false;

            if (!InsideCone(key, face, key.innerSpotAngle) || !InsideCone(fill, face, fill.innerSpotAngle) ||
                !InsideCone(fill, desk, fill.innerSpotAngle))
                throw new InvalidOperationException("Floor 1 reception: spotlights miss the face or work surface.");
            var corners = new Vector3[4];
            lettering.GetWorldCorners(corners);
            if (!ClearsLettering(key) || !ClearsLettering(fill))
                throw new InvalidOperationException("Floor 1 reception: both beams must cut off below the department lettering.");

            float keyAtFace = LevelAtFace(key);
            float fillAtFace = LevelAtFace(fill);
            if (!(fillAtFace > 0f && keyAtFace >= 2f * fillAtFace && keyAtFace <= 4f * fillAtFace))
                throw new InvalidOperationException("Floor 1 reception: face key must be two to four times the cross-fill.");

            // If all four corners lie above the cone's upper tangent plane, the whole sign is clear.
            bool ClearsLettering(Light spot)
            {
                float slope = Mathf.Tan(.5f * spot.spotAngle * Mathf.Deg2Rad);
                var planeNormal = spot.transform.up - spot.transform.forward * slope;
                return Array.TrueForAll(corners, corner => Vector3.Dot(corner - spot.transform.position, planeNormal) > 0f);
            }

            // Inside the inner cones only URP's inverse-square falloff and smooth range cutoff apply.
            float LevelAtFace(Light spot)
            {
                float distanceSq = (face - spot.transform.position).sqrMagnitude;
                float relativeSq = distanceSq / (spot.range * spot.range);
                float fade = Mathf.Clamp01(1f - relativeSq * relativeSq);
                return spot.intensity * fade * fade / distanceSq;
            }

            Light Aim(string name, Vector3 offset, Vector3 target, float power, float range, float kelvin, float outer, float inner)
            {
                var mount = fixtures.Find(name);
                if (!mount)
                {
                    mount = new GameObject(name, typeof(Light)).transform;
                    mount.SetParent(fixtures, false);
                }
                if (!mount.TryGetComponent<Light>(out var light))
                    throw new InvalidOperationException($"Floor 1 reception: {name} has no light.");
                var source = face + booth.rotation * offset;
                mount.SetPositionAndRotation(source, Quaternion.LookRotation(target - source, booth.up));
                light.type = LightType.Spot;
                light.lightmapBakeType = LightmapBakeType.Realtime;
                light.enabled = true;
                light.spotAngle = outer;
                light.innerSpotAngle = inner;
                SetFixtureLight(light, power, range, kelvin);
                return light;
            }

            static bool InsideCone(Light spot, Vector3 target, float angle)
            {
                var ray = target - spot.transform.position;
                return spot.isActiveAndEnabled && ray.sqrMagnitude < spot.range * spot.range &&
                    Vector3.Angle(spot.transform.forward, ray) <= angle * .5f;
            }
        }

        private static void BuildReceptionQueue(Transform sanctuary, Transform counter)
        {
            var queue = FixtureRoot(sanctuary, "ReceptionQueue", counter.position, -counter.forward);
            try
            {
                // A single short belt along the west wing, never across the approach to HR or coffee.
                var steel = LobbyFinish("StainlessSteel");
                var webbing = LobbyFinish("AcousticFeltDark");
                const float x = -1.60f, runnerTop = .023f, nearZ = -2.04f, farZ = -.84f;
                foreach (float z in new[] { nearZ, farZ })
                {
                    var foot = queue.TransformPoint(new Vector3(x, runnerTop, z));
                    var post = PlaceStageProp(queue, "stanchion_belt", foot, queue.eulerAngles.y + 90f);
                    post.name = "ReceptionStanchion";
                    Floor1AAAUpgradeIngestor.ReplaceFinish(post, "Stanchion_Base", steel);
                    Floor1AAAUpgradeIngestor.ReplaceFinish(post, "Stanchion_Steel", steel);
                    Floor1AAAUpgradeIngestor.ReplaceFinish(post, "Stanchion_Yellow", webbing);
                }
                FixtureBox(queue, "RetractableWebbing", new Vector3(x, runnerTop + .89f, (nearZ + farZ) / 2),
                    new Vector3(.006f, .050f, farZ - nearZ), webbing);

                // The counter GLB already has a curved LED at its toe. Give it a grazing wash
                // on the runner rather than drawing a second straight line across the bronze.
                Area(queue, "ReceptionPlinthWash", queue.TransformPoint(new Vector3(0, .078f, -.51f)),
                    (-queue.forward - .28f * queue.up).normalized, new Vector2(2.46f, .035f), WarmStrip, 4.5f, .95f);
            }
            catch
            {
                UnityEngine.Object.DestroyImmediate(queue.gameObject);
                throw;
            }
        }

        private static void BuildReceptionIntakeFurniture(Transform furniture)
        {
            const string detailFolder = "Floor1_AAA/Arch_Detail";
            var walnut = LobbyFinish("WalnutWood");
            var brass = LobbyFinish("SatinBrass");
            var rubber = LobbyFinish("AcousticFeltDark");

            // Both tables fit wholly within the counter's existing wing blockers. Keep
            // their tops separate from the travertine, the nameplate and the rear slot lever.
            var tableScale = new Vector3(.42f, 1.52f, .62f);
            float topY = .44f * tableScale.y;
            Vector3 left = new Vector3(-2.12f, topY, -.18f);
            Vector3 right = new Vector3(2.12f, topY, -.18f);
            float yaw = furniture.eulerAngles.y;
            foreach (Vector3 top in new[] { left, right })
            {
                var foot = furniture.TransformPoint(new Vector3(top.x, 0, top.z));
                var table = PlaceStageProp(furniture, "coffee_table", foot, yaw);
                table.transform.localScale = tableScale;
            }

            FixtureBox(furniture, "WalnutIntakeTray", left + Vector3.up * .006f, new Vector3(.31f, .012f, .36f), walnut);
            foreach (float x in new[] { -.15f, .15f })
                FixtureBox(furniture, "TraySide", left + new Vector3(x, .025f, 0), new Vector3(.01f, .026f, .36f), walnut);
            FixtureBox(furniture, "TrayBack", left + new Vector3(0, .025f, .175f), new Vector3(.29f, .026f, .01f), walnut);
            FixtureBox(furniture, "TrayThumbLip", left + new Vector3(0, .015f, -.175f), new Vector3(.29f, .006f, .01f), brass);
            PlaceModel(furniture, "intake_folders", furniture.TransformPoint(left + Vector3.up * .012f), yaw, detailFolder);
            PlaceModel(furniture, "memo_pad", furniture.TransformPoint(right + new Vector3(-.085f, 0, .015f)), yaw - 7f, detailFolder);
            PlaceModel(furniture, "porcelain_cup", furniture.TransformPoint(right + new Vector3(.132f, 0, -.045f)), yaw + 22f, detailFolder);

            // The lowered west writing surface is 0.95 m high before normalization. The
            // small front-facing legends stay on the stamp bodies, away from the desk sign.
            const float writingSurface = .95f * 1.12f / 1.10f;
            const string fontPath = "Assets/Fonts/Unbounded-Plate.asset";
            var font = AssetDatabase.LoadAssetAtPath<TMPro.TMP_FontAsset>(fontPath) ?? throw new FileNotFoundException(fontPath);
            void Stamp(string legend, float x, float angle, Material body)
            {
                var stamp = FixtureRoot(furniture, legend + "DeskStamp",
                    furniture.TransformPoint(new Vector3(x, writingSurface, -.23f)), furniture.forward);
                stamp.Rotate(0, angle, 0);
                FixtureBox(stamp, "RubberDie", Vector3.up * .003f, new Vector3(.128f, .006f, .072f), rubber);
                FixtureBox(stamp, "LacqueredBlock", Vector3.up * .016f, new Vector3(.132f, .020f, .076f), body);
                FixtureBox(stamp, "BrassCollar", Vector3.up * .031f, new Vector3(.031f, .010f, .029f), brass);
                var grip = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                grip.name = "TurnedWalnutGrip";
                grip.transform.SetParent(stamp, false);
                grip.transform.localPosition = Vector3.up * .056f;
                grip.transform.localScale = new Vector3(.052f, .050f, .044f);
                grip.GetComponent<Renderer>().sharedMaterial = walnut;
                UnityEngine.Object.DestroyImmediate(grip.GetComponent<Collider>());

                var label = new GameObject("DieLegend", typeof(RectTransform)).AddComponent<TMPro.TextMeshPro>();
                label.transform.SetParent(stamp, false);
                label.transform.localPosition = new Vector3(0, .016f, -.0385f);
                label.rectTransform.sizeDelta = new Vector2(.125f, .018f);
                label.font = font;
                label.fontSize = .14f;
                label.alignment = TMPro.TextAlignmentOptions.Center;
                label.text = legend;
            }
            Stamp("APPROVED", -1.51f, 4f, LobbyFinish("BookSage"));
            Stamp("DENIED", -1.32f, -5f, LobbyFinish("BookTerra"));
        }

        private static void BuildBankerLamp(Transform parent, Vector3 foot)
        {
            PlaceModel(parent, "f1_cad_desk_lamp", foot, 0f, "Floor1_AAA/Arch_Detail");
            var pool = CreatePointLight(parent, "BankerLampPool", foot + new Vector3(0,.19f,-.042f), Color.white, 1.5f, 1.55f, 2800);
            pool.type = LightType.Spot;
            pool.spotAngle = 94f;
            pool.innerSpotAngle = 62f;
            pool.transform.rotation = Quaternion.LookRotation(Vector3.down, Vector3.forward);
        }

        private static void BuildBossRig(GameObject destructibleWall, Transform doorL, Transform doorR, Dictionary<string, Material> mats)
        {
            if (!destructibleWall || !doorL || !doorR || !doorL.parent || doorL == doorR || doorL.parent != doorR.parent)
                throw new InvalidOperationException("Floor 1 boss needs the arena wall and both north leaves on the same lift.");
            var lift = doorL.parent;
            var southLeft = RequireChild(lift, "SouthLeafLeft");
            var southRight = RequireChild(lift, "SouthLeafRight");
            var bossGo = new GameObject("ElevatorBoss_AIAgent_v01");
            bossGo.transform.position = new Vector3(0f, 0.05f, -6.4f);

            var boss = bossGo.AddComponent<ElevatorBossController>();
            boss.RocketPrefab=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Models/Floor1_CAD/Combat/f1_boss_rocket.glb");
            boss.DronePrefab=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Models/Floor1_CAD/Combat/f1_boss_drone.glb");
            boss.DestructibleArenaWall = destructibleWall;
            boss.NorthDoorLeft = doorL;
            boss.NorthDoorRight = doorR;
            boss.SouthDoorLeft = southLeft;
            boss.SouthDoorRight = southRight;
            var lensMat = SaveGeneratedMat("ElevatorAlarmLens", RuntimeModelLoader.CreateUrpLitMaterial(
                new Color32(255, 36, 20, 255), 0.12f, 0.62f, new Color(3.2f, 0.07f, 0.018f)));
            var alarms = new GameObject("PortalAlarms").transform;
            alarms.SetParent(lift, false);
            boss.PortalAlarms = alarms;
            foreach (int side in new[] { -1, 1 })
            {
                Vector3 pos = new Vector3(side * 1.65f, 3.35f, -8.8f);
                CreateBoxMesh(lift, $"AlarmBracket_{side}", pos + new Vector3(0, -0.11f, 0.04f),
                    new Vector3(0.25f, 0.07f, 0.25f), mats["plaque"], false);
                CreateBoxMesh(alarms, $"AlarmLens_{side}", pos, new Vector3(0.16f, 0.17f, 0.15f), lensMat, false);
                var light = new GameObject($"RotatingSpot_{side}").AddComponent<Light>();
                light.transform.SetParent(alarms, false);
                light.transform.position = pos;
                light.transform.rotation = Quaternion.Euler(24f, side * 42f, 0f);
                light.type = LightType.Spot;
                light.color = new Color32(255, 36, 20, 255);
                light.intensity = 13f;
                light.range = 7.5f;
                light.spotAngle = 70f;
                light.innerSpotAngle = 38f;
                light.shadows = LightShadows.None;
            }
            alarms.gameObject.SetActive(false);
        }

        private static void BuildSunlitAir(Transform parent)
        {
            var shader = AssetDatabase.LoadAssetAtPath<Shader>("Assets/Shaders/SunsetGodray.shader");
            if (!shader || !shader.isSupported)
            {
                Debug.LogWarning("[Floor1SceneBuilder] SunsetGodray shader unavailable; skipping window shafts and dust.");
                return;
            }
            var group = new GameObject("WindowLightAndDust").transform;
            group.SetParent(parent, false);
            var beam = new Material(shader);
            beam.SetColor("_Color", new Color32(255, 189, 126, 23));
            beam = SaveGeneratedMat("SunsetWindowShaft", beam);
            // Ellipsoids have curved sides: unlike crossed quads, a grazing view never reveals a card.
            void Shaft(Vector3 window, Vector3 landing, float width)
            {
                var shaft = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                shaft.name = "SunsetWindowShaft";
                shaft.transform.SetParent(group, false);
                shaft.transform.position = (window + landing) * .5f;
                Vector3 axis = window - landing;
                shaft.transform.rotation = Quaternion.FromToRotation(Vector3.up, axis.normalized);
                shaft.transform.localScale = new Vector3(width, axis.magnitude, width * .7f);
                UnityEngine.Object.DestroyImmediate(shaft.GetComponent<Collider>());
                var renderer = shaft.GetComponent<MeshRenderer>();
                renderer.sharedMaterial = beam;
                renderer.shadowCastingMode = ShadowCastingMode.Off;
                renderer.receiveShadows = false;
                renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
            }
            foreach (float z in new[] { -14.7f, -6.4f, 3.1f, 12.1f })
                Shaft(new Vector3(-37.8f, 4.65f, z), new Vector3(-26.4f, .11f, z-8.4f), 2.55f);
            foreach (float z in new[] { -18f, -3.2f, 14.2f })
                Shaft(new Vector3(37.8f, 7.5f, z), new Vector3(25.5f, .14f, z+4.1f), 2.2f);
            foreach (float x in new[] { -17.2f, -4.8f, 10f })
                Shaft(new Vector3(x, 8.2f, 37.8f), new Vector3(x+5.3f,.15f,22f), 2.8f);

            var dust = new Material(shader);
            dust.SetFloat("_DustMote", 1);
            dust.EnableKeyword("_DUST_MOTE");
            dust.SetColor("_Color", new Color32(255, 214, 148, 164));
            dust = SaveGeneratedMat("FloatingGoldDust", dust);
            void Dust(string name, Vector3 center, Vector3 size, uint seed)
            {
                var ps = new GameObject(name).AddComponent<ParticleSystem>();
                ps.transform.SetParent(group, false);
                ps.transform.localPosition = center;
                ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                ps.randomSeed = seed;
                var main = ps.main;
                main.duration = 12;
                main.startLifetime = 12;
                main.startSpeed = 0f;
                main.startSize = new ParticleSystem.MinMaxCurve(.015f, .03f);
                main.loop = true;
                main.prewarm = true;
                main.maxParticles = 260;
                var emission = ps.emission;
                emission.rateOverTime = 18f;
                var shape = ps.shape;
                shape.shapeType = ParticleSystemShapeType.Box;
                shape.scale = size;
                var drift = ps.velocityOverLifetime;
                drift.enabled = true;
                drift.x = .069f;
                drift.y = .027f;
                drift.z = .030f;
                var fade = ps.colorOverLifetime;
                fade.enabled = true;
                var gradient = new Gradient();
                gradient.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) },
                    new[] { new GradientAlphaKey(0, 0), new GradientAlphaKey(.9f, .18f), new GradientAlphaKey(.85f, .8f), new GradientAlphaKey(0, 1) });
                fade.color = gradient;
                var renderer = ps.GetComponent<ParticleSystemRenderer>();
                renderer.sharedMaterial = dust;
                renderer.shadowCastingMode = ShadowCastingMode.Off;
                renderer.receiveShadows = false;
            }
            Dust("LobbySunDust", new Vector3(.4f,2.4f,13.1f), new Vector3(10,3.5f,7), 31);
            Dust("AtriumSunDust", new Vector3(0,2.6f,-13), new Vector3(11,4,7), 32);
            Dust("OpenSpaceSunDust", new Vector3(-29.5f,2.35f,-6), new Vector3(12,3.6f,30), 33);
        }

        private static readonly Color32 WarmStrip = new Color32(255, 224, 184, 255);
        private static readonly Color32 PortalBlue = new Color32(204, 200, 196, 255);
        private const string LightingDir = "Assets/Scenes/Floor1_Entropic";

        public static void RebakeLightingAndProbesForOpenScene(Scene scene)
        {
            MuteBatchAudio();
            var arch = GameObject.Find("Floor1_Architecture");
            var props = GameObject.Find("Floor1_Props_And_Stations");
            var bossWall = GameObject.Find("DestructibleBossArenaWall");
            var entrance = GameObject.Find("Floor1_OfficeEntranceFacade");
            var ground = GameObject.Find("Floor1_GroundHallAndTechStairs");
            if (arch != null && props != null)
                PrepareStaticLighting(arch, props, bossWall);
            // Mark newly added 2026 Entrance Facade (with vertical sconces) & Ground Hall static for GI + ReflectionProbes!
            foreach (var extra in new[] { entrance, ground })
            {
                if (extra == null) continue;
                foreach (var r in extra.GetComponentsInChildren<MeshRenderer>(true))
                {
                    if (r.GetComponent<Canvas>() != null) continue;
                    GameObjectUtility.SetStaticEditorFlags(r.gameObject,
                        StaticEditorFlags.ContributeGI | StaticEditorFlags.ReflectionProbeStatic);
                }
            }
            ConfigureBakeSettings();
            BakeFloorLighting(scene);
        }

        private static void Area(Transform parent, string name, Vector3 center, Vector3 inward,
            Vector2 size, Color color, float radiance, float range = 38f)
        {
            var light = new GameObject(name).AddComponent<Light>();
            light.transform.SetParent(parent, false);
            light.transform.SetPositionAndRotation(center, Quaternion.LookRotation(inward,
                inward == Vector3.down ? Vector3.forward : Vector3.up));
            light.type = LightType.Rectangle;
            light.lightmapBakeType = LightmapBakeType.Baked;
            light.areaSize = size;
            light.color = color;
            light.intensity = radiance;
            light.range = range;
            light.shadows = LightShadows.Soft;
        }

        private static void PrepareStaticLighting(GameObject architecture, GameObject furniture, GameObject breakaway)
        {
            // Keep moving leaves, swap-state panels, effects, glazing and actors out of the bake.
            var excluded = new HashSet<Transform> { architecture.transform.Find("WindowLightAndDust") };
            if (breakaway) excluded.Add(breakaway.transform);
            var boss = UnityEngine.Object.FindFirstObjectByType<ElevatorBossController>();
            if (boss)
                excluded.UnionWith(new[] { boss.NorthDoorLeft, boss.NorthDoorRight, boss.SouthDoorLeft,
                    boss.SouthDoorRight, boss.PortalAlarms });
            foreach (var state in UnityEngine.Object.FindObjectsByType<FloorFixtureState>(FindObjectsSortMode.None))
            {
                if (state.Before) excluded.Add(state.Before.transform);
                if (state.After) excluded.Add(state.After.transform);
            }
            foreach (var gate in furniture.GetComponentsInChildren<QuarantineGateController>())
                excluded.Add(gate.transform);
            var skyline = architecture.transform.Find("MoscowCity_Skyline");
            if (skyline)
            {
                excluded.Add(skyline);
                foreach (var exterior in skyline.GetComponentsInChildren<MeshRenderer>())
                    GameObjectUtility.SetStaticEditorFlags(exterior.gameObject, StaticEditorFlags.ReflectionProbeStatic);
            }

            // Generate only missing UV2s, once per shared source mesh. Never modify a GLB or its importer.
            // Scene-local mesh copies are serialized alongside the renderer references on SaveScene.
            var charts = new Dictionary<Mesh, Mesh>();
            void Visit(Transform node)
            {
                if (excluded.Contains(node) || !node.gameObject.activeSelf) return;
                // Keep high-poly 35K-60K Pixal3D AAA props/characters lit by our 2057 Light Probes (prevents GPU VRAM -> CPU OpenRL fallback)
                if (node.name.StartsWith("f1_", StringComparison.OrdinalIgnoreCase)
                    || node.name.StartsWith("Floor1_AAA", StringComparison.OrdinalIgnoreCase)
                    || node.name.StartsWith("Veronika_AAA", StringComparison.OrdinalIgnoreCase))
                {
                    return;
                }
                if (node.TryGetComponent(out MeshRenderer renderer) && node.TryGetComponent(out MeshFilter filter)
                    && filter.sharedMesh && renderer.sharedMaterial && renderer.sharedMaterial.renderQueue < 3000)
                {
                    Mesh source = filter.sharedMesh;
                    if (!source.HasVertexAttribute(VertexAttribute.TexCoord1))
                    {
                        if (!charts.TryGetValue(source, out var unwrapped))
                        {
                            unwrapped = UnityEngine.Object.Instantiate(source);
                            unwrapped.name = source.name + "_LightmapUV";
                            // UV seams can split indexed vertices. The rasterizer may need a
                            // 32-bit index buffer even when the source GLB fitted in 16 bits.
                            long indices = 0;
                            for (int i = 0; i < source.subMeshCount; i++) indices += source.GetIndexCount(i);
                            if (indices > ushort.MaxValue && source.indexFormat == IndexFormat.UInt16)
                            {
                                unwrapped.indexFormat = IndexFormat.UInt32;
                                unwrapped.subMeshCount = source.subMeshCount;
                                for (int i = 0; i < source.subMeshCount; i++)
                                    unwrapped.SetIndices(source.GetIndices(i), source.GetTopology(i), i, false);
                            }
                            if (!Unwrapping.GenerateSecondaryUVSet(unwrapped))
                                throw new InvalidOperationException("Cannot chart " + source.name);
                            charts.Add(source, unwrapped);
                        }
                        filter.sharedMesh = unwrapped;
                    }
                    var flags = GameObjectUtility.GetStaticEditorFlags(node.gameObject);
                    GameObjectUtility.SetStaticEditorFlags(node.gameObject, flags |
                        StaticEditorFlags.ContributeGI | StaticEditorFlags.ReflectionProbeStatic);
                    renderer.receiveGI = ReceiveGI.Lightmaps;
                    // Tiny trim casts and receives bounce, but needs no individual atlas allocation.
                    if (renderer.bounds.size.magnitude < .7f) renderer.scaleInLightmap = 0f;
                }
                foreach (Transform child in node) Visit(child);
            }
            Visit(architecture.transform);
            Visit(furniture.transform);
            var sanctuary = GameObject.Find("HR_Veronika_SanctuaryArchitecture");
            if (sanctuary) Visit(sanctuary.transform);
            var table = GameObject.Find("Veronika_TarotTable");
            if (table) Visit(table.transform);
        }

        private static void ConfigureBakeSettings()
        {
            EnsureFolder(LightingDir);
            string path = LightingDir + "/Floor1.lighting";
            var settings = AssetDatabase.LoadAssetAtPath<LightingSettings>(path);
            if (!settings)
            {
                settings = new LightingSettings();
                AssetDatabase.CreateAsset(settings, path);
            }
            settings.bakedGI = true;
            settings.realtimeGI = false;
            settings.lightmapper = LightingSettings.Lightmapper.ProgressiveGPU;
            settings.maxBounces = 3;
            settings.indirectScale = 1.6f;
            settings.lightmapResolution = 12f;
            settings.lightmapMaxSize = 2048;
            settings.mixedBakeMode = MixedLightingMode.IndirectOnly;
            settings.directSampleCount = 32;
            settings.indirectSampleCount = 128;
            settings.environmentSampleCount = 64;
            settings.lightProbeSampleCountMultiplier = 4;
            settings.filteringMode = LightingSettings.FilterMode.Advanced;
            settings.denoiserTypeDirect = LightingSettings.DenoiserType.OpenImage;
            settings.denoiserTypeIndirect = LightingSettings.DenoiserType.OpenImage;
            Lightmapping.lightingSettings = settings;
            EditorUtility.SetDirty(settings);
        }

        private static void BakeFloorLighting(Scene scene)
        {
            var settings = Lightmapping.lightingSettings;
            bool Bake() => Lightmapping.Bake() && LightmapSettings.lightmaps.Length > 0 &&
                LightmapSettings.lightProbes && LightmapSettings.lightProbes.count > 0;
            if (!Bake())
            {
                Debug.LogWarning("[Floor1GI] GPU bake did not produce lighting; retrying Progressive CPU.");
                settings.lightmapper = LightingSettings.Lightmapper.ProgressiveCPU;
                EditorUtility.SetDirty(settings);
                if (!Bake()) throw new InvalidOperationException("No valid Floor 1 lightmaps/probes after CPU retry.");
            }

            // Persist HDR captures of the baked interior. Keep OnAwake refresh for the playable
            // door/actor states; the post-bake cube is retained as the probe's baked texture.
            foreach (var probe in UnityEngine.Object.FindObjectsByType<ReflectionProbe>(FindObjectsSortMode.None))
            {
                string path = LightingDir + "/" + probe.name + ".exr";
                probe.mode = ReflectionProbeMode.Custom;
                if (!Lightmapping.BakeReflectionProbe(probe, path))
                    throw new InvalidOperationException("Reflection bake failed: " + probe.name);
                AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
                var cube = AssetDatabase.LoadAssetAtPath<Cubemap>(path);
                if (!cube) throw new IOException("No cubemap at " + path);
                probe.bakedTexture = cube;
                probe.mode = ReflectionProbeMode.Realtime;
                probe.refreshMode = ReflectionProbeRefreshMode.OnAwake;
            }
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene)) throw new IOException("Cannot persist baked scene.");
            Debug.Log($"[Floor1GI] {settings.lightmapper}: {LightmapSettings.lightmaps.Length} atlases, " +
                $"{LightmapSettings.lightProbes.count} baked light probes.");
        }

        private static void BuildProbes(Transform parent, Floor1LayoutDto layout)
        {
            void Zone(string name, Vector3 at, Vector3 size, float zOffset = 0f)
            {
                var probe = new GameObject(name).AddComponent<ReflectionProbe>();
                probe.transform.SetParent(parent, false);
                probe.transform.localPosition = at;
                probe.size = size;
                probe.center = Vector3.forward * zOffset;
                probe.boxProjection = true;
                probe.resolution = 256;
                probe.mode = ReflectionProbeMode.Realtime;
                probe.refreshMode = ReflectionProbeRefreshMode.OnAwake;
                probe.intensity = .90f;
                probe.blendDistance = 2f;
            }
            Zone("SouthReceptionProbe", new Vector3(0, 2.5f, 12), new Vector3(32, 18, 48));
            Zone("NorthElevatorProbe", new Vector3(0, 1.7f, -13.4f), new Vector3(32, 19, 30), -9.8f);
            Zone("WestOfficeProbe", new Vector3(-25, 2.5f, -6), new Vector3(36, 18, 66));
            Zone("EastCorridorProbe", new Vector3(25, 2.5f, -6), new Vector3(36, 18, 66));

            var lpGo = new GameObject("Floor1LightProbes");
            lpGo.transform.SetParent(parent, false);
            var lpg = lpGo.AddComponent<LightProbeGroup>();
            var pts = new List<Vector3>();
            Physics.SyncTransforms();
            float halfX = layout.bounds.width * .5f;
            float halfZ = layout.bounds.depth * .5f;
            for (float x = -halfX + 1f; x < halfX; x += 2.8f)
                for (float z = -halfZ + 1f; z < halfZ; z += 2.8f)
                    foreach (float y in new[] { .55f, 1.55f, 2.55f })
                    {
                        var point = new Vector3(x, y, z);
                        if (!Physics.CheckSphere(point, .09f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                            pts.Add(point);
                    }
            lpg.probePositions = pts.ToArray();
        }

        private static int StripMissingScriptsInScene(Scene scene)
        {
            int total = 0;
            foreach (var root in scene.GetRootGameObjects())
            {
                total += StripMissingScriptsRecursive(root);
            }
            return total;
        }

        private static int StripMissingScriptsRecursive(GameObject go)
        {
            int count = GameObjectUtility.RemoveMonoBehavioursWithMissingScript(go);
            Transform t = go.transform;
            for (int i = 0; i < t.childCount; i++)
            {
                count += StripMissingScriptsRecursive(t.GetChild(i).gameObject);
            }
            return count;
        }

        // The hologram faces local +Z at z = -0.04. A point on the viewer side
        // puts a white specular spot across the lettering. Light the spill behind
        // the display and let its localized emissive layer carry the words.
        internal static void AddKycHologramGlow(Transform parent) =>
            CreatePointLight(parent, "KYC_HologramGlow", new Vector3(0f, 1.98f, -0.35f),
                new Color(0.22f, 0.85f, 1f), 0.20f, 1.65f, scaleForScene: false);

        private static Light CreatePointLight(Transform parent, string name, Vector3 localPos, Color col, float intensity, float range, float kelvin = 0f, bool scaleForScene = true)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            var l = go.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = col;
            l.useColorTemperature = kelvin > 0f;
            if (kelvin > 0f) l.colorTemperature = kelvin;
            l.intensity = scaleForScene ? intensity * .32f : intensity;
            l.range = range;
            l.shadows = LightShadows.None;
            return l;
        }

        private static GameObject CreateBoxMesh(Transform parent, string name, Vector3 pos, Vector3 size, Material mat, bool keepCollider)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            go.transform.localScale = size;
            go.GetComponent<Renderer>().sharedMaterial = mat;
            if (!keepCollider)
            {
                var c = go.GetComponent<Collider>();
                if (c != null) UnityEngine.Object.DestroyImmediate(c);
            }
            return go;
        }

        private static GameObject TryInstantiateEditorGlb(string assetPath, Transform parent)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(assetPath);
            if (prefab == null) return null;
            var inst = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
            Floor1AAAUpgradeIngestor.FinishPlanterRim(inst, assetPath);
            return inst;
        }

        private static string MapPropKindToGlb(string kind)
        {
            return kind switch
            {
                "DualMonitorDesk" => "prop_workstation_full.glb",
                "LeatherSofa" => "prop_leather_sofa.glb",
                "PottedFicus" => "prop_ficus_tree.glb",
                "RollingWhiteboard" => "prop_whiteboard.glb",
                "WaterCooler" => "prop_water_cooler.glb",
                "TrashBin" => "prop_trash_bin.glb",
                "FilingCabinet" => "prop_filing_cabinet.glb",
                "VendingMachine" => "prop_vending_machine.glb",
                "XeroxPhotocopier" => "prop_xerox_printer.glb",
                "MeetingDesk" => "office_workstation.glb",
                _ => "prop_filing_cabinet.glb"
            };
        }

        private static Floor1LayoutDto LoadFloor1Layout()
        {
            string path = Path.Combine(Application.dataPath, "Config", "Floor1_Layout.json");
            var layout = JsonUtility.FromJson<Floor1LayoutDto>(File.ReadAllText(path));
            if (layout == null) throw new InvalidDataException($"Empty Floor 1 layout: {path}");

            static bool Finite(float value) => !float.IsNaN(value) && !float.IsInfinity(value);
            static bool Positive(float value) => value > 0f && Finite(value);
            static bool Point(float[] v) => v != null && v.Length >= 3 && Finite(v[0]) && Finite(v[1]) && Finite(v[2]);
            static bool Size(float[] v) => Point(v) && v[0] > 0f && v[1] > 0f && v[2] > 0f;
            static bool ValidProp(OfficePropDto prop)
            {
                if (prop == null || string.IsNullOrWhiteSpace(prop.kind) || !Point(prop.position) || !Finite(prop.rotationYawDeg))
                    return false;
                if (prop.kind == "MeetingGlass" || prop.kind == "CeilingDuct") return Size(prop.size);
                // Other props can use the builder's default dimensions when none were supplied.
                return prop.size == null || Size(prop.size) || (Point(prop.size) && ToV3(prop.size) == Vector3.zero);
            }
            static void CheckRows<T>(T[] rows, string field, Predicate<T> valid, bool required = false)
            {
                if (required && (rows == null || rows.Length == 0))
                    throw new InvalidDataException($"Floor1_Layout.json: missing {field}.");
                if (rows == null) return;
                for (int i = 0; i < rows.Length; i++)
                    if (!valid(rows[i])) throw new InvalidDataException($"Floor1_Layout.json: invalid {field}[{i}].");
            }

            layout.bounds ??= new BoundsDto();
            if (!Positive(layout.bounds.width) || !Positive(layout.bounds.depth) || !Positive(layout.bounds.ceilingHeight))
                throw new InvalidDataException("Floor1_Layout.json: invalid floor bounds.");
            layout.benchIslandSpines ??= Array.Empty<BenchDto>();
            CheckRows(layout.benchIslandSpines, "benchIslandSpines", b => b != null && Point(b.center) &&
                Positive(b.spanWidth) && Positive(b.lightY) && b.lightY < layout.bounds.ceilingHeight);
            CheckRows(layout.interiorWallBays, "interiorWallBays", b => b != null && Point(b.center) && Size(b.size));
            CheckRows(layout.pillars, "pillars", p => p != null && Point(p.center) && Positive(p.halfW) && Positive(p.halfD));
            CheckRows(layout.landmarks?.centralElevatorCore?.walls, "centralElevatorCore.walls",
                w => w != null && Point(w.center) && Size(w.size), required: true);
            CheckRows(layout.roomDoors, "roomDoors", d => d != null && Point(d.position) && Mathf.Abs(d.exitSignZ) == 1f &&
                !string.IsNullOrWhiteSpace(d.kind) && !string.IsNullOrWhiteSpace(d.plaqueRu), required: true);
            if (Array.FindAll(layout.roomDoors, d => d.kind == "tech_staff").Length != 1)
                throw new InvalidDataException("Floor1_Layout.json: expected one tech_staff door for the threat director.");
            CheckRows(layout.quarantineGates, "quarantineGates", g => g != null && Point(g.position) &&
                Positive(g.clearWidth) && Positive(g.height), required: true);
            CheckRows(layout.galleyDesks, "galleyDesks", d => d != null && Point(d.deskPosition), required: true);
            CheckRows(layout.waterCoolerDispenserBays, "waterCoolerDispenserBays", c => c != null && Point(c.position) && Finite(c.yawDeg));
            CheckRows(layout.officeProps, "officeProps", ValidProp);
            return layout;
        }

        private static Vector3 ToV3(float[] arr)
        {
            if (arr == null || arr.Length < 3) return Vector3.zero;
            return new Vector3(arr[0], arr[1], arr[2]);
        }

        private static void EnsureFolder(string assetFolder)
        {
            if (AssetDatabase.IsValidFolder(assetFolder)) return;
            string parent = Path.GetDirectoryName(assetFolder)?.Replace("\\", "/");
            string leaf = Path.GetFileName(assetFolder);
            if (!string.IsNullOrEmpty(parent) && !AssetDatabase.IsValidFolder(parent)) EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, leaf);
        }

        private static void RegisterSceneInBuildSettings(string scenePath)
        {
            var list = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
            list.RemoveAll(s => string.Equals(s.path, scenePath, StringComparison.OrdinalIgnoreCase));
            list.Insert(0, new EditorBuildSettingsScene(scenePath, true));
            EditorBuildSettings.scenes = list.ToArray();
        }

        private static List<Vector2> ParsePendantLightsXZ()
        {
            var result = new List<Vector2>();
            string path = Path.Combine(Application.dataPath, "Config", "Floor1_Layout.json");
            if (!File.Exists(path)) return result;
            string json = File.ReadAllText(path);
            int keyIdx = json.IndexOf("\"pendantLightsXZ\"", StringComparison.Ordinal);
            if (keyIdx < 0) return result;
            int start = json.IndexOf('[', keyIdx);
            if (start < 0) return result;
            int depth = 0;
            int end = start;
            for (int i = start; i < json.Length; i++)
            {
                if (json[i] == '[') depth++;
                else if (json[i] == ']') { depth--; if (depth == 0) { end = i; break; } }
            }
            string block = json.Substring(start, end - start + 1);
            var matches = System.Text.RegularExpressions.Regex.Matches(block, @"\[\s*(-?\d+(?:\.\d+)?)\s*,\s*(-?\d+(?:\.\d+)?)\s*\]");
            foreach (System.Text.RegularExpressions.Match m in matches)
            {
                if (float.TryParse(m.Groups[1].Value, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float x) &&
                    float.TryParse(m.Groups[2].Value, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float z))
                {
                    result.Add(new Vector2(x, z));
                }
            }
            return result;
        }

        // JSON DTOs matching Floor1_Layout.json schema 1:1
#pragma warning disable 0649
        [Serializable] private sealed class Floor1LayoutDto
        {
            public BoundsDto bounds;
            public SpawnDto playerSpawn;
            public LandmarksDto landmarks;
            public RoomDoorDto[] roomDoors;
            public GateDto[] quarantineGates;
            public BenchDto[] benchIslandSpines;
            public WallBayDto[] interiorWallBays;
            public PillarDto[] pillars;
            public GalleyDeskDto[] galleyDesks;
            public WaterCoolerDto[] waterCoolerDispenserBays;
            public OfficePropDto[] officeProps;
        }
        [Serializable] private sealed class BoundsDto { public float width = 76f; public float depth = 76f; public float ceilingHeight = 11.2f; }
        [Serializable] private sealed class SpawnDto { public float[] position; }
        [Serializable] private sealed class LandmarksDto { public ElevatorCoreDto centralElevatorCore; }
        [Serializable] private sealed class ElevatorCoreDto { public WallRoleDto[] walls; }
        [Serializable] private sealed class WallRoleDto { public float[] center; public float[] size; public string role; }
        [Serializable] private sealed class BenchDto { public float[] center; public float spanWidth, lightY; }
        [Serializable] private sealed class GateDto { public float[] position; public float height, clearWidth; public bool alignedAlongZ; }
        [Serializable] private sealed class RoomDoorDto { public float[] position; public float exitSignZ; public string kind, plaqueRu; }
        [Serializable] private sealed class WallBayDto { public float[] center; public float[] size; public string zone; }
        [Serializable] private sealed class PillarDto { public float[] center; public float halfW; public float halfD; }
        [Serializable] private sealed class GalleyDeskDto { public float[] deskPosition; }
        [Serializable] private sealed class WaterCoolerDto { public float[] position; public float yawDeg; }
        [Serializable] private sealed class OfficePropDto
        {
            public string kind;
            public float[] position;
            public float[] size;
            public float rotationYawDeg;
            public bool hasCollision;
        }
#pragma warning restore 0649
    }
}
#endif
