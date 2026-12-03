#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using HowToVibeCoder.Floor2;
using HowToVibeCoder.Floor3;
using HowToVibeCoder.Floor4;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace HowToVibeCoder.Editor
{
    /// <summary>Authored furniture groups using existing CAD. Never moves or edits an existing station/collider.</summary>
    public static class DepartmentEnvironmentFitoutBuilder
    {
        const string Models="Assets/Models/";
        static Transform root;
        static readonly List<(GameObject go, Bounds bounds)> solids=new();
        static Collider[] originalColliders;
        static Vector3[] stations;
        [Serializable] public sealed class Item { public string asset, hierarchy; public Vector3 position, size; public bool collision; }
        [Serializable] public sealed class Report { public int floor; public string status; public List<Item> items=new(); public List<string> failures=new(); }
        static Report report;

        public static void Build(int floor,Transform parent)
        {
            if(Application.isPlaying)throw new InvalidOperationException("Fitout generation must run outside Play Mode");
            Physics.SyncTransforms();
            root=new GameObject("DepartmentFunctionalFitout").transform;root.SetParent(parent,false);
            solids.Clear();report=new Report { floor=floor,status="BUILDING" };
            originalColliders=Object.FindObjectsByType<Collider>(FindObjectsInactive.Include,FindObjectsSortMode.None);
            var snapshots=originalColliders.ToDictionary(c=>c,c=>(c.enabled,c.isTrigger,c.bounds,c.transform.localToWorldMatrix));
            stations=Object.FindObjectsByType<Floor2InteractableStation>(FindObjectsInactive.Include,FindObjectsSortMode.None).Select(s=>s.transform.position)
                .Concat(Object.FindObjectsByType<Floor3Station>(FindObjectsInactive.Include,FindObjectsSortMode.None).Select(s=>s.transform.position))
                .Concat(Object.FindObjectsByType<Floor4Station>(FindObjectsInactive.Include,FindObjectsSortMode.None).Select(s=>s.transform.position)).ToArray();
            if(floor==2)Floor2();else if(floor==3)Floor3();else if(floor==4)Floor4();else throw new ArgumentOutOfRangeException(nameof(floor));
            foreach(var pair in snapshots)
            {
                var c=pair.Key;var s=pair.Value;
                if(!c || c.enabled!=s.enabled || c.isTrigger!=s.isTrigger || c.bounds!=s.bounds || c.transform.localToWorldMatrix!=s.localToWorldMatrix)
                    report.failures.Add("Existing collider was changed: "+(c?c.name:"destroyed"));
            }
            report.status=report.failures.Count==0?"PASS_PLACEMENT_CONSTRAINTS":"FAIL";
            Directory.CreateDirectory("Logs/environment-density");
            File.WriteAllText("Logs/environment-density/floor"+floor+".json",JsonUtility.ToJson(report,true));
            if(report.failures.Count>0)throw new InvalidOperationException("Functional fitout overlaps reserved geometry/approaches. See Logs/environment-density/floor"+floor+".json: "+report.failures[0]);
        }

        static Bounds BoundsOf(GameObject go)
        {
            var renderers=go.GetComponentsInChildren<Renderer>(true).Where(r=>r.enabled).ToArray();
            if(renderers.Length==0)throw new InvalidOperationException("No rendered geometry: "+go.name);
            var b=renderers[0].bounds;foreach(var r in renderers.Skip(1))b.Encapsulate(r.bounds);return b;
        }
        static bool Overlap(Bounds a,Bounds b)
        {
            var low=Vector3.Max(a.min,b.min);var high=Vector3.Min(a.max,b.max);var extent=high-low;
            return extent.x>.065f && extent.y>.065f && extent.z>.065f;
        }
        static GameObject Place(string asset,Vector3 position,float yaw=0,bool collision=true,float height=0)
        {
            var prefab=AssetDatabase.LoadAssetAtPath<GameObject>(Models+asset+".glb");
            if(!prefab)throw new FileNotFoundException(Models+asset+".glb");
            var go=(GameObject)PrefabUtility.InstantiatePrefab(prefab);go.transform.SetParent(root,false);
            go.transform.SetPositionAndRotation(position,Quaternion.Euler(0,yaw,0));
            if(height>0)
            {
                var initial=BoundsOf(go);go.transform.localScale*=height/initial.size.y;
                var scaled=BoundsOf(go);go.transform.position+=new Vector3(position.x-scaled.center.x,position.y-scaled.min.y,position.z-scaled.center.z);
            }
            var b=BoundsOf(go);
            report.items.Add(new Item { asset=asset,hierarchy=go.name,position=go.transform.position,size=b.size,collision=collision });
            if(collision)
            {
                foreach(var c in originalColliders)
                    if(c && c.enabled && !c.isTrigger && c.gameObject.activeInHierarchy && Overlap(b,c.bounds))
                        report.failures.Add(go.name+" overlaps existing solid "+c.name);
                foreach(var previous in solids)if(Overlap(b,previous.bounds))report.failures.Add(go.name+" overlaps new solid "+previous.go.name);
                foreach(var p in stations)
                {
                    float dx=Mathf.Max(b.min.x-p.x,0,p.x-b.max.x),dz=Mathf.Max(b.min.z-p.z,0,p.z-b.max.z);
                    if(dx*dx+dz*dz<1.10f*1.10f && b.min.y<p.y+1.8f && b.max.y>p.y+.15f)
                        report.failures.Add(go.name+" intrudes into 1.10m station approach at "+p);
                }
                var collider=go.AddComponent<BoxCollider>();
                // Authored items have yaw 0/90/180/270; transform all eight corners to local space.
                bool first=true;Bounds local=default;
                for(int i=0;i<8;i++)
                {
                    var corner=new Vector3((i&1)==0?b.min.x:b.max.x,(i&2)==0?b.min.y:b.max.y,(i&4)==0?b.min.z:b.max.z);
                    var p=go.transform.InverseTransformPoint(corner);if(first){local=new Bounds(p,Vector3.zero);first=false;}else local.Encapsulate(p);
                }
                collider.center=local.center;collider.size=local.size;solids.Add((go,b));
            }
            return go;
        }
        static void Paperwork(Vector3 table,float yaw=0)
        {
            Place("Floor1_AAA/Arch_Detail/intake_folders",table,yaw,false);
        }
        static void Floor2()
        {
            // Four waiting benches leave a continuous six-metre central hall; all doors stay clear.
            foreach(int side in new[]{-1,1})foreach(float z in new[]{14f,4.6f})
                Place("Floor2_CAD/f2_lounge_sofa",new Vector3(side*3.43f,0,z),side<0?90:270);
            Place("Floor2_CAD/f2_lounge_sofa",new Vector3(-5.05f,0,13),270);
            Place("Floor2_CAD/f2_low_table",new Vector3(-6.55f,0,13),90);
            Paperwork(new Vector3(-6.55f,.435f,13),90);
            // Low storage and shelving give the reception and lounge walls a working purpose.
            foreach(float x in new[]{-13f,-10.4f,10.4f,13f})
            {
                float z=x<0?4.48f:2.48f;
                Place("Floor2_CAD/f2_credenza",new Vector3(x,0,z));
                Place("Floor2_CAD/f2_matcha_shelf",new Vector3(x,1.10f,z-.16f),0,false);
                Paperwork(new Vector3(x-.65f,1.025f,z+.08f));
            }
            Place("Environment/prop_xerox_printer",new Vector3(-14.65f,0,5.9f),90,true,1.05f);
            Place("Floor1_AAA/Arch_Detail/f1_cad_desk_lamp",new Vector3(13.65f,1.025f,2.50f),0,false);
        }
        static void Floor3()
        {
            // Paired trading desks: backs face one another, chairs open onto the existing cross aisles.
            foreach(float x in new[]{-20f,-15f,-10f})foreach(float z in new[]{11.4f,5.4f,-.6f})
            {
                // Keep 1.40 m from the upgrade-terminal approach; shift this entire desk group together.
                float deskX=x==-20f && z<0f ? -19.2f : x;
                Place("Floor3_CAD/f3_trading_terminal_"+(z>6?1:0),new Vector3(deskX,0,z),180);
                Place("Floor1_AAA/f1_ergo_chair",new Vector3(deskX,0,z-1.10f),0,true,.98f);
                Place("Floor1_AAA/f1_pc_tower",new Vector3(deskX+1.02f,0,z),180,false,.53f);
                Paperwork(new Vector3(deskX-.65f,.865f,z-.20f),180);
            }
            // CAD acoustic wall lining gives the trading perimeter a readable human-scale lower band.
            foreach(float z in new[]{17f,15f,9f,7f,1f,-1f})
                Place("Floor2_CAD/f2_oak_slat_panel",new Vector3(-25.80f,0,z),90,false);
            // A real service edge against the west wall; no new obstacle in fuse/upgrade routes.
            Place("Environment/prop_xerox_printer",new Vector3(-24.6f,0,17.4f),90,true,1.1f);
            Place("Environment/prop_server_cart",new Vector3(-24.4f,0,12.5f),90,true,1.05f);
            Place("Floor4_CAD/f4_archive_cabinet",new Vector3(-24.6f,0,8),90);
            Place("Floor4_CAD/f4_archive_cabinet",new Vector3(-24.6f,0,6.8f),90);
        }
        static void Floor4()
        {
            // Acoustic lining belongs to the examination suite; leave the archive lighting/materials intact.
            foreach(float z in new[]{-10f,-8f,-6f,-4f})
                Place("Floor2_CAD/f2_oak_slat_panel",new Vector3(-25.80f,0,z),90,false);
            // Polygraph storage is behind the examination desks, clear of the audit console and reader.
            foreach(float x in new[]{-20f,-17.4f})
            {
                Place("Floor2_CAD/f2_credenza",new Vector3(x,0,-9.45f));
                Paperwork(new Vector3(x-.55f,1.025f,-9.4f));
            }
            Place("Floor4_CAD/f4_archive_cabinet",new Vector3(-24.75f,0,-8),90);
            Place("Floor4_CAD/f4_archive_cabinet",new Vector3(-24.75f,0,-9.2f),90);
            Place("Environment/prop_server_cart",new Vector3(-24.6f,0,-12.1f),90,true,1.05f);
            // Existing archive cabinets stay in place; adjacent cabinets form four compact banks.
            foreach(float x in new[]{15f,18f,21f,24f})foreach(float z in new[]{-9f,-17.5f})
                Place("Floor4_CAD/f4_archive_cabinet",new Vector3(x+1.08f,0,z));
            foreach(float x in new[]{17f,21f})
            {
                Place("Floor2_CAD/f2_credenza",new Vector3(x,0,-21.5f));
                Paperwork(new Vector3(x,1.025f,-21.4f));
            }
            Place("Environment/prop_xerox_printer",new Vector3(25.0f,0,-13),270,true,1.05f);
            Place("Environment/prop_server_cart",new Vector3(14.4f,0,-13),0,true,1.05f);
        }

        public static void BuildCeiling(int floor,Transform parent)
        {
            string asset="Floor"+floor+"_CAD/f"+floor+"_service_ceiling";
            for(int x=-24;x<=24;x+=4)for(int z=-22;z<=22;z+=4)
            {
                bool lamp=floor==3?
                    ((x==-20 || x==-12) && (z==14 || z==6 || z==-2)) || (x==0 && (z==18 || z==10 || z==2 || z==-6 || z==-14 || z==-22)) || ((x==12 || x==20) && (z==10 || z==2 || z==-6)) || ((Mathf.Abs(x)==12 || Mathf.Abs(x)==20) && z==-18):
                    (x==0 && (z==18 || z==10 || z==2 || z==-6 || z==-14 || z==-22)) || (Mathf.Abs(x)==16 && (z==18 || z==10 || z==2));
                CeilingTile(asset,parent,new Vector3(x,floor==3?4.8f:7.2f,z),lamp);
            }
            if(floor!=4)return;
            // Human-scale ceilings only over ground-floor workrooms; stairs, arena and galleries remain open.
            foreach(float x in new[]{-22f,-18f,-14f})foreach(float z in new[]{-10f,-6f})
                CeilingTile(asset,parent,new Vector3(x,3.35f,z),z==-6);
            foreach(float x in new[]{16f,20f,24f})foreach(float z in new[]{-8f,-12f,-16f})
                CeilingTile(asset,parent,new Vector3(x,3.45f,z),true);
        }
        static Material TradingSoffit(Material source,bool security=false)
        {
            const string folder="Assets/Materials/UpperFloors";
            string path=folder+(security?"/SecurityAcousticSoffit.asset":"/TradingAcousticSoffit.asset");
            if(!AssetDatabase.IsValidFolder(folder))AssetDatabase.CreateFolder("Assets/Materials","UpperFloors");
            var material=AssetDatabase.LoadAssetAtPath<Material>(path);
            if(!material){material=new Material(source){name=security?"Security acoustic grey":"Trading acoustic graphite"};AssetDatabase.CreateAsset(material,path);}
            string property=material.HasProperty("baseColorFactor")?"baseColorFactor":material.HasProperty("_BaseColor")?"_BaseColor":null;
            if(property==null)throw new InvalidOperationException("Soffit shader has no verified base-color property");
            // glTF PBR input is linear. Existing graphite is only .024/.031/.036 linear.
            material.SetColor(property,(security?new Color(.25f,.28f,.30f,1):new Color(.22f,.25f,.28f,1)).gamma);
            EditorUtility.SetDirty(material);return material;
        }
        static void CeilingTile(string asset,Transform parent,Vector3 position,bool lamp)
        {
            var prefab=AssetDatabase.LoadAssetAtPath<GameObject>(Models+asset+".glb");if(!prefab)throw new FileNotFoundException(asset);
            // These CADs are merged meshes: hiding by Blender object names would do nothing.
            // Plain spans reuse the existing plain slab with the actual service-soffit material.
            Material soffit=null;
            if(!lamp)
            {
                soffit=prefab.GetComponentsInChildren<Renderer>(true).SelectMany(r=>r.sharedMaterials)
                    .FirstOrDefault(m=>m && (m.name=="Matte graphite soffit" || m.name=="Matte security soffit"));
                if(!soffit)throw new InvalidOperationException("Actual imported soffit material missing: "+asset);
                prefab=AssetDatabase.LoadAssetAtPath<GameObject>(Models+"Floor2_CAD/f2_ceiling_plain.glb");
                if(!prefab)throw new FileNotFoundException("f2_ceiling_plain");
            }
            var go=(GameObject)PrefabUtility.InstantiatePrefab(prefab);go.transform.SetParent(parent,false);go.transform.position=position;
            if(asset.StartsWith("Floor3_",StringComparison.Ordinal) || asset.StartsWith("Floor4_",StringComparison.Ordinal))
            {
                // Separate grey acoustic spans from dark metal fixture recesses without adding lamps.
                var source=soffit ? soffit : go.GetComponentsInChildren<Renderer>(true).SelectMany(r=>r.sharedMaterials)
                    .First(m=>m && (m.name=="Matte graphite soffit" || m.name=="Matte security soffit"));
                var graphite=TradingSoffit(source,asset.StartsWith("Floor4_",StringComparison.Ordinal));
                foreach(var renderer in go.GetComponentsInChildren<Renderer>(true))
                    renderer.sharedMaterials=renderer.sharedMaterials.Select(m=>m && (m.name=="Matte graphite soffit" || m.name=="Matte security soffit") ? graphite : m).ToArray();
                if(!lamp){soffit=graphite;if(asset.StartsWith("Floor3_",StringComparison.Ordinal))go.transform.position+=Vector3.down*.075f;}
            }
            if(!lamp)
            {
                go.transform.localScale=new Vector3(2,1,2);
                foreach(var r in go.GetComponentsInChildren<Renderer>(true))r.sharedMaterials=r.sharedMaterials.Select(m=>soffit).ToArray();
            }
        }
    }
}
#endif
