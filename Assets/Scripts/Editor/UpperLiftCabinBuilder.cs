#if UNITY_EDITOR
using System;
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

        public static GameObject Attach(GameObject portal)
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
            Model(root.transform,"elevator_cabin_upper_shell",Vector3.zero);
            foreach(int side in new[]{-1,1})
            {
                var front = Model(root.transform, "elevator_door_leaf",
                    new Vector3(side * LandingLeafHalfSpacing, LandingLeafHeight, -(PortalToCabinCenter + LandingLeafOffset)), 180);
                Box(front.transform,"ClosedLandingDoorCollider",Vector3.zero,new Vector3(1.204f,2.496f,.103f));
                var rear = Model(root.transform, "elevator_door_leaf",
                    new Vector3(side * LandingLeafHalfSpacing, LandingLeafHeight, PortalToCabinCenter));
                Box(rear.transform,"ClosedRearDoorCollider",Vector3.zero,new Vector3(1.204f,2.496f,.103f));
            }
            Model(root.transform,"prop_elevator_cabin_panel",new Vector3(1.52f,1.38f,-4.166f));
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
