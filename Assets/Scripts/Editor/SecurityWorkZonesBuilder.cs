#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;
using HowToVibeCoder.Floor4;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Object=UnityEngine.Object;

namespace HowToVibeCoder.Editor
{
    /// <summary>Two authored working volumes, using existing CAD models. Existing scene objects remain untouched.</summary>
    public static class SecurityWorkZonesBuilder
    {
        const string Marker="SecurityWorkZones";
        sealed class Item {public string name,asset;public GameObject go;public Bounds bounds;public BoxCollider collider;}
        static readonly List<Item> items=new();
        static Transform root;
        static bool previewModels;
        static void Require(bool ok,string message){if(!ok)throw new InvalidOperationException(message);}
        static float[] V(Vector3 v)=>new[]{v.x,v.y,v.z};
        static Bounds BoundsOf(GameObject go)
        {
            var rs=go.GetComponentsInChildren<Renderer>(true).Where(r=>r.enabled).ToArray();Require(rs.Length>0,"No rendered CAD geometry: "+go.name);
            var b=rs[0].bounds;foreach(var r in rs.Skip(1))b.Encapsulate(r.bounds);return b;
        }
        static bool Penetrates(Bounds a,Bounds b)
        {
            var depth=Vector3.Min(a.max,b.max)-Vector3.Max(a.min,b.min);
            // Permit only assembly contact seams, not furniture intersections.
            return depth.x>.025f&&depth.y>.025f&&depth.z>.025f;
        }
        static Item Place(string name,string asset,Vector3 position,float yaw=0,bool alignBottom=false)
        {
            string path="Assets/Models/"+asset+".glb";
            var prefab=AssetDatabase.LoadAssetAtPath<GameObject>(path);Require(prefab,"Missing existing CAD: "+path);
            var go=PrefabUtility.InstantiatePrefab(prefab,root) as GameObject;
            Require(go,"Could not instantiate CAD: "+path);
            go.name=name;
            go.transform.SetPositionAndRotation(position,Quaternion.Euler(0,yaw,0));
            if(asset.Contains("/f4_acoustic_partition_"))
            {
                var original=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Models/Floor2_CAD/f2_oak_slat_panel.glb");
                Require(original,"Original acoustic finish source missing");
                var finishes=original.GetComponentsInChildren<Renderer>(true).SelectMany(r=>r.sharedMaterials).Where(m=>m).GroupBy(m=>m.name).ToDictionary(g=>g.Key,g=>g.First());
                foreach(var renderer in go.GetComponentsInChildren<Renderer>(true))
                {
                    renderer.sharedMaterials=renderer.sharedMaterials.Select(m=>{Require(m&&finishes.ContainsKey(m.name),"Unrecognized partition material");return finishes[m.name];}).ToArray();
                    PrefabUtility.RecordPrefabInstancePropertyModifications(renderer);
                }
            }
            if(alignBottom){var old=BoundsOf(go);go.transform.position+=Vector3.up*(position.y-old.min.y);}
            Require(go.GetComponentsInChildren<Collider>(true).Length==0,"CAD source unexpectedly has colliders: "+path);
            var b=BoundsOf(go);var c=go.AddComponent<BoxCollider>();bool first=true;Bounds local=default;
            for(int i=0;i<8;i++)
            {
                var p=go.transform.InverseTransformPoint(new Vector3((i&1)==0?b.min.x:b.max.x,(i&2)==0?b.min.y:b.max.y,(i&4)==0?b.min.z:b.max.z));
                if(first){local=new Bounds(p,Vector3.zero);first=false;}else local.Encapsulate(p);
            }
            c.center=local.center;c.size=local.size;
            var item=new Item{name=name,asset=path,go=go,bounds=b,collider=c};items.Add(item);return item;
        }
        static void DomeCamera(string name,Vector3 soffitFace)
        {
            // Match the fixed cameras without altering their live tally lenses.
            var finishes=AssetDatabase.LoadAllAssetsAtPath("Assets/Models/Floor4_CAD/f4_security_camera.glb").OfType<Material>().ToArray();
            var housing=new GameObject(name).transform;
            housing.SetParent(root,false);housing.position=soffitFace;

            void Part(string part,PrimitiveType shape,float y,Vector3 scale,string finish)
            {
                var material=Array.Find(finishes,m=>m && m.name==finish);
                Require(material,"Camera finish missing: "+finish);
                var go=GameObject.CreatePrimitive(shape);
                go.transform.SetParent(housing,false);
                Object.DestroyImmediate(go.GetComponent<Collider>());
                go.name=part;go.transform.localPosition=Vector3.up*y;go.transform.localScale=scale;
                go.GetComponent<MeshRenderer>().sharedMaterial=material;
            }
            Part("Mount",PrimitiveType.Cylinder,-.034f,new Vector3(.35f,.034f,.35f),"Ceramic security cladding");
            Part("Seal",PrimitiveType.Cylinder,-.075f,new Vector3(.31f,.007f,.31f),"Gunmetal anodized");
            Part("SmokedDome",PrimitiveType.Sphere,-.082f,new Vector3(.29f,.22f,.29f),"Optical smoke");
        }
        static void Checkpoint()
        {
            // Standing access-control desk. Its east face leaves over four metres to the corridor axis.
            var counter=Place("CheckpointCounter","Floor2_CAD/f2_credenza",new Vector3(-4.9f,0,14),90);
            float top=counter.bounds.max.y;
            var monitor=Place("CheckpointOperatorMonitor","Floor1_AAA/f1_monitor_38",new Vector3(-4.8f,top,14),270,true);
            var keyboard=Place("CheckpointKeyboard","Floor1_AAA/f1_keyboard_75",new Vector3(-5.06f,top,13.85f),270,true);
            var mouse=Place("CheckpointMouse","Floor1_AAA/f1_mouse",new Vector3(-5.06f,top,14.26f),270,true);
            var phone=Place("CheckpointDeskPhone","Floor1_AAA/f1_prop_desk_phone",new Vector3(-4.9f,top,14.86f),270,true);
            foreach(var device in new[]{monitor,keyboard,mouse,phone})
            {
                var b=device.bounds;
                Require(Mathf.Abs(b.min.y-top)<.002f,"Device not supported by counter: "+device.name);
                Require(b.min.x>=counter.bounds.min.x+.005f&&b.max.x<=counter.bounds.max.x-.005f&&b.min.z>=counter.bounds.min.z+.005f&&b.max.z<=counter.bounds.max.z-.005f,
                    "Device footprint overhangs countertop: "+device.name);
            }
            // Screen_38 face in this authored GLB faces local+Z (confirmed by the prior operator capture).
            Require(Vector3.Dot(monitor.go.transform.forward,Vector3.left)>.99f,"Screen does not face the west operator aisle");
            CheckpointDisplay(monitor.go);
            Require(keyboard.bounds.max.x<monitor.bounds.min.x-.02f&&mouse.bounds.max.x<monitor.bounds.min.x-.02f,"Input devices overlap monitor support");
            // Original wall is the structural back. The two existing oak panels define a compact niche.
            Place("CheckpointAcousticBackA","Floor2_CAD/f2_oak_slat_panel",new Vector3(-6.68f,0,13),90);
            Place("CheckpointAcousticBackB","Floor2_CAD/f2_oak_slat_panel",new Vector3(-6.68f,0,15),90);
            var roof=Place("CheckpointServiceCanopy","Floor4_CAD/f4_service_ceiling",new Vector3(-4.74f,3.26f,14));
            DomeCamera("CheckpointDomeCamera",roof.go.transform.position+new Vector3(1.38f,-.06f,1.48f));
            // CAD ceiling touches the top51mm of the two supporting panels; no arbitrary cubes/trim.
            var renderer=roof.go.GetComponentInChildren<MeshRenderer>();
            Require(renderer,"Canopy renderer missing");
            var filter=renderer.GetComponent<MeshFilter>();
            Require(filter&&filter.sharedMesh,"Canopy mesh missing");
            int slot=Array.FindIndex(renderer.sharedMaterials,m=>m&&m.name=="Recessed linear diffuser");Require(slot>=0,"Canopy diffuser missing");
            Require(slot<filter.sharedMesh.subMeshCount,"Canopy diffuser submesh missing");
            var bounds=filter.sharedMesh.GetSubMesh(slot).bounds;
            var source=renderer.transform.TransformPoint(new Vector3(bounds.center.x,bounds.min.y-.08f,bounds.center.z));
            var target=new Vector3(-4.9f,top,14);var delta=target-source;
            var lightGo=new GameObject("CheckpointDeskTask");lightGo.transform.SetParent(root,false);
            lightGo.transform.SetPositionAndRotation(source,Quaternion.LookRotation(delta,Vector3.up));
            var light=lightGo.AddComponent<Light>();light.type=LightType.Spot;light.intensity=16;light.range=4.2f;
            float pitch=Mathf.Asin(-delta.normalized.y)*Mathf.Rad2Deg;
            light.spotAngle=Mathf.Min(62,2*(pitch-3));light.innerSpotAngle=light.spotAngle*.6f;
            light.color=new Color(.94f,.97f,1);light.shadows=LightShadows.None;
        }
        static void Polygraph()
        {
            // Underside of the low service tile at (-14, 3.35, -6), beside its diffuser.
            DomeCamera("PolygraphDomeCamera",new Vector3(-14.4f,3.29f,-4.55f));
            // Backing is in front of the existing glass wall and behind existing storage.
            foreach(float x in new[]{-20.4f,-18.4f,-16.4f,-14.4f})
                Place("PolygraphAcousticBack_"+x,(previewModels?"ReviewCandidates/":"Floor4_CAD/")+"f4_acoustic_partition_230",new Vector3(x,0,-9.78f));
            // A single longitudinal privacy division forms two examination bays.
            // Both are entered from the existing north aisle; station and chair positions stay unchanged.
            // Stop60mm in front of existing storage: never cut through the credenza at x=-17.4.
            foreach(float z in new[]{-8.12f,-6.12f})
                Place("PolygraphPrivacyDivider_"+z,(previewModels?"ReviewCandidates/":"Floor4_CAD/")+"f4_acoustic_partition_220",new Vector3(-18.2f,0,z),90);

            // Prefab roots and imported mesh nodes can share a name; select only the placed desks.
            var props = root.gameObject.scene.GetRootGameObjects().Single(go => go.name == "Floor4_Props");
            var desks = props.transform.Cast<Transform>().Where(t => t.name == "f4_polygraph").ToArray();
            Require(desks.Length > 0, "Polygraph desks missing from security workroom");
            foreach (var desk in desks) PolygraphDisplay(desk.gameObject, desk.position.x < -18f);
        }

