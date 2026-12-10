#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace HowToVibeCoder.Editor
{
    /// <summary>Reserve 512px shadow maps for authored key lights; keep fills and baked lighting intact.</summary>
    public static class SceneShadowBudget
    {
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
                        light.shadowStrength = Mathf.Min(light.shadowStrength, .70f);
                    continue;
                }
                bool keep = selected.Contains(light);
                light.shadows = keep ? LightShadows.Soft : LightShadows.None;
                if (!keep) continue;
                light.shadowStrength = Mathf.Min(light.shadowStrength, .58f);
                // URP custom tiers read Light.shadowResolution as a raw pixel count.
                // shadowCustomResolution belongs to the built-in renderer and is ignored here.
                // Match URP's Inspector: the public enum setter rejects custom pixel values.
                var lightSettings=new SerializedObject(light);
                var resolution=lightSettings.FindProperty("m_Shadows.m_Resolution");
                if(resolution==null)throw new InvalidOperationException("Light shadow resolution property missing");
                resolution.intValue=512;
                lightSettings.ApplyModifiedPropertiesWithoutUndo();
                var data=light.GetUniversalAdditionalLightData();
                var serialized=new SerializedObject(data);
                var tier=serialized.FindProperty("m_AdditionalLightsShadowResolutionTier");
                if(tier==null)throw new InvalidOperationException("URP shadow tier property missing");
                tier.intValue=-1;serialized.ApplyModifiedPropertiesWithoutUndo();
            }
            Debug.Log("SHADOW_BUDGET floor="+floor+" punctualSpotMaps="+selected.Count+" resolution=512 pointMaps=0 bakedPreserved="+lights.Count(l=>l.lightmapBakeType==LightmapBakeType.Baked)+" clamped="+(candidates.Length-selected.Count));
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
                case 4:return n=="ViktoriaBriefingKey" || (n=="SecurityRoute" && (Mathf.Abs(p.z-8)<.01f || Mathf.Abs(p.z+8)<.01f));
                default:throw new ArgumentOutOfRangeException(nameof(floor));
            }
        }
    }
}
#endif
