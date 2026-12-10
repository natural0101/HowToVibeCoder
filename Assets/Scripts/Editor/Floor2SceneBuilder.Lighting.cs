#if UNITY_EDITOR
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace HowToVibeCoder.Editor
{
    public static partial class Floor2SceneBuilder
    {
        // Scene-only lighting. Shared render-pipeline assets remain unchanged.
        static void BuildInteriorLightingRefinement()
        {
            RenderSettings.ambientMode=AmbientMode.Trilight;
            RenderSettings.ambientSkyColor=new Color32(108,112,120,255);
            RenderSettings.ambientEquatorColor=new Color32(112,108,100,255);
            RenderSettings.ambientGroundColor=new Color32(66,58,52,255);
            var sun=RenderSettings.sun;
            sun.shadowStrength=.75f;sun.shadowBias=.04f;sun.shadowNormalBias=.2f;
            sun.GetUniversalAdditionalLightData().usePipelineSettings=false;

            // These are pools on the floor, not emitter positions. The first eight retain
            // their key indices for SceneShadowBudget; the others only receive diffuse fill.
            const int arenaKey=6,keyCount=8,loungeTable=14,conferenceTable=15;
            var floorTargets=new[]{
                new Vector2(-12,10),new Vector2(-21,11),new Vector2(13,9),new Vector2(13,-6),
                new Vector2(-19,-9),new Vector2(19,-16),new Vector2(0,-15),new Vector2(-1,15),
                new Vector2(-18,-19),new Vector2(-13,-2),new Vector2(-13,21),new Vector2(13,21),
                new Vector2(20,5),new Vector2(20,-3),new Vector2(7.1f,5.14f),new Vector2(6.9f,-4.5f)
            };
            for(int i=0;i<floorTargets.Length;i++)
            {
                var target=new Vector3(floorTargets[i].x,0,floorTargets[i].y);
                bool meeting=i==loungeTable || i==conferenceTable;
                // The arena has an emissive ring on the fixed slab, not on the moving lid.
                var fixture=i==arenaKey ? _architecture.Find("f2_hatch_ceiling_panel") : NearestCeilingStrip(target);
                if(!fixture)throw new System.InvalidOperationException("Missing Floor 2 light fixture for "+target);
                var source=fixture.TransformPoint(i==arenaKey ? new Vector3(2.19f,-.14f,0) : Vector3.down*.06f);
                var bounce=new GameObject("Floor2_CeilingFill").AddComponent<Light>();
                bounce.transform.SetParent(fixture,false);
                // Keep the table fills inside the rooms, not across the glass at the nearest strip.
                bounce.transform.position=meeting ? target+Vector3.up*2.6f : Vector3.Lerp(target,source,2.6f/source.y);
                bounce.type=LightType.Point;
                bounce.color=meeting || i==arenaKey ? new Color(1,.86f,.69f) : new Color(1,.98f,.95f);
                bounce.intensity=meeting ? .85f : .35f;bounce.range=meeting ? 5.5f : 9f;bounce.shadows=LightShadows.None;
                if(i>=keyCount)continue;
                var light=new GameObject("Floor2_InteriorKey_"+i).AddComponent<Light>();
                light.transform.SetParent(fixture,false);
                light.transform.SetPositionAndRotation(source,Quaternion.FromToRotation(Vector3.forward,target-source));
                light.type=LightType.Spot;light.spotAngle=92;light.innerSpotAngle=62;
                light.range=9;light.intensity=14f;
                light.color=i==arenaKey ? new Color(1,.83f,.63f) : new Color(1,.95f,.85f);
                light.shadows=LightShadows.Soft;light.shadowStrength=.65f;
                light.shadowBias=.035f;light.shadowNormalBias=.14f;
                light.GetUniversalAdditionalLightData().usePipelineSettings=false;
            }
        }

        static void RefineKitchenPendantCones(Transform overhaul)
        {
            var kitchen = overhaul.Find("Zone_01_KitchenCoffeePoint");
            if (!kitchen) return;

            foreach (Transform pendant in kitchen)
            {
                if (!pendant.name.StartsWith("Kitchen_Pendant_", System.StringComparison.Ordinal)) continue;
                var bulb = pendant.Find("BulbGlow");
                if (!bulb) continue;

                // A Unity cylinder extends one local unit below its centre. Emit just below the opal.
                var spot = FixtureSpot(pendant, "PendantCounterPool", bulb.TransformPoint(0, -1.08f, 0), -bulb.up);
                spot.color = new Color32(255, 213, 165, 255);
                // At the counter the 40-degree cores stay separate; the 64-degree edges overlap.
                spot.spotAngle = 64f;
                spot.innerSpotAngle = 40f;
                spot.range = 2.45f;
                spot.intensity = 3.2f;
            }
        }

        static Light FixtureSpot(Transform fixture, string name, Vector3 source, Vector3 direction)
        {
            var pool = fixture.Find(name);
            if (!pool)
            {
                pool = new GameObject(name).transform;
                pool.SetParent(fixture, false);
            }
            pool.SetPositionAndRotation(source, Quaternion.FromToRotation(Vector3.forward, direction));
            if (!pool.TryGetComponent<Light>(out var spot)) spot = pool.gameObject.AddComponent<Light>();
            spot.type = LightType.Spot;
            spot.lightmapBakeType = LightmapBakeType.Realtime;
            spot.shadows = LightShadows.None;
            // The GI pass disables existing local lights before saving. Restore only this fixture's pool.
            pool.gameObject.SetActive(true);
            return spot;
        }

        static Transform NearestCeilingStrip(Vector3 target)
        {
            Transform nearest=null;
            float best=float.PositiveInfinity;
            foreach(Transform fixture in _architecture)
            {
                if(fixture.name!="f2_ceiling_light")continue;
                var offset=fixture.position-target;
                float distance=offset.x*offset.x+offset.z*offset.z;
                if(distance>=best)continue;
                best=distance;nearest=fixture;
            }
            return nearest;
        }
    }
}
#endif