        static (MeshRenderer renderer, int slot, Bounds face) ScreenFace(GameObject prop, string materialName)
        {
            foreach (var renderer in prop.GetComponentsInChildren<MeshRenderer>(true))
            {
                int slot = Array.FindIndex(renderer.sharedMaterials, m => m && m.name == materialName);
                if (slot < 0) continue;
                var mesh = renderer.GetComponent<MeshFilter>().sharedMesh;
                return (renderer, slot, mesh.GetSubMesh(slot).bounds);
            }
            throw new InvalidOperationException("Screen finish missing on " + prop.name + ": " + materialName);
        }

        static RectTransform DisplayLayer(string name, Transform mesh, Vector3 localCenter, Vector3 normal,
            Vector2 size, Vector2 design)
        {
            // Native world-space UI batches the strokes. No texture assets, input targets or colliders.
            var canvas = new GameObject(name, typeof(RectTransform), typeof(Canvas)).GetComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            var layer = (RectTransform)canvas.transform;
            layer.SetParent(root, false);
            layer.SetPositionAndRotation(mesh.TransformPoint(localCenter),
                Quaternion.LookRotation(-mesh.TransformDirection(normal), mesh.up));
            layer.sizeDelta = design;
            layer.localScale = new Vector3(size.x / design.x, size.y / design.y, .001f);
            return layer;
        }

