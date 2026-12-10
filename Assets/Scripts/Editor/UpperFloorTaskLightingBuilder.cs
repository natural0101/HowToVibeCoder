#if UNITY_EDITOR
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEditor;
using System;
using System.Collections.Generic;
using System.Linq;
using Object = UnityEngine.Object;

namespace HowToVibeCoder.Editor
{
    /// <summary>Local task and navigation pools for the upper offices.</summary>
    public static class UpperFloorTaskLightingBuilder
    {
        public static void Build(int floor)
        {
            if(floor!=3 && floor!=4)return;
            ReadActualDiffusers();
            var root=new GameObject("Floor"+floor+"_LocalTaskLighting").transform;
            if(floor==3)
            {
                foreach(float x in new[]{-20f,-15f,-10f})foreach(float z in new[]{13f,7f,1f})
                {
                    var target=new Vector3(x,.82f,z-.8f);
                    // Outer keys sit below the actual luminous strip. The middle three are softer cross-fill;
                    // keep their X=-15 identity for the root-owned four-map shadow budget.
                    var origin=x==-15f ? new Vector3(x,4.56f,z-.8f) : DiffuserBelow(target,4,5);
                    Spot(root,"TradingTask",origin,target,new Color(1,.95f,.86f),x==-15f?20:28,7,62,true);

                    // The centre LCD faces its keyboard (+Z); stop the spill at this desk.
                    Spot(root, "TradingScreenBounce", new Vector3(x, 1.18f, z - .07f),
                        new Vector3(x, .81f, z + .24f), new Color(.57f, .86f, 1f), .55f, .95f, 92, false);
                }
                var props = root.gameObject.scene.GetRootGameObjects().Single(go => go.name == "Floor3_Props");
                foreach (Transform desk in props.transform)
                {
                    var lamp = desk.Find("f1_cad_desk_lamp");
                    if (!lamp) continue;
                    // The CAD lens underside is at (.0, .202, .042) before scaling.
                    var origin = lamp.TransformPoint(new Vector3(0, .200f, .042f));
                    Spot(root, "TradingDeskLamp", origin, origin + new Vector3(0, -.4f, .06f),
                        new Color(1f, .76f, .50f), .065f, .55f, 77, false);
                }

                // Graze the low acoustic canopy from the west wall; the aisle side of
                // its stepped fascia sends a cooler wash up onto the higher service soffit.
                foreach (float z in new[] { 13f, 7f, 1f })
                {
                    Spot(root, "TradingWestCove", new Vector3(-25.68f, 3.32f, z),
                        new Vector3(-23.25f, 4.08f, z), new Color(1f, .78f, .56f), 5f, 5.2f, 98, false);
                    Spot(root, "TradingAisleCove", new Vector3(-5.90f, 4.15f, z),
                        new Vector3(-3.55f, 4.68f, z), new Color(.60f, .79f, 1f), 4f, 5f, 96, false);
                }
                foreach(float z in new[]{15f,7f,-1f})
                    Spot(root,"TradingAcousticWall",new Vector3(-23.6f,3.8f,z),new Vector3(-25.75f,1.6f,z),
                        new Color(1,.90f,.76f),14,5.5f,84,false);
                foreach(float x in new[]{-22f,-18f,-14f,14f,18f,22f})
                    Spot(root,"CoolingServiceTask",new Vector3(x,4.35f,-19.5f),new Vector3(x,1f,-21),
                        new Color(.82f,.90f,.93f),11,7,75,false);
                // Cross-light from the canopy edge: Kristina's face is in the core,
                // her keyboard is on its shoulder, and the next trading desk stays cool.
                Spot(root, "KristinaBriefingKey", new Vector3(-6.15f, 4f, 13.52f), new Vector3(-8f, 1.34f, 15.28f),
                    new Color(1f, .80f, .62f), 38f, 6.4f, 52f, true);
                // Pick out the approach-side arc of the 3.8 m rim, not the dark shaft below it.
                var rim = new Vector3(0, .06f, -12.2f);
                Spot(root, "CryptoShaftRim", DiffuserBelow(rim, 4, 5), rim,
                    new Color(1f, .76f, .50f), 18f, 7f, 48, false);
                Spot(root,"EntryWayfinding",new Vector3(0,4.1f,19),new Vector3(0,3.2f,21.958f),
                    new Color(.80f,.91f,1),7,5,70,false);
                Spot(root,"GpuWayfinding",new Vector3(17,4.4f,16),new Vector3(17,2.7f,14.016f),
                    new Color(.80f,.91f,1),7,5,70,false);
                Spot(root,"CryoWayfinding",new Vector3(-18,4.3f,-21.5f),new Vector3(-18,2.6f,-23.896f),
                    new Color(.80f,.91f,1),7,5,70,false);
            }
            else
            {
                // Cabinet normals face +Z. Aim from the aisle in front, not down behind each cabinet bank.
                foreach(float x in new[]{16f,20f,24f})foreach(float rowZ in new[]{-9f,-17.5f})
                {
                    var target=new Vector3(x,1.28f,rowZ+.37f);
                    Spot(root,"ArchiveCabinetTask",DiffuserBelow(new Vector3(x,0,rowZ+1.5f),3,4),target,
                        new Color(.91f,.96f,1),14,5.5f,78,false);
                }
                foreach(float x in new[]{17f,22f})
                {
                    var target=new Vector3(x,.96f,-13);
                    Spot(root,"ArchiveServiceTask",DiffuserBelow(target,3,4),target,
                        new Color(1,.96f,.87f),12,5.5f,68,false);
                }
                Spot(root,"ArchiveCeilingReturn",new Vector3(20,1.3f,-13),new Vector3(20,3.4f,-13),
                    new Color(.92f,.96f,1),4.8f,3.5f,110,false);
                Spot(root,"SecurityIntakeTask",new Vector3(-20,5.5f,19),new Vector3(-20,.7f,20),
                    new Color(1f,.91f,.77f),28,8,75,false);
                // Existing omnidirectional fill was aimed mostly at the nearby white ceiling.
                // Keep its bounce while shifting key illumination down to the actual work areas.
                foreach(var light in Object.FindObjectsByType<Light>(FindObjectsSortMode.None))
                    if(light.name=="CeilingLight")light.intensity=3;
                foreach(float x in new[]{-20f,-16f})
                {
                    var target=new Vector3(x,.86f,-7);
                    Spot(root,"PolygraphTask",DiffuserBelow(target,3,4),target,
                        new Color(.93f,.96f,1),16,5.5f,70,false);
                }
                // Small local return from the light tabletops; no global ambient/exposure lift.
                foreach(float z in new[]{-8f,-4f})
                    Spot(root,"PolygraphAcousticWall",new Vector3(-23.3f,3.05f,z),new Vector3(-25.75f,1.45f,z),
                        new Color(1,.93f,.83f),6,4.6f,85,false);
                Spot(root,"PolygraphCeilingReturn",new Vector3(-18.5f,1.4f,-7.2f),new Vector3(-18.5f,3.3f,-7.2f),
                    new Color(.93f,.96f,1),4f,3,115,false);
                // The agreement and Viktoria share one warm pool, distinct from the
                // cool work lights on the two adjacent evidence lecterns.
                Spot(root, "ViktoriaBriefingKey", new Vector3(-10.95f, 3.58f, 12.25f), new Vector3(-13f, 1.41f, 14.56f),
                    new Color(1f, .85f, .67f), 39f, 6.4f, 46f, true);
                foreach(float z in new[]{16f,8f,0f,-8f})
                    Spot(root,"SecurityRoute",new Vector3(-1.6f,6.8f,z),new Vector3(.8f,0,z+1),
                        new Color(.88f,.94f,1),36,11,90,true);
                // Rake the west gate from its workroom diffuser instead of washing
                // the briefing desk with a second broad, cool key.
                var westDiffuser = DiffuserBelow(new Vector3(-16f, 0f, 10f), 7f, 8f);
                Spot(root, "SecurityGateWash", westDiffuser, new Vector3(-7f, 1.1f, 10f),
                    new Color(.80f, .91f, 1f), 48f, 15f, 46f, false);
                Spot(root, "SecurityWorkstation", new Vector3(14f, 6.8f, 12f), new Vector3(16f, .75f, 12f),
                    new Color(.90f, .96f, 1f), 32f, 11f, 90f, true);
                foreach(int side in new[]{-1,1})
                    Spot(root,"BalconyContact",new Vector3(side*9,6.8f,-19),new Vector3(side*10,3.2f,-20),
                        new Color(.86f,.94f,1),14,7,85,true);
            }
        }

