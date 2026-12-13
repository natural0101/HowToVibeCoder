#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using HowToVibeCoder.Floor2;
using HowToVibeCoder.Floor3;
using HowToVibeCoder.Floor4;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace HowToVibeCoder.Editor
{
    // BuildCurrent is a transient preview. Only the explicit batch repair saves existing scenes.
    public static class DepartmentArenaBuilder
    {
        const string RootName = "DepartmentArenaAuthored";
        const string PerimeterName = "ArenaPerimeterInlay";
        static Material glass, metal, accent, serviceSteel;
        static readonly List<DepartmentArenaGate> gates = new();
        static Transform root;
        static int floor;

        public static string BuildCurrent(bool persistMaterials = false)
        {
            if (Application.isPlaying) throw new InvalidOperationException("Build authored arena in Edit Mode only");
            var scene = SceneManager.GetActiveScene();
            floor = scene.name == "Floor2_HR" ? 2 : scene.name == "Floor3_Fintech" ? 3 : scene.name == "Floor4_Security" ? 4 : 0;
            if (floor == 0 || !scene.isLoaded || string.IsNullOrEmpty(scene.path)) throw new InvalidOperationException("Expected saved Floor2, Floor3 or Floor4 scene");
            return BuildArena(scene, persistMaterials, reuseFinishes: false);
        }

        // Full generation runs on an untitled scene, before the first SaveScene.
        internal static void BuildUpperFloor(int number)
        {
            if (Application.isPlaying || (number != 3 && number != 4))
                throw new InvalidOperationException("Expected a F3 or F4 scene in Edit Mode");
            var scene = SceneManager.GetActiveScene();
            floor = number;
            BuildArena(scene, persistMaterials: false, reuseFinishes: true);
            if (!HasUpperArena(scene, number)) throw new InvalidOperationException($"F{number}: arena was not generated");
        }

        static string BuildArena(Scene scene, bool persistMaterials, bool reuseFinishes)
        {
            if (scene.GetRootGameObjects().Any(go => go.name == RootName)) throw new InvalidOperationException("Arena candidate already present; review or explicitly discard before rebuilding");
            glass = metal = accent = serviceSteel = null;
            root = null;
            gates.Clear();
            var createdAssets = new List<string>();
            try
            {
                if (reuseFinishes)
                {
                    glass = LoadFinish("ArenaGlass");
                    metal = LoadFinish("ArenaFrame");
                    accent = LoadFinish("ArenaSafety");
                }
                else CreateMaterials();
                root = new GameObject(RootName).transform;
                var arena = root.gameObject.AddComponent<DepartmentArenaLock>();
                // Link and move existing scene objects only after the candidate passes validation.
                Action applyToScene = floor == 2 ? BuildPitch(arena) : floor == 3 ? BuildFarm(arena) : BuildSecurity(arena);
                // A fresh department rebuild already laid the inlay; older saved scenes did not.
                if (!scene.GetRootGameObjects().Any(go => go.transform.Find("DepartmentFunctionalFitout/" + PerimeterName)))
                    BuildPerimeterMarkings(floor, root);
                arena.Gates = gates.ToArray();
                foreach (var gate in gates)
                {
                    if (!gate || !gate.IsValid) throw new InvalidOperationException("Arena gate has no matching leaf and collider");
                    gate.SetImmediate(true);
                }
                if (persistMaterials) PersistMaterials(root.gameObject, createdAssets);
                applyToScene();
            }
            catch
            {
                if (root) UnityEngine.Object.DestroyImmediate(root.gameObject);
                foreach (string path in createdAssets)
                    if (!AssetDatabase.DeleteAsset(path)) Debug.LogWarning("Could not roll back new arena material: " + path);
                foreach (var material in new[] { glass, metal, accent, serviceSteel })
                    if (material && !AssetDatabase.Contains(material)) UnityEngine.Object.DestroyImmediate(material);
                gates.Clear();
                throw;
            }
            EditorSceneManager.MarkSceneDirty(root.gameObject.scene);
            return "Transient arena F" + floor + ": " + gates.Count + " visible gates. Scene NOT saved; review fresh pixels and collision before saving.";
        }

        static Material LoadFinish(string name)
        {
            string path = $"Assets/Materials/DepartmentArenas/{name}_F{floor}.mat";
            var finish = AssetDatabase.LoadAssetAtPath<Material>(path);
            DepartmentWallMaterialBuilder.RequirePbr(finish, path);
            return finish;
        }

        // A missing arena can be restored. An existing partial setup needs inspection, not a second set of gates.
        static bool HasUpperArena(Scene scene, int number)
        {
            var roots = scene.GetRootGameObjects();
            T[] Components<T>() where T : Component => roots.SelectMany(go => go.GetComponentsInChildren<T>(true)).ToArray();
            var arenas = Components<DepartmentArenaLock>();
            var doors = Components<DepartmentArenaGate>();
            var intros = Components<DepartmentBossIntro>();
            var hatches = Components<DepartmentShaftHatch>();
            var farm = number == 3 ? Components<Floor3Director>().Single() : null;
            var security = number == 4 ? Components<Floor4Director>().Single() : null;
            if (farm ? !farm.Boss || !farm.Boss.ShaftCover : !security.Boss || !security.Boss.UpperAnchor)
                throw new InvalidOperationException($"F{number}: missing boss or entrance anchor");
            if (arenas.Length == 0 && doors.Length == 0 && intros.Length == 0 && hatches.Length == 0 &&
                !roots.Any(go => go.name == RootName) &&
                (farm ? !farm.Arena && !farm.Boss.ShaftHatch : !security.Arena && !security.Boss.EntranceLeft && !security.Boss.EntranceRight))
                return false;

            var arena = arenas.Single();
            var intro = intros.Single();
            if (!arena.enabled || !arena.gameObject.activeInHierarchy || !intro.enabled || !intro.gameObject.activeInHierarchy ||
                !intro.CameraStart || !intro.CameraEnd || !intro.LookTarget || !intro.MotorPosition || !intro.EntranceLight ||
                doors.Length != (farm ? 4 : 3) || arena.Gates == null || arena.Gates.Length != doors.Length ||
                doors.Any(gate => !gate.IsValid || !gate.gameObject.activeInHierarchy || !arena.Gates.Contains(gate)))
                throw new InvalidOperationException($"F{number}: incomplete arena, gates or intro");
            if (farm)
            {
                var hatch = hatches.Single();
                if (farm.Arena != arena || arena.Leviathan != farm.Boss || intro.Leviathan != farm.Boss ||
                    farm.Boss.ShaftHatch != hatch || !hatch.Left || !hatch.Right || farm.Boss.ShaftCover.gameObject.activeSelf)
                    throw new InvalidOperationException("F3: Leviathan or shaft hatch is not bound");
            }
            else if (security.Arena != arena || arena.Warden != security.Boss || intro.Warden != security.Boss ||
                !security.Boss.EntranceLeft || !security.Boss.EntranceRight || security.Boss.EntranceLeft == security.Boss.EntranceRight)
                throw new InvalidOperationException("F4: Warden or entrance doors are not bound");
            return true;
        }

        // -batchmode -quit -executeMethod HowToVibeCoder.Editor.DepartmentArenaBuilder.RestoreMissingUpperFloorArenas
        public static void RestoreMissingUpperFloorArenas()
        {
            if (!Application.isBatchMode || Application.isPlaying)
                throw new InvalidOperationException("Run the arena repair in a separate batch editor");
            var originals = new Dictionary<string, byte[]>();
            try
            {
                foreach (int number in new[] { 3, 4 })
                {
                    string path = number == 3 ? UpperFloorSceneBuilder.Floor3Path : UpperFloorSceneBuilder.Floor4Path;
                    var scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
                    if (HasUpperArena(scene, number))
                    {
                        Debug.Log($"[UpperArena] F{number} already complete; not saved");
                        continue;
                    }
                    BuildUpperFloor(number);
                    originals.Add(path, File.ReadAllBytes(path));
                    if (!EditorSceneManager.SaveScene(scene, path)) throw new IOException("Could not save " + path);
                    var saved = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
                    if (!HasUpperArena(saved, number)) throw new InvalidOperationException($"F{number}: saved arena missing");
                    Debug.Log($"[UpperArena] F{number} restored and verified after reload");
                }
            }
            catch
            {
                foreach (var original in originals)
                {
                    File.WriteAllBytes(original.Key, original.Value);
                    AssetDatabase.ImportAsset(original.Key, ImportAssetOptions.ForceSynchronousImport);
                }
                throw;
            }
        }

        static Action BuildPitch(DepartmentArenaLock arena)
        {
            var d = FindDirector<Floor2Director>();
            if (!d.Boss || d.Boss.gameObject.scene != root.gameObject.scene) throw new InvalidOperationException("F2 director/boss missing from active scene");
            arena.Max = d.Boss;
            MaxServiceVolume(d.Boss);
            const float h = 3.15f;
            Wall(new Vector3(-4.676f,0,-11.099f), new Vector3(-1.6f,0,-9.2f), h);
            Wall(new Vector3(1.6f,0,-9.2f), new Vector3(4.676f,0,-11.099f), h);
            Wall(new Vector3(-3.06f,0,-20.264f), new Vector3(-2.2f,0,-21.2f), h);
            Wall(new Vector3(2.2f,0,-21.2f), new Vector3(3.06f,0,-20.264f), h);
            Gate("PitchEntry",new Vector3(0,0,-9.2f),0,3.2f,h);
            Gate("PitchExit",new Vector3(0,0,-21.2f),0,4.4f,h);
            var polygon = new List<Vector2> { new(-1.6f,-9.2f),new(1.6f,-9.2f),new(4.676f,-11.099f) };
            foreach(float a in new[]{60f,80f,100f,120f,140f}) polygon.Add(new Vector2(Mathf.Sin(a*Mathf.Deg2Rad)*6,-15+Mathf.Cos(a*Mathf.Deg2Rad)*6));
            polygon.AddRange(new[]{new Vector2(3.06f,-20.264f),new Vector2(2.2f,-21.2f),new Vector2(-2.2f,-21.2f),new Vector2(-3.06f,-20.264f)});
            foreach(float a in new[]{-140f,-120f,-100f,-80f,-60f}) polygon.Add(new Vector2(Mathf.Sin(a*Mathf.Deg2Rad)*6,-15+Mathf.Cos(a*Mathf.Deg2Rad)*6));
            polygon.Add(new Vector2(-4.676f,-11.099f)); arena.Footprint=polygon.ToArray();
            // The old start desk stood outside the circular arena. Move its four authored pieces
            // together; no employee, verdict desk, material or character geometry is touched.
            var objects = root.gameObject.scene.GetRootGameObjects().SelectMany(go=>go.GetComponentsInChildren<Transform>(true)).ToArray();
            string[] names={"F2_Station_start_retrospective","f2_credenza","f2_retro_terminal","F2_RetroPrompt"};
            var startPieces = new List<Transform>();
            foreach(string name in names)
            {
                var match=objects.Where(t=>t.name==name && Mathf.Abs(t.position.x)<1f && Mathf.Abs(t.position.z+7f)<.3f).ToArray();
                if(match.Length!=1) throw new InvalidOperationException("Expected one authored F2 start piece: "+name);
                startPieces.Add(match[0]);
            }
            return () =>
            {
                foreach (var piece in startPieces) piece.position += Vector3.back * 4.2f;
                d.Arena = arena;
            };
        }

        static void MaxServiceVolume(HRDirectorBoss boss)
        {
            if(!boss.CeilingHatch || !boss.VisualRoot)throw new InvalidOperationException("Max ceiling mechanism missing");
            // Enclosed maintenance chamber above the real ceiling aperture. Its long east pocket
            // contains the existing lid's 4.5m travel; all five surfaces have matching colliders.
            var chamber=new GameObject("MaxCeilingServiceVolume").transform;chamber.SetParent(root,false);
            Vector3 at=boss.CeilingHatch.position;chamber.position=new Vector3(at.x,4.4f,at.z);
            var renderers=boss.VisualRoot.GetComponentsInChildren<Renderer>(true);
            if(renderers.Length==0)throw new InvalidOperationException("Max has no render bounds");
            Bounds visual=renderers[0].bounds;foreach(var r in renderers.Skip(1))visual.Encapsulate(r.bounds);
            float roof=Mathf.Max(8.5f,visual.max.y+5.1f+.5f),height=roof-4.4f;
            if(visual.min.x<at.x-2.5f || visual.max.x>at.x+2.5f || visual.min.z<at.z-2.5f || visual.max.z>at.z+2.5f)
                throw new InvalidOperationException("Max exceeds planned service chamber; inspect actual model before resizing");
            serviceSteel=new Material(metal){name="MaxServiceSteel"};serviceSteel.SetColor("_BaseColor",new Color(.19f,.22f,.24f));
            Box("ServiceRoof",chamber,new Vector3(2.2f,height+.06f,0),new Vector3(10.24f,.12f,5.84f),serviceSteel,true);
            Box("ServiceWest",chamber,new Vector3(-2.86f,height*.5f,0),new Vector3(.12f,height,5.84f),serviceSteel,true);
            Box("ServiceEast",chamber,new Vector3(7.26f,height*.5f,0),new Vector3(.12f,height,5.84f),serviceSteel,true);
            foreach(int side in new[]{-1,1})Box("ServiceEnd"+side,chamber,new Vector3(2.2f,height*.5f,side*2.86f),new Vector3(10f,height,.12f),serviceSteel,true);
            // Lid rails sit beside the swept disk, never across Max's descent aperture.
            foreach(int side in new[]{-1,1})Box("HatchRunner"+side,chamber,new Vector3(2.25f,.31f,side*2.34f),new Vector3(9f,.12f,.1f),metal,true);
        }

        static DepartmentShaftHatch LeviathanHatch(MinerLeviathanBoss boss)
        {
            if(!boss.ShaftCover || boss.ShaftCover.gameObject.scene != root.gameObject.scene)
                throw new InvalidOperationException("Original shaft cover missing from active scene");
            var mechanism=new GameObject("LeviathanShaftHatch").transform;mechanism.SetParent(root,false);mechanism.position=boss.ShaftCover.position;
            var hatch=mechanism.gameObject.AddComponent<DepartmentShaftHatch>();
            foreach(int side in new[]{-1,1})
            {
                var leaf=new GameObject(side<0?"ShaftLeafLeft":"ShaftLeafRight").transform;leaf.SetParent(mechanism,false);leaf.localPosition=new Vector3(side*2f,-.07f,0);
                var c=leaf.gameObject.AddComponent<BoxCollider>();c.size=new Vector3(3.98f,.12f,7.98f);
                Box("InspectionGlass",leaf,Vector3.zero,new Vector3(3.74f,.06f,7.74f),glass,false);
                foreach(int edge in new[]{-1,1})
                {
                    Box("LongFrame",leaf,new Vector3(edge*1.93f,0,0),new Vector3(.12f,.12f,7.98f),metal,false);
                    Box("EndFrame",leaf,new Vector3(0,0,edge*3.93f),new Vector3(3.74f,.12f,.12f),metal,false);
                }
                foreach(float z in new[]{-2f,0f,2f})Box("LoadRib",leaf,new Vector3(0,0,z),new Vector3(3.74f,.12f,.10f),metal,false);
                Box("SafetyEdge",leaf,new Vector3(-side*1.83f,.061f,0),new Vector3(.06f,.008f,7.66f),accent,false);
                if(side<0){hatch.Left=leaf;hatch.LeftClosed=leaf.localPosition;}else{hatch.Right=leaf;hatch.RightClosed=leaf.localPosition;}
                Box("PocketTray"+side,mechanism,new Vector3(side*6.2f,-.57f,0),new Vector3(4.4f,.08f,8.2f),metal,true);
                Box("PocketMouth"+side,mechanism,new Vector3(side*4.12f,-.28f,0),new Vector3(.12f,.12f,8.2f),metal,true);
            }
            foreach(int side in new[]{-1,1})
            {
                Box("RecessedGuide"+side,mechanism,new Vector3(0,-.52f,side*4.15f),new Vector3(16.6f,.10f,.12f),metal,true);
                Box("ShaftRim"+side,mechanism,new Vector3(0,-.08f,side*4.10f),new Vector3(8.3f,.14f,.12f),metal,true);
            }
            hatch.SetOpen(0);
            return hatch;
        }

        static Action BuildFarm(DepartmentArenaLock arena)
        {
            var d=FindDirector<Floor3Director>();
            if(!d.Boss || d.Boss.gameObject.scene != root.gameObject.scene) throw new InvalidOperationException("F3 director/boss missing from active scene");
            arena.Leviathan=d.Boss;
            var hatch = LeviathanHatch(d.Boss);
            Rectangle(arena,8f,-22.7f,-3.5f);
            const float h=3.6f;
            Wall(new Vector3(-8,0,-3.5f),new Vector3(-2,0,-3.5f),h);
            Wall(new Vector3(2,0,-3.5f),new Vector3(8,0,-3.5f),h);
            Gate("FarmEntry",new Vector3(0,0,-3.5f),0,4,h);
            foreach(int side in new[]{-1,1})
            {
                Wall(new Vector3(side*8,0,-3.5f),new Vector3(side*8,0,-6.5f),h);
                Wall(new Vector3(side*8,0,-9.5f),new Vector3(side*8,0,-22.7f),h);
                Gate("FarmService"+side,new Vector3(side*8,0,-8),90,3,h);
            }
            Wall(new Vector3(-8,0,-22.7f),new Vector3(-1.6f,0,-22.7f),h);
            Wall(new Vector3(1.6f,0,-22.7f),new Vector3(8,0,-22.7f),h);
            Gate("FarmExit",new Vector3(0,0,-22.7f),0,3.2f,h);
            var intro=CreateIntro(new Vector3(6.6f,3,-8.6f),new Vector3(5.2f,2.8f,-10.5f),new Vector3(0,1.5f,-15),new Vector3(0,.15f,-16));
            intro.Leviathan=d.Boss;
            Box("ShaftLampSupport",root,new Vector3(0,4.2f,-15),new Vector3(.06f,.9f,.06f),metal,false);
            Box("ShaftLampHousing",root,new Vector3(0,3.78f,-15),new Vector3(.8f,.12f,.25f),metal,false);
            intro.EntranceLight=IntroLight("ShaftInspectionLight",new Vector3(0,3.64f,-15),new Color(1f,.70f,.38f),8f);
            intro.LightIntensity=3.8f;
            return () =>
            {
                d.Boss.ShaftHatch = hatch;
                d.Boss.ShaftCover.gameObject.SetActive(false);
                d.Arena = arena;
            };
        }

        static Action BuildSecurity(DepartmentArenaLock arena)
        {
            var d=FindDirector<Floor4Director>();
            if(!d.Boss || d.Boss.gameObject.scene != root.gameObject.scene) throw new InvalidOperationException("F4 director/boss missing from active scene");
            arena.Warden=d.Boss;Rectangle(arena,13f,-24.4f,-3.5f);
            const float h=6.6f;
            // Glass stays transparent through both storeys; the 3.2m transom aligns with the balcony.
            Wall(new Vector3(-13,0,-3.5f),new Vector3(-2,0,-3.5f),h);
            Wall(new Vector3(2,0,-3.5f),new Vector3(13,0,-3.5f),h);
            Gate("SecurityEntry",new Vector3(0,0,-3.5f),0,4,3.2f);
            Wall(new Vector3(-2,3.2f,-3.5f),new Vector3(2,3.2f,-3.5f),3.4f);
            foreach(int side in new[]{-1,1})
            {
                Wall(new Vector3(side*13,0,-3.5f),new Vector3(side*13,0,-5.5f),h);
                Wall(new Vector3(side*13,0,-8.5f),new Vector3(side*13,0,-24),h);
                Gate("SecuritySide"+side,new Vector3(side*13,0,-7),90,3,3.2f);
                Wall(new Vector3(side*13,3.2f,-5.5f),new Vector3(side*13,3.2f,-8.5f),3.4f);
            }
            // Rear wall and existing emergency door remain the northern boundary. Never overlay
            // a new gate on the authored Lun exit or obstruct its leaf travel/cabin passage.
            // The facade reaches z=-21.995. Put the complete reveal in FRONT of it,
            // on the existing rear deck, with the collider clear of the front glass rail.
            if(!d.Boss.UpperAnchor || d.Boss.UpperAnchor.gameObject.scene != root.gameObject.scene)
                throw new InvalidOperationException("F4 upper anchor missing from active scene");
            var doors = WardenEntrance();
            var intro=CreateIntro(new Vector3(4.4f,5.5f,-15.8f),new Vector3(2.8f,5.1f,-17.3f),new Vector3(0,4.8f,-20.9f),new Vector3(0,6.6f,-21.1f));
            intro.Warden=d.Boss;
            Box("AlcoveLampHousing",root,new Vector3(0,6.45f,-20.85f),new Vector3(.7f,.12f,.22f),metal,false);
            intro.EntranceLight=IntroLight("WardenActivationLight",new Vector3(0,6.32f,-20.65f),new Color(.65f,.83f,1f),8f);
            intro.LightIntensity=3.5f;
            return () =>
            {
                d.Boss.UpperAnchor.position = new Vector3(0,3.2f,-20.8f);
                d.Boss.EntranceLeft = doors.left;
                d.Boss.EntranceRight = doors.right;
                d.Boss.EntranceTravel = 1.65f;
                d.Arena = arena;
            };
        }

        static DepartmentBossIntro CreateIntro(Vector3 start,Vector3 end,Vector3 target,Vector3 motor)
        {
            var go=new GameObject("DepartmentBossIntro");go.transform.SetParent(root,false);
            var intro=go.AddComponent<DepartmentBossIntro>();
            Transform Mark(string name,Vector3 position)
            {var t=new GameObject(name).transform;t.SetParent(go.transform,false);t.position=position;return t;}
            intro.CameraStart=Mark("CameraStart",start);intro.CameraEnd=Mark("CameraEnd",end);
            intro.LookTarget=Mark("LookTarget",target);intro.MotorPosition=Mark("DoorMotor",motor);
            intro.ShotFov=54f;return intro;
        }

        static Light IntroLight(string name,Vector3 at,Color color,float range)
        {
            var go=new GameObject(name);go.transform.SetParent(root,false);go.transform.position=at;
            var lamp=go.AddComponent<Light>();lamp.type=LightType.Point;lamp.color=color;lamp.range=range;
            lamp.intensity=0;lamp.enabled=false;lamp.shadows=LightShadows.None;return lamp;
        }

        static (Transform left, Transform right) WardenEntrance()
        {
            var housing=new GameObject("WardenActivationAlcove").transform;housing.SetParent(root,false);
            housing.position=new Vector3(0,3.2f,-21.1f);
            Box("AlcoveBack",housing,new Vector3(0,1.7f,-.76f),new Vector3(3.6f,3.4f,.12f),metal,true);
            foreach(int side in new[]{-1,1})Box("AlcoveJamb",housing,new Vector3(side*1.78f,1.7f,-.35f),new Vector3(.1f,3.4f,.8f),metal,true);
            Box("AlcoveHeader",housing,new Vector3(0,3.38f,-.35f),new Vector3(3.65f,.14f,.8f),metal,true);
            // Separate sliding plane ahead of the jamb front (+.05), with .08m surface clearance.
            var left=Pane("WardenDoorLeft",housing,new Vector3(-.84f,1.65f,.20f),1.68f,3.3f,metal,false);
            var right=Pane("WardenDoorRight",housing,new Vector3(.84f,1.65f,.20f),1.68f,3.3f,metal,false);
            Box("AlcoveDoorTrack",housing,new Vector3(0,3.4f,.20f),new Vector3(6.9f,.12f,.18f),metal,true);
            // The existing balcony supports the alcove; all enclosure and reveal surfaces
            // have native colliders matching their visible opaque surfaces.
            left.gameObject.AddComponent<BoxCollider>().size=new Vector3(1.68f,3.3f,.14f);
            right.gameObject.AddComponent<BoxCollider>().size=new Vector3(1.68f,3.3f,.14f);
            return (left, right);
        }

        static void Rectangle(DepartmentArenaLock arena,float halfWidth,float north,float south)
        { arena.Footprint=new[]{new Vector2(-halfWidth,south),new Vector2(halfWidth,south),new Vector2(halfWidth,north),new Vector2(-halfWidth,north)}; }

        internal static void BuildPerimeterMarkings(int floorNumber, Transform parent)
        {
            bool pitch = floorNumber == 2;
            bool farm = floorNumber == 3;
            string path = pitch ? "Assets/Materials/PBR_2026/PBR_SatinBrass.mat"
                : $"Assets/Materials/DepartmentArenas/ArenaSafety_F{floorNumber}.mat";
            var finish = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!finish) throw new InvalidOperationException("Missing perimeter finish: " + path);
            var inlay = new GameObject(PerimeterName).transform;
            inlay.SetParent(parent, false);
            // The circular oak insert tops out at 15 mm. Both upper-floor CAD slabs top out at zero.
            inlay.position = Vector3.up * (pitch ? .018f : .003f);

            void Stroke(string name, Vector2 start, Vector2 end, float width)
            {
                var middle = (start + end) * .5f;
                var delta = end - start;
                var part = Box(name, inlay, new Vector3(middle.x, 0, middle.y),
                    new Vector3(width, .002f, delta.magnitude), finish, false);
                part.transform.localRotation = Quaternion.LookRotation(new Vector3(delta.x, 0, delta.y));
                part.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                GameObjectUtility.SetStaticEditorFlags(part, StaticEditorFlags.BatchingStatic);
            }

            if (pitch)
            {
                // Section joints follow the pitch glazing; leave both axial doors free of brass.
                Vector2 OnArc(float degrees)
                {
                    float a = degrees * Mathf.Deg2Rad;
                    return new Vector2(5.65f * Mathf.Sin(a), -15f + 5.65f * Mathf.Cos(a));
                }
                foreach (int side in new[] { -1, 1 })
                    for (int angle = 24; angle < 156; angle += 12)
                        Stroke("BrassArcSection", OnArc(side * (angle + .4f)), OnArc(side * (angle + 11.6f)), .085f);
                return;
            }

            // Two open-ended rails: amber around the farm, ice-grey around security.
            // Break each rail at its service door and stop short of the rear lift facade.
            float edge = farm ? 7.68f : 12.65f;
            float serviceZ = farm ? -8f : -7f;
            const float entryZ = -3.84f, exitZ = -21.53f;
            foreach (int side in new[] { -1, 1 })
            {
                Vector2 At(float x, float z) => new Vector2(side * x, z);
                foreach (bool entry in new[] { true, false })
                {
                    float z = entry ? entryZ : exitZ;
                    float inward = entry ? -1f : 1f;
                    float jamb = entry ? 2.25f : 2f;
                    // Chamfer the corners; the two short parallel strokes denote a threshold.
                    Stroke("BoundaryRail", At(jamb, z), At(edge - .48f, z), .105f);
                    Stroke("ClippedCorner", At(edge - .44f, z + inward * .01f),
                        At(edge - .01f, z + inward * .44f), .105f);
                    Stroke("ServiceDoorRail", At(edge, z + inward * .49f),
                        At(edge, serviceZ - inward * 1.68f), .105f);
                    Stroke("ThresholdReturn", At(jamb, z + inward * .22f),
                        At(jamb + .95f, z + inward * .22f), .12f);
                }
            }
        }

        static void Wall(Vector3 from,Vector3 to,float height)
        {
            Vector3 direction=to-from;float length=direction.magnitude;
            int count=Mathf.Max(1,Mathf.CeilToInt(length/2.5f));float width=length/count;
            for(int i=0;i<count;i++)
            {
                var pane=Pane("FixedGlazing",root,Vector3.Lerp(from,to,(i+.5f)/count)+Vector3.up*height*.5f,width+.02f,height,glass,true);
                pane.rotation=Quaternion.LookRotation(Vector3.Cross(direction.normalized,Vector3.up));
                if(floor==4 && height>4)Box("BalconyTransom",pane,new Vector3(0,3.2f-height*.5f,0),new Vector3(width,.075f,.15f),metal,false);
            }
        }

        static void Gate(string name,Vector3 at,float yaw,float width,float height)
        {
            var pivot=new GameObject(name).transform;pivot.SetParent(root,false);pivot.position=at;pivot.rotation=Quaternion.Euler(0,yaw,0);
            if(floor==2) { PairedPitchGate(pivot,width,height,name.EndsWith("Exit")?-1f:1f);return; }
            // Rear leaf stays on the arena side of the partition, clear of the existing lift cabin.
            if(floor==3) { SlidingFarmGate(pivot,width,height,name.EndsWith("-1")?-1f:1f);return; }
            // F4 leaf runs on the outside of the fixed upper glazing, never through its plane.
            // Side -1 faces -X; all other pivots face outwards already.
            float outward=floor==4 && name.EndsWith("-1")?-1f:1f;
            float depth=floor==4?outward*.32f:0f;
            var leaf=Pane("MovingLeaf",pivot,new Vector3(0,height*.5f,depth),width,height,glass,true);
            var gate=pivot.gameObject.AddComponent<DepartmentArenaGate>();gate.Leaf=leaf;gate.LeafCollider=leaf.GetComponent<BoxCollider>();
            gate.ClosedLocalPosition=leaf.localPosition;gate.OpenOffset=Vector3.up*(height+.16f);gate.TravelSeconds=1f;
            float railHeight=floor==4?height*2+.18f:height+.18f;
            foreach(int side in new[]{-1,1})Box("GuideRail",pivot,new Vector3(side*(width*.5f+.09f),railHeight*.5f,depth),new Vector3(.12f,railHeight,.24f),metal,true);
            // Motor is beside the moving plane; its solid housing cannot intersect the leaf.
            Box("MotorHousing",pivot,new Vector3(0,height+.14f,depth+outward*.28f),new Vector3(width+.3f,.22f,.3f),metal,true);
            Box("SafetyBand",leaf,new Vector3(0,.15f-height*.5f,-.09f),new Vector3(width-.16f,.06f,.025f),accent,false);
            gates.Add(gate);
        }

        static void SlidingFarmGate(Transform pivot,float width,float height,float outward)
        {
            float depth=outward*.32f,travel=width+.16f;
            var leaf=Pane("MovingLeaf",pivot,new Vector3(0,height*.5f,depth),width,height,glass,true);
            var gate=pivot.gameObject.AddComponent<DepartmentArenaGate>();gate.Leaf=leaf;gate.LeafCollider=leaf.GetComponent<BoxCollider>();
            gate.ClosedLocalPosition=leaf.localPosition;gate.OpenOffset=Vector3.right*travel;gate.TravelSeconds=1.1f;
            // Full-width overhead track and end supports sit outside the swept glass volume.
            Box("SlidingTrack",pivot,new Vector3(travel*.5f,height+.16f,depth),new Vector3(width+travel+.28f,.18f,.22f),metal,true);
            foreach(float edge in new[]{-width*.5f-.16f,width*.5f+travel+.16f})
                Box("TrackEndSupport",pivot,new Vector3(edge,height*.5f,depth),new Vector3(.10f,height,.20f),metal,true);
            Box("SlidingMotor",pivot,new Vector3(travel*.5f,height+.33f,depth),new Vector3(.65f,.14f,.28f),metal,true);
            Box("SafetyBand",leaf,new Vector3(0,.15f-height*.5f,-outward*.09f),new Vector3(width-.16f,.06f,.025f),accent,false);
            gates.Add(gate);
        }

        static void PairedPitchGate(Transform pivot,float width,float height,float outward)
        {
            float half=width*.5f,depth=outward*.32f,travel=half+.12f;
            foreach(int side in new[]{-1,1})
            {
                // Two normal gate components share one doorway pivot; all locks wait for both.
                var leaf=Pane(side<0?"MovingLeafLeft":"MovingLeafRight",pivot,new Vector3(side*half*.5f,height*.5f,depth),half,height,glass,true);
                var gate=pivot.gameObject.AddComponent<DepartmentArenaGate>();gate.Leaf=leaf;gate.LeafCollider=leaf.GetComponent<BoxCollider>();
                gate.ClosedLocalPosition=leaf.localPosition;gate.OpenOffset=Vector3.right*(side*travel);gate.TravelSeconds=1.1f;
                Pane("PocketGlazing",pivot,new Vector3(side*(half+travel*.5f),height*.5f,0),travel,height,glass,true);
                Box("PocketEndSupport",pivot,new Vector3(side*(half+travel+.16f),height*.5f,depth),new Vector3(.10f,height,.20f),metal,true);
                Box("SafetyBand",leaf,new Vector3(0,.15f-height*.5f,-outward*.09f),new Vector3(half-.16f,.06f,.025f),accent,false);
                gates.Add(gate);
            }
            Box("PairedSlidingTrack",pivot,Vector3.zero,new Vector3(1,.18f,.22f),metal,true);
            Box("SlidingMotor",pivot,Vector3.zero,new Vector3(.65f,.14f,.28f),metal,true);
            FitPitchHeader(pivot);
        }

        // Derive the head and the two moving carriages from the actual door geometry.
        // Leave the central sight line to the nameplate and lift dial free of the motor.
        internal static void FitPitchHeader(Transform pivot)
        {
            var rail = pivot.Find("PairedSlidingTrack");
            var motor = pivot.Find("SlidingMotor");
            var finish = rail.GetComponent<MeshRenderer>().sharedMaterial;
            var posts = pivot.Cast<Transform>().Where(t => t.name == "PocketEndSupport").ToArray();
            if (posts.Length != 2) throw new InvalidDataException("Expected two pitch gate jambs");
            var left = pivot.Find("MovingLeafLeft");
            float top = left.GetComponent<BoxCollider>().size.y;
            const float hanger = .14f;
            float depth = left.localPosition.z;
            float span = posts.Max(t => Mathf.Abs(t.localPosition.x) + t.localScale.x * .5f) + .01f;
            foreach (var post in posts)
            {
                var size = post.localScale;
                size.y = top + hanger;
                post.localScale = size;
                post.localPosition = new Vector3(post.localPosition.x, size.y * .5f, depth);
            }
            rail.localScale = new Vector3(2 * span, .18f, .22f);
            rail.localPosition = new Vector3(0, top + hanger + rail.localScale.y * .5f, depth);
            motor.localPosition = new Vector3(.64f - span, top + hanger + rail.localScale.y + motor.localScale.y * .5f, depth);

            foreach (var leaf in new[] { left, pivot.Find("MovingLeafRight") })
            {
                float offset = leaf.GetComponent<BoxCollider>().size.x * .5f - .22f;
                foreach (int side in new[] { -1, 1 })
                {
                    string label = side < 0 ? "CarriageLeft" : "CarriageRight";
                    var position = new Vector3(side * offset, (top + hanger) * .5f, 0);
                    var part = leaf.Find(label);
                    if (part) part.localPosition = position;
                    else Box(label, leaf, position, new Vector3(.13f, hanger, .085f), finish, false);
                }
            }
        }

        static Transform Pane(string name,Transform parent,Vector3 at,float width,float height,Material surface,bool solid)
        {
            var p=new GameObject(name).transform;p.SetParent(parent,false);p.localPosition=at;
            Box("Glazing",p,Vector3.zero,new Vector3(width-.10f,height-.10f,.085f),surface,false);
            foreach(int side in new[]{-1,1})
            {
                Box("VerticalFrame",p,new Vector3(side*(width*.5f-.035f),0,0),new Vector3(.07f,height,.14f),metal,false);
                Box("HorizontalFrame",p,new Vector3(0,side*(height*.5f-.035f),0),new Vector3(width,.07f,.14f),metal,false);
            }
            float kick=floor==3?.36f:.16f;
            Box("KickPlate",p,new Vector3(0,(kick-height)*.5f,0),new Vector3(width,kick,.10f),metal,false);
            if(solid)p.gameObject.AddComponent<BoxCollider>().size=new Vector3(width,height,.14f);
            return p;
        }

        static GameObject Box(string name,Transform parent,Vector3 at,Vector3 size,Material material,bool solid)
        {
            if (!parent || !material) throw new InvalidOperationException("Arena part lacks a parent or material: " + name);
            var go=GameObject.CreatePrimitive(PrimitiveType.Cube);
            if (!go) throw new InvalidOperationException("Could not create arena part: " + name);
            go.name=name;go.transform.SetParent(parent,false);go.transform.localPosition=at;go.transform.localScale=size;
            if (!go.TryGetComponent<MeshRenderer>(out var renderer) || !go.TryGetComponent<MeshFilter>(out var filter) || !filter.sharedMesh)
                throw new InvalidOperationException("Arena part lacks its cube mesh: " + name);
            renderer.sharedMaterial=material;
            if (!go.TryGetComponent<BoxCollider>(out var collider)) throw new InvalidOperationException("Arena part lacks its box collider: " + name);
            if(!solid)UnityEngine.Object.DestroyImmediate(collider);
            return go;
        }

        static void CreateMaterials()
        {
            var shader=Shader.Find("Universal Render Pipeline/Lit");
            if(!shader || !shader.isSupported) throw new InvalidOperationException("Arena requires supported URP Lit");
            glass=new Material(shader){name="ArenaGlass_F"+floor};
            DepartmentWallMaterialBuilder.RequirePbr(glass, glass.name);
            foreach (string property in new[] { "_Surface", "_Blend", "_SrcBlend", "_DstBlend", "_ZWrite" })
                if (!glass.HasProperty(property)) throw new InvalidOperationException("Arena glass lacks " + property);
            glass.SetColor("_BaseColor",floor==3?new Color(.44f,.67f,.69f,.18f):new Color(.67f,.83f,.86f,.13f));
            glass.SetFloat("_Surface",1);glass.SetFloat("_Blend",0);glass.SetFloat("_SrcBlend",(float)UnityEngine.Rendering.BlendMode.SrcAlpha);glass.SetFloat("_DstBlend",(float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);glass.SetFloat("_ZWrite",0);glass.SetFloat("_Smoothness",.8f);glass.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");glass.renderQueue=3000;
            metal=new Material(shader){name="ArenaFrame_F"+floor};metal.SetColor("_BaseColor",floor==2?new Color(.32f,.25f,.17f):floor==3?new Color(.16f,.23f,.25f):new Color(.22f,.26f,.30f));metal.SetFloat("_Metallic",.65f);metal.SetFloat("_Smoothness",.55f);
            accent=new Material(shader){name="ArenaSafety_F"+floor};accent.SetColor("_BaseColor",floor==3?new Color(.9f,.53f,.12f):new Color(.55f,.72f,.73f));accent.SetFloat("_Metallic",.25f);
        }

        public static void PersistMaterials()
        {
            if (Application.isPlaying) throw new InvalidOperationException("Persist authored arena in Edit Mode only");
            var candidates = SceneManager.GetActiveScene().GetRootGameObjects().Where(go => go.name == RootName).ToArray();
            if (candidates.Length != 1) throw new InvalidOperationException("Expected one arena candidate in the active scene");
            // On a standalone save failure the reviewed candidate stays intact: retry skips assets already written.
            PersistMaterials(candidates[0], null);
            EditorSceneManager.MarkSceneDirty(candidates[0].scene);
        }

        static void PersistMaterials(GameObject authored, List<string> createdAssets)
        {
            DepartmentWallMaterialBuilder.RequireAuthoredMesh(authored, RootName);
            const string folder="Assets/Materials/DepartmentArenas";
            var materials = authored.GetComponentsInChildren<Renderer>(true).SelectMany(r => r.sharedMaterials).Distinct().ToArray();
            foreach (var material in materials)
            {
                if (!material) throw new InvalidOperationException("Arena candidate has an empty material slot");
                if (!AssetDatabase.Contains(material) || AssetDatabase.GetAssetPath(material).StartsWith(folder + "/", StringComparison.Ordinal))
                    DepartmentWallMaterialBuilder.RequirePbr(material, RootName);
            }
            if(!AssetDatabase.IsValidFolder(folder) && string.IsNullOrEmpty(AssetDatabase.CreateFolder("Assets/Materials","DepartmentArenas")))
                throw new InvalidOperationException("Could not create arena material folder: " + folder);
            foreach(var material in materials)
            {
                if(AssetDatabase.Contains(material))continue;
                string path=AssetDatabase.GenerateUniqueAssetPath(folder+"/"+material.name+".mat");AssetDatabase.CreateAsset(material,path);
                if (AssetDatabase.GetAssetPath(material) == path) createdAssets?.Add(path);
                if (AssetDatabase.LoadAssetAtPath<Material>(path) != material) throw new InvalidOperationException("Could not persist arena material: " + path);
                AssetDatabase.SaveAssetIfDirty(material);
            }
        }

        static T FindDirector<T>() where T : Component
        {
            var directors = root.gameObject.scene.GetRootGameObjects()
                .SelectMany(go => go.GetComponentsInChildren<T>(true)).Where(d => d.gameObject.activeInHierarchy).ToArray();
            if (directors.Length != 1) throw new InvalidOperationException("Expected one active " + typeof(T).Name + " in the arena scene");
            return directors[0];
        }
    }
}
#endif
