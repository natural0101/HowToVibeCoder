#if UNITY_EDITOR
using System;
using HowToVibeCoder.Core;
using UnityEditor;
using UnityEngine;

namespace HowToVibeCoder.Editor
{
    /// <summary>Permanent upper-floor lift shells matching CampaignLiftTransition exactly.</summary>
    public static class UpperLiftCabinBuilder
    {
        const string Models="Assets/Models/Environment/";
        const float PortalToCabinCenter = 4.5f;
        internal const float LandingLeafHeight = 1.264f;
        internal const float LandingLeafOffset = .105f;
        internal const float LandingLeafHalfSpacing = .603f;

        public static GameObject Attach(GameObject portal, bool brassPortal = false)
        {
            if(!portal)throw new ArgumentNullException(nameof(portal));
            var facade = portal.transform;
            // The transition cabin and its colliders are authored in metres with vertical walls.
            // Check the actual world axes: lossyScale alone cannot detect shear in a parent chain.
            const float axisToleranceSquared = .000001f;
            bool rigid = (facade.TransformVector(Vector3.right) - facade.right).sqrMagnitude <= axisToleranceSquared &&
                         (facade.TransformVector(Vector3.up) - facade.up).sqrMagnitude <= axisToleranceSquared &&
                         (facade.TransformVector(Vector3.forward) - facade.forward).sqrMagnitude <= axisToleranceSquared;
            bool upright = (facade.up - Vector3.up).sqrMagnitude <= axisToleranceSquared;
            if (!rigid || !upright)
                throw new InvalidOperationException($"Lift facade '{portal.name}' must be upright and unscaled in world space.");

            var root=new GameObject("elevator_upper_cabin");
            root.transform.SetParent(facade.parent, false);
            root.transform.localScale = facade.localScale;
            root.transform.localRotation = facade.localRotation * Quaternion.Euler(0, 180, 0);
            root.transform.position = facade.TransformPoint(Vector3.back * PortalToCabinCenter);
            var cabin=Model(root.transform,"elevator_cabin_interior",Vector3.zero);
            cabin.transform.localScale=new Vector3(1,1.24f,1);
            CampaignLiftTransition.FinishCabinHandrails(cabin.transform);
            Model(root.transform,"elevator_cabin_upper_shell",Vector3.zero);
            var brushedMetal = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/PBR_2026/PBR_BrushedMetal.mat");
            if (!brushedMetal) throw new InvalidOperationException("Missing brushed metal lift finish.");
            CampaignLiftTransition.FinishDoorwayReveal(facade, brushedMetal, PrefabUtility.RecordPrefabInstancePropertyModifications);
            if (brassPortal) AddBrassPortalLining(facade);
            foreach(int side in new[]{-1,1})
            {
                var front = Model(root.transform, "elevator_door_leaf",
                    new Vector3(side * LandingLeafHalfSpacing, LandingLeafHeight, -(PortalToCabinCenter + LandingLeafOffset)), 180);
                Box(front.transform,"ClosedLandingDoorCollider",Vector3.zero,new Vector3(1.204f,2.496f,.103f));
                var rear = Model(root.transform, "elevator_door_leaf",
                    new Vector3(side * LandingLeafHalfSpacing, LandingLeafHeight, PortalToCabinCenter));
                Box(rear.transform,"ClosedRearDoorCollider",Vector3.zero,new Vector3(1.204f,2.496f,.103f));
            }
            CampaignLiftTransition.FinishDoorwayReveal(root.transform, brushedMetal, PrefabUtility.RecordPrefabInstancePropertyModifications);
            Model(root.transform,"prop_elevator_cabin_panel",new Vector3(1.52f,1.38f,-4.166f));
            AddFloorIndicator(root.transform, portal);
            // Collision follows the authored shell; the public hallway and interaction stations stay clear.
            Box(root.transform,"CabinFloorCollider",new Vector3(0,.03f,-2.25f),new Vector3(8.56f,.16f,4.6f));
            Box(root.transform,"CabinLeftWallCollider",new Vector3(-4.31f,1.73f,-2.25f),new Vector3(.12f,3.46f,4.6f));
            Box(root.transform,"CabinRightWallCollider",new Vector3(4.31f,1.73f,-2.25f),new Vector3(.12f,3.46f,4.6f));
            Box(root.transform,"CabinRearWallCollider",new Vector3(0,1.73f,.08f),new Vector3(8.56f,3.46f,.12f));
            for(int i=0;i<3;i++)
            {
                var lightObject=new GameObject("CabinWarmLight");lightObject.transform.SetParent(root.transform,false);
                lightObject.transform.localPosition=new Vector3((i-1)*1.45f,2.35f,-2.8f);
                var light=lightObject.AddComponent<Light>();light.type=LightType.Point;
                light.color=i==1?new Color(1,.84f,.6f):new Color(.64f,.8f,1);
                light.intensity=2;light.range=5;light.shadows=LightShadows.None;
            }
            return root;
        }