        public static void PolishReadability(int floor)
        {
            if(floor!=3 && floor!=4)return;
            // Neutral room return lifts unbaked props and faces without replacing their keys.
            RenderSettings.ambientMode=UnityEngine.Rendering.AmbientMode.Trilight;
            RenderSettings.ambientSkyColor=new Color(.62f,.65f,.68f);
            RenderSettings.ambientEquatorColor=new Color(.49f,.52f,.55f);
            RenderSettings.ambientGroundColor=new Color(.34f,.36f,.39f);
            RenderSettings.ambientIntensity=1f;
            var securityProps = floor == 4 ? GameObject.Find("Floor4_Props").transform : null;
            foreach(var light in Object.FindObjectsByType<Light>(FindObjectsSortMode.None))
            {
                if(light.lightmapBakeType==LightmapBakeType.Baked || light.shadows!=LightShadows.None)continue;
                var position=light.transform.position;
                if(light.transform.parent && light.transform.parent.name.EndsWith("_OvernightLightRig",StringComparison.Ordinal))
                {
                    // Lower the old ceiling-level omnidirectional fill so it reads as room
                    // return, not bright circles above the physical diffusers.
                    light.transform.position=new Vector3(position.x,2.7f,position.z);
                    light.color=new Color(.92f,.95f,1);
                    light.range=13.5f;
                    light.intensity=2.8f;
                }
                else if(floor==3 && light.name=="CryoWayfinding")
                    Wash(light,position,new Vector3(-18,1.9f,-23.9f),6.5f,7.5f,108);
                else if(floor==3 && light.name=="CeilingLight" && Mathf.Abs(position.x)==20f && position.z==-20f)
                    Wash(light,position,new Vector3(position.x,1.5f,-23.8f),5f,9f,110);
                else if(floor==4 && light.name=="ArchiveCabinetTask" && position.x>24f && position.z>-10f)
                    Wash(light,new Vector3(21.3f,position.y,-7.5f),new Vector3(25.78f,2.35f,-9),7f,8.5f,100);
                else if(floor==4 && light.name=="CeilingLight")
                {
                    // Existing fixture slots; no extra lights or shadow maps for hazards.
                    Transform subject = null;
                    if (position.x == -10f && position.z == 10f)
                        subject = securityProps.Find("F4_Biometric_0");
                    else if (position.x == 10f && position.z == 10f)
                        subject = securityProps.Find("F4_LaserGate_1");
                    else if (position.x == 0f && position.z == -10f)
                        subject = securityProps.Find("F4_LaserGate_2");
                    else if (position.x == 10f && position.z == 0f)
                        subject = securityProps.Find("F4_Biometric_1");
                    if (subject)
                        Wash(light, position, subject.position + Vector3.up * 1.1f, 11f, 11f, 62f);
                }
            }
        }

