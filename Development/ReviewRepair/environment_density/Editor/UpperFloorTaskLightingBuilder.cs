#if UNITY_EDITOR
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEditor;

namespace HowToVibeCoder.Editor
{
    /// <summary>Local task/navigation pools; no shared pipeline or post-exposure changes.</summary>
    public static class UpperFloorTaskLightingBuilder
    {
        public static void Build(int floor)
        {
            if(floor!=3 && floor!=4)return;
            var root=new GameObject("Floor"+floor+"_LocalTaskLighting").transform;
            if(floor==3)
            {
                foreach(float x in new[]{-20f,-15f,-10f})foreach(float z in new[]{13f,7f,1f})
                    Spot(root,"TradingTask",new Vector3(x,4.45f,z),new Vector3(x,.75f,z),
                        new Color(1,.94f,.84f),20,8,80,true);
                foreach(float x in new[]{-22f,-18f,-14f,14f,18f,22f})
                    Spot(root,"CoolingServiceTask",new Vector3(x,4.35f,-19.5f),new Vector3(x,1f,-21),
                        new Color(.82f,.90f,.93f),11,7,75,false);
                Spot(root,"KristinaBriefingKey",new Vector3(-6.5f,3.7f,13.2f),new Vector3(-8,1.35f,16),
                    new Color(.90f,.95f,1),12,5.5f,55,true);
                Spot(root,"EntryWayfinding",new Vector3(0,4.1f,19),new Vector3(0,3.2f,21.958f),
                    new Color(.80f,.91f,1),7,5,70,false);
                Spot(root,"GpuWayfinding",new Vector3(17,4.4f,16),new Vector3(17,2.7f,14.016f),
                    new Color(.80f,.91f,1),7,5,70,false);
                Spot(root,"CryoWayfinding",new Vector3(-18,4.3f,-21.5f),new Vector3(-18,2.6f,-23.896f),
                    new Color(.80f,.91f,1),7,5,70,false);
            }
            else
            {
                foreach(float x in new[]{16f,20f,24f})
                    Spot(root,"ArchiveServiceTask",new Vector3(x,3.22f,-13),new Vector3(x,1f,-13),
                        new Color(.96f,.95f,.89f),7,5.5f,90,false);
                Spot(root,"SecurityIntakeTask",new Vector3(-20,5.5f,19),new Vector3(-20,.7f,20),
                    new Color(1f,.91f,.77f),18,8,75,false);
                // Existing omnidirectional fill was aimed mostly at the nearby white ceiling.
                // Keep its bounce while shifting key illumination down to the actual work areas.
                foreach(var light in Object.FindObjectsByType<Light>(FindObjectsSortMode.None))
                    if(light.name=="CeilingLight")light.intensity=6;
                Spot(root,"PolygraphTask",new Vector3(-20,3.13f,-6.8f),new Vector3(-20,.75f,-7),
                    new Color(.93f,.96f,1),7,5.5f,92,true);
                Spot(root,"ViktoriaBriefingKey",new Vector3(-11.5f,3.7f,12.2f),new Vector3(-13,1.35f,15),
                    new Color(.90f,.95f,1),10,5.5f,55,true);
                foreach(float z in new[]{16f,8f,0f,-8f})
                    Spot(root,"SecurityRoute",new Vector3(-1.6f,6.8f,z),new Vector3(.8f,0,z+1),
                        new Color(.88f,.94f,1),36,11,90,true);
                foreach(int side in new[]{-1,1})foreach(float z in new[]{12f,-6f})
                    Spot(root,"SecurityWorkstation",new Vector3(side*14,z<0?3.15f:6.8f,z),new Vector3(side*16,.75f,z),
                        new Color(.90f,.96f,1),z<0?7:32,z<0?6:11,90,true);
                foreach(int side in new[]{-1,1})
                    Spot(root,"BalconyContact",new Vector3(side*9,6.8f,-19),new Vector3(side*10,3.2f,-20),
                        new Color(.86f,.94f,1),14,7,85,true);
            }
        }
        static void Spot(Transform parent,string name,Vector3 position,Vector3 target,Color color,float intensity,float range,float angle,bool shadows)
        {
            var go=new GameObject(name);go.transform.SetParent(parent,false);
            go.transform.SetPositionAndRotation(position,Quaternion.LookRotation(target-position));
            var light=go.AddComponent<Light>();light.type=LightType.Spot;light.color=color;
            light.intensity=intensity;light.range=range;light.spotAngle=angle;light.innerSpotAngle=angle*.62f;
            light.shadows=shadows?LightShadows.Soft:LightShadows.None;light.shadowStrength=.6f;
            light.shadowBias=.035f;light.shadowNormalBias=.14f;light.shadowCustomResolution=512;
            var data=light.GetUniversalAdditionalLightData();data.usePipelineSettings=false;
            var serialized=new SerializedObject(data);serialized.FindProperty("m_AdditionalLightsShadowResolutionTier").intValue=-1;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
#endif
