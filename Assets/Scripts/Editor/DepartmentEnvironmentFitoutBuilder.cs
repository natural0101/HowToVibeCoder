#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using HowToVibeCoder.EnvironmentFX;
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
        const string Deskware="Floor1_AAA/Arch_Detail/";
        static Transform root;
        static readonly List<(GameObject go, Bounds bounds)> solids=new();
        static readonly List<Mesh> generatedMeshes=new();
        static Collider[] originalColliders;
        static Vector3[] stations;
        [Serializable] public sealed class Item { public string asset, hierarchy; public Vector3 position, size; public bool collision; }
        [Serializable] public sealed class Report { public int floor; public string status; public List<Item> items=new(); public List<string> failures=new(); }
        static Report report;

        public static void Build(int floor,Transform parent)
        {
            RequireEditorParent(parent);
            if(floor<2 || floor>4)throw new ArgumentOutOfRangeException(nameof(floor));
            if(parent.Find("DepartmentFunctionalFitout"))throw new InvalidOperationException("Functional fitout already exists under "+parent.name);
            Physics.SyncTransforms();
            var scene=parent.gameObject.scene;
            originalColliders=Object.FindObjectsByType<Collider>(FindObjectsInactive.Include,FindObjectsSortMode.None)
                .Where(c=>c.gameObject.scene==scene).ToArray();
            var snapshots=originalColliders.ToDictionary(c=>c,c=>(c.enabled,c.isTrigger,c.bounds,c.transform.localToWorldMatrix));
            stations=Object.FindObjectsByType<Floor2InteractableStation>(FindObjectsInactive.Include,FindObjectsSortMode.None).Select(s=>s.transform)
                .Concat(Object.FindObjectsByType<Floor3Station>(FindObjectsInactive.Include,FindObjectsSortMode.None).Select(s=>s.transform))
                .Concat(Object.FindObjectsByType<Floor4Station>(FindObjectsInactive.Include,FindObjectsSortMode.None).Select(s=>s.transform))
                .Where(t=>t.gameObject.scene==scene).Select(t=>t.position).ToArray();
            string reportPath="Logs/environment-density/floor"+floor+".json";
            Directory.CreateDirectory("Logs/environment-density");
            solids.Clear();report=new Report { floor=floor,status="BUILDING" };
            root=new GameObject("DepartmentFunctionalFitout").transform;
            var rackPanels=new List<GameObject>();
            try
            {
                root.SetParent(parent,false);
                if(floor==2)Floor2();else if(floor==3)Floor3(rackPanels);else Floor4();
                DepartmentArenaBuilder.BuildPerimeterMarkings(floor, root);
                BreakawayPillars(floor);
                foreach(var pair in snapshots)
                {
                    var c=pair.Key;var s=pair.Value;
                    if(!c || c.enabled!=s.enabled || c.isTrigger!=s.isTrigger || c.bounds!=s.bounds || c.transform.localToWorldMatrix!=s.localToWorldMatrix)
                        report.failures.Add("Existing collider was changed: "+(c?c.name:"destroyed"));
                }
                if(report.failures.Count>0)throw new InvalidOperationException("Functional fitout placement failed: "+report.failures[0]);
                report.status="PASS_PLACEMENT_CONSTRAINTS";
                File.WriteAllText(reportPath,JsonUtility.ToJson(report,true));
            }
            catch(Exception error)
            {
                foreach(var panel in rackPanels)Object.DestroyImmediate(panel);
                Object.DestroyImmediate(root.gameObject);
                foreach(var mesh in generatedMeshes)Object.DestroyImmediate(mesh);
                report.status="FAIL";
                if(report.failures.Count==0)report.failures.Add(error.Message);
                File.WriteAllText(reportPath,JsonUtility.ToJson(report,true));
                throw;
            }
            finally
            {
                solids.Clear();generatedMeshes.Clear();originalColliders=null;stations=null;root=null;report=null;
            }
        }

        static void RequireEditorParent(Transform parent)
        {
            if(Application.isPlaying)throw new InvalidOperationException("Fitout generation must run outside Play Mode");
            if(!parent)throw new ArgumentNullException(nameof(parent));
            if(!parent.gameObject.scene.IsValid() || !parent.gameObject.scene.isLoaded)
                throw new ArgumentException("Fitout parent must belong to a loaded scene",nameof(parent));
        }

        static GameObject LoadModel(string asset)
        {
            string path=Models+asset+".glb";
            var prefab=AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if(!prefab)throw new FileNotFoundException("Required fitout model missing or not imported",path);
            DepartmentWallMaterialBuilder.RequireAuthoredMesh(prefab,path,true);
            return prefab;
        }

        static GameObject InstantiateModel(GameObject prefab,Transform parent)
        {
            var instance=PrefabUtility.InstantiatePrefab(prefab,parent) as GameObject;
            if(!instance)throw new InvalidOperationException("Could not instantiate fitout model: "+prefab.name);
            return instance;
        }

        static Bounds BoundsOf(GameObject go)
        {
            var renderers=go.GetComponentsInChildren<Renderer>(true).Where(r=>r.enabled).ToArray();
            if(renderers.Length==0)throw new InvalidOperationException("No rendered geometry: "+go.name);
            var b=renderers[0].bounds;foreach(var r in renderers.Skip(1))b.Encapsulate(r.bounds);
            var size=b.size;
            if(!(size.x>0 && size.y>0 && size.z>0) || float.IsInfinity(size.sqrMagnitude) ||
                float.IsNaN(b.center.sqrMagnitude) || float.IsInfinity(b.center.sqrMagnitude))
                throw new InvalidOperationException("Invalid placement bounds: "+go.name);
            return b;
        }
        static bool Overlap(Bounds a,Bounds b)
        {
            var low=Vector3.Max(a.min,b.min);var high=Vector3.Min(a.max,b.max);var extent=high-low;
            return extent.x>.065f && extent.y>.065f && extent.z>.065f;
        }
        static GameObject Place(string asset,Vector3 position,float yaw=0,bool collision=true,float height=0)
        {
            var go=InstantiateModel(LoadModel(asset),root);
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
                var collider=go.AddComponent<BoxCollider>();
                // Authored items have yaw 0/90/180/270; transform all eight corners to local space.
                bool first=true;Bounds local=default;
                for(int i=0;i<8;i++)
                {
                    var corner=new Vector3((i&1)==0?b.min.x:b.max.x,(i&2)==0?b.min.y:b.max.y,(i&4)==0?b.min.z:b.max.z);
                    var p=go.transform.InverseTransformPoint(corner);if(first){local=new Bounds(p,Vector3.zero);first=false;}else local.Encapsulate(p);
                }
                collider.center=local.center;collider.size=local.size;
                RegisterSolid(go,b);
            }
            return go;
        }
        static void RegisterSolid(GameObject go,Bounds b)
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
            solids.Add((go,b));
        }
        static void Paperwork(Vector3 table,float yaw=0)
        {
            Place(Deskware+"intake_folders",table,yaw,false);
        }

        static void SurfaceProp(Transform desk,string asset,Vector3 contact,float yaw=0)
        {
            // These CAD props have bottom pivots. Keep ownership under the fitout for rollback.
            Place(asset,desk.TransformPoint(contact),desk.eulerAngles.y+yaw,collision:false);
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
        static Material DetailFinish(string path)
        {
            var material=AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/"+path+".mat");
            if(!material)throw new InvalidOperationException("Missing fitout finish: "+path);
            return material;
        }

        // Built-in mesh and shared finishes serialize with the scene; no collider or new asset.
        static GameObject DetailBox(Transform parent,string name,Vector3 position,Vector3 size,Material finish,bool animated=false)
        {
            var part=new GameObject(name,typeof(MeshFilter),typeof(MeshRenderer));
            part.transform.SetParent(parent,false);
            part.transform.localPosition=position;part.transform.localScale=size;
            part.GetComponent<MeshFilter>().sharedMesh=Resources.GetBuiltinResource<Mesh>("Cube.fbx");
            part.GetComponent<MeshRenderer>().sharedMaterial=finish;
            if(!animated)GameObjectUtility.SetStaticEditorFlags(part,StaticEditorFlags.BatchingStatic);
            return part;
        }

        static void BreakawayPillars(int floor)
        {
            // Pairs guard the bench ends, shaft service walk and stair approaches, not the doorways.
            Vector3 site = floor == 2 ? new Vector3(2.7f, .015f, -12.1f)
                : floor == 3 ? new Vector3(5.5f, 0, -20.8f) : new Vector3(9.5f, 0, -9.65f);
            var glass = DetailFinish("DepartmentArenas/ArenaGlass_F" + floor);
            var trim = DetailFinish("DepartmentArenas/ArenaFrame_F" + floor);
            var inks = new[] { DetailFinish("Generated/FixGraphiteMetal"), DetailFinish("Generated/GroundHazardYellow") };
            const float width = .48f, depth = .24f, height = 1.25f;
            var cuffMesh = StripedCuffMesh(width, depth);
            foreach (int side in new[] { -1, 1 })
            {
                var post = new GameObject(side < 0 ? "BreakawayPillarWest" : "BreakawayPillarEast").transform;
                post.SetParent(root, false);
                post.position = new Vector3(side * site.x, site.y, site.z);
                var panel = post.gameObject.AddComponent<BreakableGlassPanel>();
                var intact = new GameObject("LaminatedGlass").transform;
                intact.SetParent(post, false);
                panel.Intact = intact.gameObject;
                var body = DetailBox(intact, "GlassBlade", Vector3.up * (height / 2),
                    new Vector3(width, height, depth), glass, animated:true);
                body.AddComponent<BoxCollider>().size = Vector3.one;
                var cuff = new GameObject("HazardSleeve", typeof(MeshFilter), typeof(MeshRenderer));
                cuff.transform.SetParent(intact, false);
                cuff.GetComponent<MeshFilter>().sharedMesh = cuffMesh;
                cuff.GetComponent<MeshRenderer>().sharedMaterials = inks;
                DetailBox(intact, "EdgeCap", Vector3.up * (height - .014f),
                    new Vector3(width + .008f, .028f, depth + .008f), trim, animated:true);
                // Only this low mounting shoe remains after the glass and its markings shatter.
                DetailBox(post, "MountingShoe", Vector3.up * .016f,
                    new Vector3(width + .05f, .032f, depth + .04f), trim);
                var bounds = BoundsOf(post.gameObject);
                RegisterSolid(post.gameObject, bounds);
                report.items.Add(new Item { hierarchy = post.name, position = post.position, size = bounds.size, collision = true });
            }
        }

        // Alternating slopes meet exactly at the corners: two amber chevrons in one wraparound sleeve.
        static Mesh StripedCuffMesh(float width, float depth)
        {
            float x = width * .5f + .002f, z = depth * .5f + .002f;
            Vector3[] corners = { new(-x,0,-z), new(-x,0,z), new(x,0,z), new(x,0,-z) };
            float[] levels = { .54f, .74f, .80f, .89f, .95f, 1.15f };
            var vertices = new List<Vector3>();
            var bands = new[] { new List<int>(), new List<int>() };
            Vector3 Corner(int corner, int level)
            {
                float bias = level == 0 || level == levels.Length - 1 ? 0f : (corner % 2 == 0 ? -.17f : .17f);
                return corners[corner] + Vector3.up * (levels[level] + bias);
            }
            for (int face = 0; face < corners.Length; face++)
            {
                int next = (face + 1) % corners.Length;
                for (int band = 0; band < levels.Length - 1; band++)
                {
                    int i = vertices.Count;
                    vertices.Add(Corner(face, band)); vertices.Add(Corner(next, band));
                    vertices.Add(Corner(next, band + 1)); vertices.Add(Corner(face, band + 1));
                    bands[band % 2].AddRange(new[] { i, i+1, i+2, i, i+2, i+3 });
                }
            }
            var mesh = new Mesh { name = "Breakaway pillar hazard sleeve", subMeshCount = 2 };
            generatedMeshes.Add(mesh);
            mesh.SetVertices(vertices);
            for (int slot = 0; slot < bands.Length; slot++) mesh.SetTriangles(bands[slot], slot);
            mesh.RecalculateNormals();
            return mesh;
        }

        static void BinderRow(Transform cabinet,float offset,string cover)
        {
            var row=new GameObject("ArchiveBinderRow").transform;
            row.SetParent(cabinet,false);
            var support=cabinet.GetComponent<BoxCollider>();
            row.localPosition=new Vector3(offset,support.center.y+support.size.y*.5f,0);
            var cloth=DetailFinish("PBR_2026/PBR_Book"+cover);
            var paper=DetailFinish("PBR_2026/PBR_A4Paper");
            for(int i=0;i<6;i++)
            {
                float x=(i-2.5f)*.075f;
                DetailBox(row,"Binder",new Vector3(x,.16f,0),new Vector3(.071f,.32f,.26f),cloth);
                DetailBox(row,"PageEdges",new Vector3(x,.32f,-.003f),new Vector3(.059f,.002f,.24f),paper);
                DetailBox(row,"SpineLabel",new Vector3(x,.21f,.131f),new Vector3(.045f,.084f,.003f),paper);
            }
        }

        static void CableTray(Vector3 ceilingAnchor,int length)
        {
            var tray=new GameObject("OverheadCableTray").transform;
            tray.SetParent(root,false);tray.position=ceilingAnchor-Vector3.up*.38f;
            var steel=DetailFinish("PBR_2026/PBR_BrushedMetal");
            var jacket=AssetDatabase.LoadAllAssetsAtPath(Models+"Floor3_CAD/f3_live_cable.glb")
                .OfType<Material>().Single(m=>m.name=="Soft touch black");
            var sleeve=DetailFinish("PBR_2026/PBR_SafetyYellowPlastic");
            foreach(int side in new[]{-1,1})
            {
                DetailBox(tray,"SideRail",new Vector3(side*.19f,.04f,0),new Vector3(.025f,.105f,length),steel);
                // Feed ducts conceal the cut ends and carry both circuits up through the soffit.
                DetailBox(tray,"CeilingFeedDuct",new Vector3(0,.19f,side*(length*.5f-.06f)),
                    new Vector3(.34f,.40f,.13f),steel);
            }
            var loom=new GameObject("PowerAndSignalBundle",typeof(MeshFilter),typeof(MeshRenderer));
            loom.transform.SetParent(tray,false);
            loom.GetComponent<MeshFilter>().sharedMesh=CableBundleMesh(length);
            loom.GetComponent<MeshRenderer>().sharedMaterials=new[]{jacket,sleeve};
            GameObjectUtility.SetStaticEditorFlags(loom,StaticEditorFlags.BatchingStatic);
            for(int i=0;i<length;i++)
            {
                float z=i-(length-1)*.5f;
                DetailBox(tray,"Rung",new Vector3(0,0,z),new Vector3(.38f,.026f,.055f),steel);
                if(i%4==0 || i==length-1)
                    foreach(int side in new[]{-1,1})
                        DetailBox(tray,"Hanger",new Vector3(side*.19f,.19f,z),new Vector3(.022f,.38f,.035f),steel);
            }
        }

        static Mesh CableBundleMesh(int length)
        {
            const int sides=8, samplesPerMetre=4;
            int segments=length*samplesPerMetre;
            var vertices=new List<Vector3>();
            var jackets=new List<int>();
            var idSleeves=new List<int>();
            // Two heavier feeds on one side of the ladder, three slimmer signal leads on the other.
            float[] offsets={-.112f,-.058f,.038f,.072f,.104f};
            float[] radii={.025f,.021f,.014f,.013f,.012f};
            for(int cable=0;cable<offsets.Length;cable++)
            {
                int first=vertices.Count;
                float radius=radii[cable];
                for(int ring=0;ring<=segments;ring++)
                {
                    float run=(float)ring/samplesPerMetre;
                    // The rung tops are at 13 mm, at every half-integer along the run.
                    float sag=(.5f+.5f*Mathf.Cos(run*2f*Mathf.PI))*(cable<2?.023f:.038f);
                    sag*=Mathf.Clamp01(2f*Mathf.Min(run,length-run));
                    float x=offsets[cable]+.007f*Mathf.Sin(.82f*run+cable*.21f);
                    var centre=new Vector3(x,.013f+radius-sag,run-length*.5f);
                    for(int side=0;side<sides;side++)
                    {
                        float angle=side*(2f*Mathf.PI/sides);
                        vertices.Add(centre+new Vector3(Mathf.Cos(angle)*radius,Mathf.Sin(angle)*radius,0));
                    }
                    if(ring==0)continue;
                    // Short identification sleeves distinguish the power feeds at both service entries.
                    var faces=cable<2 && (ring==2 || ring==segments-1)?idSleeves:jackets;
                    int previous=first+(ring-1)*sides;
                    for(int side=0;side<sides;side++)
                    {
                        int a=previous+side, b=previous+(side+1)%sides;
                        faces.Add(a);faces.Add(b);faces.Add(b+sides);
                        faces.Add(a);faces.Add(b+sides);faces.Add(a+sides);
                    }
                }
            }
            var mesh=new Mesh { name="Suspended cable bundle", subMeshCount=2 };
            generatedMeshes.Add(mesh);
            mesh.SetVertices(vertices);
            mesh.SetTriangles(jackets,0);mesh.SetTriangles(idSleeves,1);
            mesh.RecalculateNormals();
            return mesh;
        }

        static void RackTelemetry(List<GameObject> rackPanels)
        {
            var heat=AssetDatabase.LoadAllAssetsAtPath(Models+"Floor3_CAD/f3_gpu_rack.glb")
                .OfType<Material>().Single(m=>m.name=="GPU heat");
            var graphite=DetailFinish("Generated/FixGraphiteMetal");
            foreach(Transform rack in root.parent)
            {
                // Service ends of the four GPU banks; ignore the racks in the lift shaft.
                if(rack.name!="f3_gpu_rack" || !rack.GetComponent<BoxCollider>() || rack.position.z>=-5f || rack.Find("TelemetryMatrix"))continue;
                var panel=new GameObject("TelemetryMatrix");
                rackPanels.Add(panel);
                panel.transform.SetParent(rack,false);
                panel.transform.localPosition=new Vector3(-.32f,2.15f,.47f);
                DetailBox(panel.transform,"Bezel",Vector3.zero,new Vector3(.28f,.095f,.018f),graphite);
                // Floor3Director drives GPU heat on rack children from power and cooling state.
                for(int row=0;row<2;row++)for(int col=0;col<4;col++)
                    DetailBox(panel.transform,"ChannelLED",new Vector3((col-1.5f)*.06f,(row-.5f)*.039f,.011f),
                        new Vector3(.036f,.019f,.006f),heat,animated:true);
            }
        }

        static void Floor3(List<GameObject> rackPanels)
        {
            // Paired trading desks: backs face one another, chairs open onto the existing cross aisles.
            for(int bank=0;bank<3;bank++)for(int row=0;row<3;row++)
            {
                float x=-20f+5f*bank, z=11.4f-6f*row;
                // Keep 1.40 m from the upgrade-terminal approach; shift this entire desk group together.
                float deskX=bank==0 && row==2 ? -19.2f : x;
                var desk=Place("Floor3_CAD/f3_trading_terminal_"+(z>6?1:0),new Vector3(deskX,0,z),180).transform;
                Place("Floor1_AAA/f1_ergo_chair",new Vector3(deskX,0,z-1.10f),0,true,.98f);
                Place("Floor1_AAA/f1_pc_tower",new Vector3(deskX+1.02f,0,z),180,false,.53f);
                // Rotate roles across both axes. The .795 m top already has a keyboard and mouse in the middle.
                const float top=.795f;
                switch((bank+row)%3)
                {
                    case 0: // Voice dealing: handset and a scratch pad within reach.
                        SurfaceProp(desk,"Floor1_AAA/f1_prop_desk_phone",new Vector3(-.96f,top,.20f),12f);
                        SurfaceProp(desk,Deskware+"memo_pad",new Vector3(-.76f,top,.27f),-7f);
                        break;
                    case 1: // Settlement: the lamp faces across the outstanding tickets.
                        SurfaceProp(desk,Deskware+"f1_cad_desk_lamp",new Vector3(1.15f,top,.14f),-90f);
                        SurfaceProp(desk,Deskware+"intake_folders",new Vector3(.84f,top,.23f),78f);
                        break;
                    default: // Research: a bound ledger at the writing hand; keep the cup off the paperwork.
                        SurfaceProp(desk,Deskware+"spiral_ledger",new Vector3(.83f,top,.25f),-12f);
                        SurfaceProp(desk,Deskware+"porcelain_cup",new Vector3(1.13f,top,.16f),28f);
                        break;
                }
            }
            // CAD acoustic wall lining gives the trading perimeter a readable human-scale lower band.
            foreach(float z in new[]{17f,15f,9f,7f,1f,-1f})
                Place("Floor2_CAD/f2_oak_slat_panel",new Vector3(-25.80f,0,z),90,false);
            // A real service edge against the west wall; no new obstacle in fuse/upgrade routes.
            Place("Environment/prop_xerox_printer",new Vector3(-24.6f,0,17.4f),90,true,1.1f);
            Place("Environment/prop_server_cart",new Vector3(-24.4f,0,12.5f),90,true,1.05f);
            foreach(float z in new[]{8f,6.8f})
            {
                var cabinet=Place("Floor4_CAD/f4_archive_cabinet",new Vector3(-24.6f,0,z),90);
                BinderRow(cabinet.transform,0,z==8f?"Navy":"Sage");
            }
            CableTray(new Vector3(15,4.75f,2),20);
            RackTelemetry(rackPanels);
        }
        static void Floor4()
        {
            foreach(Transform desk in root.parent)
            {
                if(desk.name!="Floor1_AAA_Workstation")continue;
                // Headsets already occupy the left wing of the dispatch desks. Leave them undisturbed.
                if(desk.Find("f1_acc_vibecoder_headphones"))continue;
                if(desk.localPosition.z>9f)
                    SurfaceProp(desk,Deskware+"spiral_ledger",new Vector3(-.62f,.75f,-.24f),12f);
                else
                    SurfaceProp(desk,Deskware+"intake_folders",new Vector3(-.58f,.75f,-.23f),84f);
            }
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
                var cabinet=Place("Floor2_CAD/f2_credenza",new Vector3(x,0,-21.5f));
                BinderRow(cabinet.transform,-.62f,x==17f?"Ochre":"Terra");
                // One archive counter sorts incoming files; the other is for inspecting originals.
                const float top=1.02f;
                if(x==17f)
                {
                    ArchiveLetterRack(cabinet.transform,new Vector3(.20f,top,0));
                    SurfaceProp(cabinet.transform,Deskware+"spiral_ledger",new Vector3(.59f,top,.05f),-9f);
                }
                else
                {
                    SurfaceProp(cabinet.transform,Deskware+"intake_folders",new Vector3(.20f,top,.025f),82f);
                    SurfaceProp(cabinet.transform,Deskware+"f1_cad_desk_lamp",new Vector3(.55f,top,-.04f),-90f);
                }
            }
            Place("Environment/prop_xerox_printer",new Vector3(25.0f,0,-13),270,true,1.05f);
            Place("Environment/prop_server_cart",new Vector3(14.4f,0,-13),0,true,1.05f);
            CableTray(new Vector3(18.5f,3.40f,-12),10);
        }

        static void ArchiveLetterRack(Transform cabinet,Vector3 position)
        {
            var rack=new GameObject("IncomingFileRack").transform;
            rack.SetParent(cabinet,false);
            rack.localPosition=position;
            var steel=DetailFinish("PBR_2026/PBR_BrushedMetal");
            var enamel=DetailFinish("Generated/FixGraphiteMetal");
            foreach(int side in new[]{-1,1})
                DetailBox(rack,"FoldedCheek",new Vector3(side*.155f,.078f,-.035f),new Vector3(.009f,.156f,.31f),steel);
            DetailBox(rack,"Backstop",new Vector3(0,.078f,-.194f),new Vector3(.319f,.156f,.008f),steel);
            // The shorter upper shelf leaves the folder tabs on the lower shelf visible and reachable.
            DetailBox(rack,"LowerShelf",new Vector3(0,.005f,.015f),new Vector3(.301f,.010f,.41f),enamel);
            DetailBox(rack,"UpperShelf",new Vector3(0,.105f,-.035f),new Vector3(.301f,.010f,.31f),enamel);
            SurfaceProp(rack,Deskware+"intake_folders",new Vector3(0,.010f,.05f),3f);
        }

        public static void BuildCeiling(int floor,Transform parent)
        {
            RequireEditorParent(parent);
            if(floor!=3 && floor!=4)throw new ArgumentOutOfRangeException(nameof(floor));
            var service=LoadModel("Floor"+floor+"_CAD/f"+floor+"_service_ceiling");
            var plain=LoadModel("Floor2_CAD/f2_ceiling_plain");
            if(parent.Find(service.name))throw new InvalidOperationException("Service ceiling already exists under "+parent.name);
            string sourceName=floor==3?"Matte graphite soffit":"Matte security soffit";
            var source=service.GetComponentsInChildren<Renderer>(true).SelectMany(r=>r.sharedMaterials)
                .FirstOrDefault(m=>m && m.name==sourceName);
            DepartmentWallMaterialBuilder.RequirePbr(source,service.name+" / "+sourceName);
            var finish=floor==3?TradingSoffit(source):source;
            var created=new List<GameObject>();

            void PlaceTile(Vector3 position,bool lamp)
            {
                var tile=InstantiateModel(lamp?service:plain,parent);
                created.Add(tile);
                tile.transform.position=position;
                if(!lamp)
                {
                    tile.transform.localScale=new Vector3(2,1,2);
                    if(floor==3)tile.transform.position+=Vector3.down*.075f;
                }
                if(lamp && floor==4)return;
                // Preserve service fixtures; plain spans use the authored slab with the actual soffit finish.
                foreach(var renderer in tile.GetComponentsInChildren<Renderer>(true))
                {
                    renderer.sharedMaterials=renderer.sharedMaterials.Select(m=>!lamp || m==source?finish:m).ToArray();
                    PrefabUtility.RecordPrefabInstancePropertyModifications(renderer);
                }
            }

            try
            {
                for(int x=-24;x<=24;x+=4)for(int z=-22;z<=22;z+=4)
                {
                    bool lamp=floor==3?
                        ((x==-20 || x==-12) && (z==14 || z==6 || z==-2)) || (x==0 && (z==18 || z==10 || z==2 || z==-6 || z==-14 || z==-22)) || ((x==12 || x==20) && (z==10 || z==2 || z==-6)) || ((Mathf.Abs(x)==12 || Mathf.Abs(x)==20) && z==-18):
                        (x==0 && (z==18 || z==10 || z==2 || z==-6 || z==-14 || z==-22)) || (Mathf.Abs(x)==16 && (z==18 || z==10 || z==2));
                    PlaceTile(new Vector3(x,floor==3?4.8f:7.2f,z),lamp);
                }
                if(floor!=4)return;
                // Human-scale ceilings only over ground-floor workrooms; stairs, arena and galleries remain open.
                foreach(float x in new[]{-22f,-18f,-14f})foreach(float z in new[]{-10f,-6f})
                    PlaceTile(new Vector3(x,3.35f,z),z==-6);
                foreach(float x in new[]{16f,20f,24f})foreach(float z in new[]{-8f,-12f,-16f})
                    PlaceTile(new Vector3(x,3.45f,z),true);
            }
            catch
            {
                foreach(var tile in created)if(tile)Object.DestroyImmediate(tile);
                throw;
            }
        }
        static Material TradingSoffit(Material source)
        {
            const string folder="Assets/Materials/UpperFloors";
            const string path=folder+"/TradingAcousticSoffit.asset";
            if(!AssetDatabase.IsValidFolder(folder))AssetDatabase.CreateFolder("Assets/Materials","UpperFloors");
            var material=DepartmentWallMaterialBuilder.LoadOrCreatePbrCopy(source,path);
            string property=DepartmentWallMaterialBuilder.UsesGltfPbr(material)?"baseColorFactor":"_BaseColor";
            // glTF PBR input is linear. Existing graphite is only .024/.031/.036 linear.
            material.SetColor(property,new Color(.22f,.25f,.28f,1).gamma);
            EditorUtility.SetDirty(material);return material;
        }
    }
}
#endif
