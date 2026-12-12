#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace HowToVibeCoder.Editor
{
    /// <summary>Reserve 512px shadow maps for authored key lights; keep fills and baked lighting intact.</summary>
    public static class SceneShadowBudget
    {
        private const int SpotShadowResolution = 512;
        private const string Floor2BakedRig = "F2_Stanley_BakedLighting";

        public static void TuneKycHologram(GameObject root)
        {
            var replacements=new Dictionary<Material,Material>();
            foreach(var renderer in root.GetComponentsInChildren<Renderer>(true))
            {
                var slots=renderer.sharedMaterials;
                for(int i=0;i<slots.Length;i++)
                {
                    var source=slots[i];if(!source || source.name.StartsWith("ReviewKyc_"))continue;
                    if(!source.name.StartsWith("Mat_Holo_"))continue;
                    if(!replacements.TryGetValue(source,out var tuned))
                    {
                        string name="ReviewKyc_"+source.name;
                        string path="Assets/Materials/Generated/"+name+".mat";
                        tuned=AssetDatabase.LoadAssetAtPath<Material>(path);
                        if(!tuned){tuned=new Material(source);AssetDatabase.CreateAsset(tuned,path);}
                        else tuned.CopyPropertiesFromMaterial(source);
                        tuned.name=name;
                        float scale=source.name.Contains("Text")?.42f:.28f;
                        foreach(string property in new[]{"_EmissionColor","emissiveFactor"})
                            if(tuned.HasProperty(property))tuned.SetColor(property,source.GetColor(property)*scale);
                        EditorUtility.SetDirty(tuned);replacements.Add(source,tuned);
                    }
                    slots[i]=tuned;
                }
                renderer.sharedMaterials=slots;
            }
        }
        public static void Apply(int floor)
        {
            if (floor < 1 || floor > 4)
                throw new ArgumentOutOfRangeException(nameof(floor));

            MultiFloorStanleyBakeOverhaul.TuneArchitecturalFinishes(floor);
            var roots = SceneManager.GetActiveScene().GetRootGameObjects()
                .OrderBy(root => root.transform.GetSiblingIndex()).ToArray();
            var bakedRig = roots.FirstOrDefault(root => root.name == $"F{floor}_Stanley_BakedLighting");
            if (bakedRig) MultiFloorStanleyBakeOverhaul.TuneRoomReflectionProbes(bakedRig.transform);
            foreach(var renderer in roots.SelectMany(root => root.GetComponentsInChildren<MeshRenderer>()))
            {
                if (!renderer.gameObject.activeInHierarchy) continue;
                bool tile=false,moving=false;
                for(var t=renderer.transform;t;t=t.parent)
                {
                    string n=t.name;
                    if(n.Contains("ShaftCover") || n.Contains("Hatch") || n.Contains("Door") || n.Contains("Shutter"))moving=true;
                    if(n=="f3_floor" || n=="f4_floor" || n=="f3_wall" || n=="f4_wall" || n=="f3_service_ceiling" || n=="f4_service_ceiling" || n=="f2_floor_field" || n=="f2_wall_panel" || n=="f2_ceiling_plain")tile=true;
                }
                if(tile && !moving)GameObjectUtility.SetStaticEditorFlags(renderer.gameObject,
                    GameObjectUtility.GetStaticEditorFlags(renderer.gameObject)|StaticEditorFlags.BatchingStatic);
            }
            var lights = roots.SelectMany(root => root.GetComponentsInChildren<Light>(true)).ToArray();
            // Stable hierarchy order breaks ties; an inactive duplicate must not evict a live key.
            var candidates = lights.Where(light => light.type == LightType.Spot
                    && light.lightmapBakeType != LightmapBakeType.Baked && IsKey(light, floor))
                .OrderByDescending(light => light.isActiveAndEnabled)
                .ThenByDescending(light => light.name.EndsWith("BriefingKey", StringComparison.Ordinal))
                .ToArray();
            // Trading needs three desk keys plus Kristina's briefing light.
            int spotBudget = floor switch { 1 => 2, 3 => 4, _ => 3 };
            var selected = new HashSet<Light>(candidates.Take(spotBudget));
            foreach(var light in lights)
            {
                if (light.lightmapBakeType == LightmapBakeType.Baked) continue;
                if (light.type == LightType.Directional)
                {
                    if (light.shadows != LightShadows.None)
                    {
                        light.shadowStrength = Mathf.Min(light.shadowStrength, .70f);
                        TuneDirectionalShadow(light);
                    }
                    continue;
                }
                bool keep = selected.Contains(light);
                light.shadows = keep ? LightShadows.Soft : LightShadows.None;
                if (!keep) continue;
                light.shadowStrength = Mathf.Min(light.shadowStrength, .58f);
                TuneSpotShadow(light);
            }
            Debug.Log("SHADOW_BUDGET floor="+floor+" punctualSpotMaps="+selected.Count+" resolution="+SpotShadowResolution+" pointMaps=0 bakedPreserved="+lights.Count(l=>l.lightmapBakeType==LightmapBakeType.Baked)+" clamped="+(candidates.Length-selected.Count));
        }

        private static void TuneDirectionalShadow(Light light)
        {
            // The authored F2 sun is the reference. URP still scales these by each cascade's texel size.
            light.GetUniversalAdditionalLightData().usePipelineSettings = false;
            light.shadowBias = 0.04f;
            light.shadowNormalBias = 0.20f;
        }

        private static void TuneSpotShadow(Light light)
        {
            // URP scales spot bias by range * tan(half angle). Keep the desk-key bias on narrow
            // cones, but cap the inset on broad ceiling pools at the footprint of a 90°, 9 m key.
            const float referenceHalfWidth = 9f;
            float halfWidth = light.range * Mathf.Tan(light.spotAngle * 0.5f * Mathf.Deg2Rad);
            float scale = referenceHalfWidth / Mathf.Max(referenceHalfWidth, halfWidth);
            light.shadowBias = 0.035f * scale;
            light.shadowNormalBias = 0.14f * scale;

            var data = light.GetUniversalAdditionalLightData();
            data.usePipelineSettings = false;
            data.softShadowQuality = SoftShadowQuality.Medium;

            // URP's custom tier reads the pixel count from m_Resolution, not shadowCustomResolution.
            using var lightSettings = new SerializedObject(light);
            var resolution = lightSettings.FindProperty("m_Shadows.m_Resolution")
                ?? throw new InvalidOperationException("Light shadow resolution property missing");
            resolution.intValue = SpotShadowResolution;
            lightSettings.ApplyModifiedPropertiesWithoutUndo();

            using var urpSettings = new SerializedObject(data);
            var tier = urpSettings.FindProperty("m_AdditionalLightsShadowResolutionTier")
                ?? throw new InvalidOperationException("URP shadow tier property missing");
            tier.intValue = UniversalAdditionalLightData.AdditionalLightsShadowResolutionTierCustom;
            urpSettings.ApplyModifiedPropertiesWithoutUndo();
        }

        [InitializeOnLoadMethod]
        private static void RegisterFloor2BakeFinishing()
        {
            EditorSceneManager.sceneSaving -= FinishFloor2BakedRig;
            EditorSceneManager.sceneSaving += FinishFloor2BakedRig;
        }

        private static void FinishFloor2BakedRig(Scene scene, string path)
        {
            // Both HR bake commands replace the entire rig after Apply(2), then save before baking.
            if (Application.isPlaying || path != Floor2SceneBuilder.ScenePath) return;
            var roots = scene.GetRootGameObjects();
            var rig = roots.FirstOrDefault(root => root.name == Floor2BakedRig);
            if (!rig) return;

            MultiFloorStanleyBakeOverhaul.TuneRoomReflectionProbes(rig.transform);
            foreach (var light in rig.GetComponentsInChildren<Light>(true))
                if (light.type == LightType.Spot && light.lightmapBakeType == LightmapBakeType.Mixed &&
                    light.shadows != LightShadows.None && IsKey(light, 2))
                    TuneSpotShadow(light);

            var sunset = roots.FirstOrDefault(root => root.name == "Floor2_Sunset");
            if (sunset && sunset.TryGetComponent<Light>(out var sun) && sun.type == LightType.Directional &&
                sun.lightmapBakeType != LightmapBakeType.Baked && sun.shadows != LightShadows.None)
                TuneDirectionalShadow(sun);
        }

        static bool IsKey(Light light,int floor)
        {
            string n=light.name;var p=light.transform.position;
            switch(floor)
            {
                case 1:return n=="Amber cross key" || n=="Header steel rim";
                // The Stanley bake disables the interior rig and replaces it with three mixed keys.
                case 2:return n=="Floor2_InteriorKey_0" || n=="Floor2_InteriorKey_6" || n=="Floor2_InteriorKey_7"
                        || n=="MX_Corridor_Mid" || n=="MX_Kitchen_Key" || n=="MX_OpenSpace_Key";
                case 3:return n=="KristinaBriefingKey" || n.StartsWith("TradingRowKey_",StringComparison.Ordinal) || (n=="TradingTask" && Mathf.Abs(p.x+15)<.01f);
                // The two portal keys start on the arch centreline and finish at the
                // centre of the adjacent diffuser two metres towards the entrance.
                case 4:return n=="ViktoriaBriefingKey" || (n=="SecurityRoute" &&
                    (Mathf.Abs(Mathf.Abs(p.z)-8)<.01f || Mathf.Abs(Mathf.Abs(p.z-2)-8)<.01f));
                default:throw new ArgumentOutOfRangeException(nameof(floor));
            }
        }
    }
}
#endif
