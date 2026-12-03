#if UNITY_EDITOR
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEditor;

namespace HowToVibeCoder.Editor
{
    public static partial class Floor2SceneBuilder
    {
        // Scene-only lighting. Shared render-pipeline assets remain unchanged.
        static void BuildInteriorLightingRefinement()
        {
            RenderSettings.ambientMode=AmbientMode.Trilight;
            RenderSettings.ambientSkyColor=new Color32(108,112,120,255);
            RenderSettings.ambientEquatorColor=new Color32(146,124,102,255);
            RenderSettings.ambientGroundColor=new Color32(66,58,52,255);
            foreach(var light in Object.FindObjectsByType<Light>(FindObjectsSortMode.None))
            {
                if(light.name=="Floor2_CeilingFill")
                {
                    // Soft return light reaches the underside of the actual ceiling.
                    light.intensity=1.1f;
                    light.transform.position=new Vector3(light.transform.position.x,3.8f,light.transform.position.z);
                }
                else if(light.name=="Floor2_Sunset")
                {
                    light.shadowStrength=.75f;light.shadowBias=.04f;light.shadowNormalBias=.2f;
                    light.GetUniversalAdditionalLightData().usePipelineSettings=false;
                }
            }
            var positions=new[]{
                new Vector3(-12,4.24f,10),new Vector3(-21,4.24f,11),
                new Vector3(13,4.24f,9),new Vector3(13,4.24f,-6),
                new Vector3(-17,4.24f,-10),new Vector3(17,4.24f,-17),
                new Vector3(0,4.24f,-15),new Vector3(0,4.24f,16)
            };
            for(int i=0;i<positions.Length;i++)
            {
                var light=new GameObject("Floor2_InteriorKey_"+i).AddComponent<Light>();
                light.transform.SetPositionAndRotation(positions[i],Quaternion.Euler(90,0,0));
                light.type=LightType.Spot;light.spotAngle=110;light.innerSpotAngle=75;
                light.range=11;light.intensity=5.5f;light.color=new Color(1,.95f,.85f);
                light.shadows=LightShadows.Soft;light.shadowStrength=.65f;
                light.shadowBias=.035f;light.shadowNormalBias=.14f;
                light.shadowCustomResolution=512;
                var data=light.GetUniversalAdditionalLightData();data.usePipelineSettings=false;
                var serialized=new SerializedObject(data);
                serialized.FindProperty("m_AdditionalLightsShadowResolutionTier").intValue=-1;
                serialized.ApplyModifiedPropertiesWithoutUndo();
            }
        }
    }
}
#endif