        static void Stroke(RectTransform layer, string name, Vector2 a, Vector2 b, float weight, Color ink)
        {
            var image = new GameObject(name, typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            image.raycastTarget = false;
            image.color = ink;
            var rect = image.rectTransform;
            rect.SetParent(layer, false);
            rect.anchoredPosition = (a + b) * .5f;
            var delta = b - a;
            rect.sizeDelta = new Vector2(delta.magnitude + weight * .25f, weight);
            rect.localRotation = Quaternion.Euler(0, 0, Mathf.Atan2(delta.y, delta.x) * Mathf.Rad2Deg);
        }

        static void CheckpointDisplay(GameObject monitor)
        {
            // Bind the existing localized access display to the curved OLED (not its bezel or stand).
            var (renderer, slot, face) = ScreenFace(monitor, "Screen_38");
            var reader = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Models/Floor4_CAD/f4_biometric_reader.glb");
            Require(reader, "Checkpoint biometric display missing");
            var source = ScreenFace(reader, "Biometric status");
            var finishes = renderer.sharedMaterials;
            finishes[slot] = source.renderer.sharedMaterials[source.slot];
            renderer.sharedMaterials = finishes;
            PrefabUtility.RecordPrefabInstancePropertyModifications(renderer);

            // Right pane of the reader feed. Approximate the CAD's shallow parabolic
            // curve at its tangent; 4 mm clears the sag across the 18 cm graphic.
            const float across = -.55f;
            float slope = 2f * face.size.z * across / face.extents.x;
            var normal = new Vector3(-slope, 0, 1).normalized;
            var center = new Vector3(face.center.x + across * face.extents.x, face.center.y,
                face.min.z + face.size.z * across * across) + normal * .004f;
            var layer = DisplayLayer("CheckpointPalmScan", renderer.transform, center, normal,
                new Vector2(.18f, .18f), new Vector2(100, 100));
            var ink = new Color32(92, 207, 183, 255);
            Vector2[] hand = {
                new(-18,-35), new(-25,-15), new(-37,1), new(-35,6), new(-30,7), new(-18,-4),
                new(-18,24), new(-14,28), new(-10,25), new(-9,6), new(-8,34), new(-4,37),
                new(0,34), new(1,8), new(3,30), new(7,33), new(11,30), new(11,6),
                new(14,22), new(18,24), new(21,21), new(20,-9), new(14,-34), new(-18,-35)
            };
            for (int i = 1; i < hand.Length; i++)
                Stroke(layer, "PalmContour", hand[i - 1], hand[i], 1.8f, ink);
            Stroke(layer, "ScanLine", new Vector2(-43,-3), new Vector2(38,-3), 1.1f, new Color32(191,232,223,230));
        }

        static void PolygraphDisplay(GameObject desk, bool westBay)
        {
            var (renderer, _, face) = ScreenFace(desk, "LCD polygraph.png");
            var layer = DisplayLayer("PolygraphSampleCalipers", renderer.transform,
                new Vector3(face.center.x, face.center.y, face.max.z + .0015f), Vector3.forward,
                new Vector2(face.size.x,face.size.y), new Vector2(700,400));
            // Align calipers with consecutive pulse notches in the existing three-language trace.
            float start = westBay ? -146f : 24f;
            float end = start + 85f;
            var axis = new Color32(106,161,169,255);
            var sample = new Color32(238,188,112,255);
            Stroke(layer, "SampleTimebase", new Vector2(-317,-141), new Vector2(313,-141), 1.8f, axis);
            for (int i = 0; i <= 20; i++)
            {
                float x = -317f + i * 31.5f;
                Stroke(layer, "TimeDivision", new Vector2(x,-141), new Vector2(x,i % 5 == 0 ? -155 : -147), 1.5f, axis);
            }
            foreach (float x in new[] {start,end})
            {
                Stroke(layer, "SampleCursor", new Vector2(x,89), new Vector2(x,-130), 1.3f, new Color32(188,202,199,154));
                Stroke(layer, "CaliperEnd", new Vector2(x,-132), new Vector2(x,-122), 2f, sample);
            }
            Stroke(layer, "PulseInterval", new Vector2(start,-129), new Vector2(end,-129), 2.5f, sample);
        }
        static void ValidateNewGeometry(Collider[] old,Floor4Station[] stations)
        {
            foreach(var item in items)
            {
                var b=item.bounds;
                foreach(var c in old)
                    if(c&&c.enabled&&!c.isTrigger&&c.gameObject.activeInHierarchy&&Penetrates(b,c.bounds))
                        throw new InvalidOperationException(item.name+" overlaps existing solid "+c.name+" new="+b+" old="+c.bounds);
                foreach(var other in items)
                {
                    if(ReferenceEquals(item,other)||!Penetrates(b,other.bounds))continue;
                    bool roofJoint=(item.name=="CheckpointServiceCanopy"&&other.name.StartsWith("CheckpointAcousticBack",StringComparison.Ordinal)) ||
                                   (other.name=="CheckpointServiceCanopy"&&item.name.StartsWith("CheckpointAcousticBack",StringComparison.Ordinal));
                    Require(roofJoint,item.name+" overlaps new solid "+other.name);
                }
                // Boss footprint including side doors, stairs and rear escape remains completely free of additions.
                Require(!Penetrates(b,new Bounds(new Vector3(0,3,-14),new Vector3(26.4f,6,21))),"New geometry enters arena/side-gate envelope: "+item.name);
                // Preserve the main player corridor, with player-height clearance, not just an empty centreline.
                Require(!Penetrates(b,new Bounds(new Vector3(0,1.15f,8.5f),new Vector3(6,2.3f,24))),"New geometry enters central player corridor: "+item.name);
                foreach(var station in stations)
                {
                    var p=station.transform.position;
                    if(b.min.y>=p.y+2.3f||b.max.y<=p.y+.1f)continue;
                    float dx=Mathf.Max(b.min.x-p.x,0,p.x-b.max.x),dz=Mathf.Max(b.min.z-p.z,0,p.z-b.max.z);
                    Require(dx*dx+dz*dz>=1.35f*1.35f,"New geometry enters station approach: "+item.name+" / "+station.name);
                }
            }
        }
        static void SweptRoute(string name,Vector3 start,Vector3 end,float radius)
        {
            Vector3 delta=end-start;
            foreach(var item in items)
            {
                if(item.bounds.min.y>=2.3f || item.bounds.max.y<=0f)continue;
                var expanded=item.bounds;expanded.Expand(new Vector3(radius*2,0,radius*2));
                // Check the whole player's clearance, not just solids that cross the route at eye level.
                var origin=new Vector3(start.x,expanded.center.y,start.z);
                var ray=new Ray(origin,delta.normalized);
                Require(!expanded.Contains(origin)&&!(expanded.IntersectRay(ray,out float distance)&&distance<=delta.magnitude),"New collider blocks swept route "+name+": "+item.name);
            }
        }
        static int ValidateRoutesAndRays(Floor4Station[] stations)
        {
            SweptRoute("Central security corridor",new Vector3(0,1,20),new Vector3(0,1,-3),1.25f);
            SweptRoute("West biometric approach",new Vector3(0,1,10),new Vector3(-13,1,10),.55f);
            SweptRoute("Briefing approach",new Vector3(-13,1,10),new Vector3(-13,1,13.2f),.55f);
            SweptRoute("Polygraph east entrance",new Vector3(-14.6f,1,-4),new Vector3(-14.6f,1,-7),.55f);
            SweptRoute("Examination north aisle",new Vector3(-14.6f,1,-4),new Vector3(-22.8f,1,-4),.55f);
            SweptRoute("Audit approach",new Vector3(-22.8f,1,-3.3f),new Vector3(-22.8f,1,-4.8f),.55f);
            SweptRoute("West examination bay",new Vector3(-20,1,-4),new Vector3(-20,1,-5),.55f);
            // Explicit preserved employee service route behind the new standing desk.
            SweptRoute("Checkpoint staff access",new Vector3(-5.95f,1,11.3f),new Vector3(-5.95f,1,14),.45f);
            int checks=0;
            foreach(var station in stations)
            {
                var target=station.transform.position+Vector3.up*1.05f;
                foreach(var direction in new[]{Vector3.forward,Vector3.back,Vector3.left,Vector3.right})
                {
                    var origin=station.transform.position+direction*1.3f+Vector3.up*1.66f;
                    var delta=target-origin;var ray=new Ray(origin,delta.normalized);
                    foreach(var item in items)Require(!item.collider.Raycast(ray,out var hit,delta.magnitude),"New collider blocks interaction ray: "+station.name+" / "+item.name);
                    checks++;
                }
            }
            return checks;
        }
        public static object Build(bool preview=false)
        {
            var scene=SceneManager.GetActiveScene();
            Require(scene.name=="Floor4_Security","Only saved F4 scene supported");
            var architecture=scene.GetRootGameObjects().SingleOrDefault(go=>go.name=="Floor4_Architecture");
            Require(architecture,"F4 architecture missing");
            return BuildForScene(architecture.transform,preview);
        }
        internal static object BuildForScene(Transform architecture,bool preview=false)
        {
            Require(!Application.isPlaying,"Build work zones in Edit before Play");
            Require(architecture&&!architecture.parent&&architecture.name=="Floor4_Architecture","Expected F4 architecture root");
            var scene=architecture.gameObject.scene;
            Require(scene==SceneManager.GetActiveScene() && (string.IsNullOrEmpty(scene.path) || scene.name=="Floor4_Security"),"Expected active F4 scene");
            Require(!architecture.Find(Marker),"Work zones already present");
            Physics.SyncTransforms();items.Clear();previewModels=preview;
            var old=Object.FindObjectsByType<Collider>(FindObjectsInactive.Include,FindObjectsSortMode.None).Where(c=>c.gameObject.scene==scene).ToArray();
            var states=old.ToDictionary(c=>c,c=>EditorJsonUtility.ToJson(c));
            var transforms=Object.FindObjectsByType<Transform>(FindObjectsInactive.Include,FindObjectsSortMode.None).Where(t=>t.gameObject.scene==scene).ToDictionary(t=>t,t=>t.localToWorldMatrix);
            var stations=Object.FindObjectsByType<Floor4Station>(FindObjectsInactive.Include,FindObjectsSortMode.None).Where(s=>s.gameObject.scene==scene).ToArray();
            int ShadowCount()=>Object.FindObjectsByType<Light>(FindObjectsSortMode.None).Count(l=>l.gameObject.scene==scene && l.shadows!=LightShadows.None);
            int shadowBefore=ShadowCount();
            root=new GameObject(Marker).transform;root.SetParent(architecture,false);
            try
            {
                Checkpoint();Polygraph();Physics.SyncTransforms();ValidateNewGeometry(old,stations);
                int rays=ValidateRoutesAndRays(stations);
                foreach(var pair in states)Require(pair.Key&&EditorJsonUtility.ToJson(pair.Key)==pair.Value,"Existing collider changed: "+pair.Key);
                foreach(var pair in transforms)Require(pair.Key&&pair.Key.localToWorldMatrix==pair.Value,"Existing transform changed: "+pair.Key);
                Require(ShadowCount()==shadowBefore,"Shadow budget changed");
                foreach(var t in root.GetComponentsInChildren<Transform>(true))
                {
                    EditorUtility.SetDirty(t);EditorUtility.SetDirty(t.gameObject);
                    PrefabUtility.RecordPrefabInstancePropertyModifications(t);PrefabUtility.RecordPrefabInstancePropertyModifications(t.gameObject);
                }
                EditorSceneManager.MarkSceneDirty(scene);
                return new{status="PLACEMENT_CHECKED_REQUIRES_FRESH_ROOT_VISUALS",newColliderCount=items.Count,existingCollidersPreserved=states.Count,existingTransformsPreserved=transforms.Count,
                    sweptRoutes=8,interactionRays=rays,newRealtimeShadowMaps=0,items=items.Select(i=>new{i.name,i.asset,min=V(i.bounds.min),max=V(i.bounds.max)}).ToArray(),
                    scope="Standing checkpoint and two examination bays; no characters, station transforms, route geometry or arena changes; scene not saved"};
            }
            catch{if(root)Object.DestroyImmediate(root.gameObject);Physics.SyncTransforms();throw;}
        }
    }
}
#endif