        static void Wash(Light light,Vector3 position,Vector3 target,float intensity,float range,float angle)
        {
            light.transform.SetPositionAndRotation(position,Quaternion.LookRotation(target-position));
            light.color=new Color(1,.96f,.9f);
            light.intensity=intensity;
            light.range=range;
            light.spotAngle=angle;
            light.innerSpotAngle=angle*.62f;
        }

        static readonly List<Bounds> diffusers=new();
        static void ReadActualDiffusers()
        {
            diffusers.Clear();
            foreach(var renderer in Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None))
            {
                var filter=renderer.GetComponent<MeshFilter>();if(!filter || !filter.sharedMesh)continue;
                var mesh=filter.sharedMesh;var materials=renderer.sharedMaterials;
                for(int slot=0;slot<Mathf.Min(materials.Length,mesh.subMeshCount);slot++)
                {
                    if(!materials[slot] || materials[slot].name!="Recessed linear diffuser")continue;
                    var local=mesh.GetSubMesh(slot).bounds;bool first=true;Bounds world=default;
                    for(int i=0;i<8;i++)
                    {
                        var p=renderer.transform.TransformPoint(new Vector3((i&1)==0?local.min.x:local.max.x,(i&2)==0?local.min.y:local.max.y,(i&4)==0?local.min.z:local.max.z));
                        if(first){world=new Bounds(p,Vector3.zero);first=false;}else world.Encapsulate(p);
                    }
                    if(world.size.y>.06f || Mathf.Max(world.size.x,world.size.z)<1f)
                        throw new InvalidOperationException("Imported diffuser submesh bounds are not a thin luminous strip: "+renderer.name+" "+world);
                    diffusers.Add(world);
                }
            }
            if(diffusers.Count==0)throw new InvalidOperationException("No actual ceiling diffuser submeshes found");
            Debug.Log("TASK_LIGHTING actualDiffusers="+diffusers.Count+" origins=80mm below imported luminous face; exposure unchanged");
        }
        static Vector3 DiffuserBelow(Vector3 target,float minimumHeight,float maximumHeight)
        {
            var candidates=diffusers.Where(b=>b.center.y>minimumHeight && b.center.y<maximumHeight)
                .OrderBy(b=>new Vector2(b.center.x-target.x,b.center.z-target.z).sqrMagnitude).ToArray();
            if(candidates.Length==0)throw new InvalidOperationException("No real fixture at required room height near "+target);
            var bounds=candidates[0];
            if(new Vector2(bounds.center.x-target.x,bounds.center.z-target.z).magnitude>4f)
                throw new InvalidOperationException("Task surface is more than 4m from a real fixture: "+target);
            return new Vector3(bounds.center.x,bounds.min.y-.08f,bounds.center.z);
        }
        static void Spot(Transform parent,string name,Vector3 position,Vector3 target,Color color,float intensity,float range,float angle,bool shadows)
        {
            var go=new GameObject(name);go.transform.SetParent(parent,false);
            go.transform.SetPositionAndRotation(position,Quaternion.LookRotation(target-position));
            var light=go.AddComponent<Light>();light.type=LightType.Spot;light.color=color;
            light.intensity=intensity;light.range=range;light.spotAngle=angle;light.innerSpotAngle=angle*.62f;
            light.shadows=shadows?LightShadows.Soft:LightShadows.None;light.shadowStrength=.6f;
            light.shadowBias=.035f;light.shadowNormalBias=.14f;light.shadowCustomResolution=512;
            var data = light.GetUniversalAdditionalLightData();
            if (!data)
                throw new InvalidOperationException($"Missing URP light data for {name}");
            data.usePipelineSettings = false;
            using (var serialized = new SerializedObject(data))
            {
                var tier = serialized.FindProperty("m_AdditionalLightsShadowResolutionTier");
                if (tier == null)
                    throw new InvalidOperationException($"Missing URP shadow resolution tier for {name}");
                tier.intValue = UniversalAdditionalLightData.AdditionalLightsShadowResolutionTierCustom;
                serialized.ApplyModifiedPropertiesWithoutUndo();
            }
        }
    }
}
#endif