        static void AddBrassPortalLining(Transform facade)
        {
            // Reuse the facade's textured brass: the sheet grain follows each jamb and turns at the head.
            var brassTrim = Array.Find(facade.GetComponentsInChildren<MeshRenderer>(true),
                part => part.name == "elevator_lobby_facade_aaa_brass");
            if (!brassTrim || !brassTrim.sharedMaterial)
                throw new InvalidOperationException("Missing CAD brass on " + facade.name);
            var mesh = Resources.GetBuiltinResource<Mesh>("Cube.fbx");
            var finish = brassTrim.sharedMaterial;

            const float jambFace = 1.189f, headFace = 2.509f, gauge = .012f;
            const float sill = .025f, back = .183f, front = .737f;
            float jambLength = headFace - sill;
            foreach (int side in new[] { -1, 1 })
            {
                Sheet(side < 0 ? "LeftBrassJamb" : "RightBrassJamb",
                    new Vector3(side * (jambFace + gauge / 2), sill + jambLength / 2, (back + front) / 2),
                    new Vector3(jambLength, gauge, front - back), side * 90f);
            }

            // Leave the existing recessed cove lens exposed across the soffit.
            HeadSheet("RearBrassSoffit", back, .532f);
            HeadSheet("FrontBrassSoffit", .628f, front);
            void HeadSheet(string name, float start, float end)
            {
                Sheet(name, new Vector3(0, headFace + gauge / 2, (start + end) / 2),
                    new Vector3(2 * (jambFace + gauge), gauge, end - start), 0);
            }
            void Sheet(string name, Vector3 center, Vector3 size, float roll)
            {
                var part = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
                part.transform.SetParent(facade, false);
                part.transform.localPosition = center;
                part.transform.localRotation = Quaternion.Euler(0, 0, roll);
                part.transform.localScale = size;
                part.GetComponent<MeshFilter>().sharedMesh = mesh;
                part.GetComponent<MeshRenderer>().sharedMaterial = finish;
            }
        }

        static void AddFloorIndicator(Transform cabin, GameObject portal)
        {
            // Builders select a floor-specific facade for both the arrival and departure portals.
            string model = portal.name;
            int suffix = model.LastIndexOf("_floor", StringComparison.Ordinal);
            if (suffix < 0 || !int.TryParse(model.Substring(suffix + 6), out int floor)) return;

            // The rear of the spacers meets the CAD header at z = -4.41, above the sliding leaves.
            OfficeSignageBuilder.StandoffPlate(cabin, "CabinFloorDisplay", floor.ToString("00"),
                cabin.TransformPoint(new Vector3(0, 2.66f, -4.378f)), cabin.rotation * Quaternion.Euler(0, 180, 0),
                .72f, .20f, new Color32(34, 42, 40, 255), new Color32(255, 212, 110, 255), .029f);
        }
        static GameObject Model(Transform parent,string name,Vector3 position,float yaw=0)
        {
            var prefab=AssetDatabase.LoadAssetAtPath<GameObject>(Models+name+".glb");
            if(!prefab)throw new InvalidOperationException("Lift CAD missing: "+name);
            var go=(GameObject)PrefabUtility.InstantiatePrefab(prefab,parent);
            go.name=name;go.transform.localPosition=position;go.transform.localRotation=Quaternion.Euler(0,yaw,0);
            foreach(var collider in go.GetComponentsInChildren<Collider>(true))collider.enabled=false;
            return go;
        }
        static void Box(Transform parent,string name,Vector3 center,Vector3 size)
        {
            var obj=new GameObject(name);obj.transform.SetParent(parent,false);
            var collider=obj.AddComponent<BoxCollider>();collider.center=center;collider.size=size;
        }
    }
}
#endif
