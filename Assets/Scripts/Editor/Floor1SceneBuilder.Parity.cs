using HowToVibeCoder.Core;
using System;
using System.Collections.Generic;
using System.Linq;
using HowToVibeCoder.Entities;
using HowToVibeCoder.VFX;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace HowToVibeCoder.Editor
{
    public static partial class Floor1SceneBuilder
    {
        private const float StairMidSignWidthScale = .72f;
        private const float SatinPlateThickness = .006f;

        static GameObject PlaceModel(Transform parent, string model, Vector3 pos, float yaw = 0,
            string folder = "Environment")
        {
            GameObject go = null;
            if (model == "reception_counter_aaa")
            {
                go = Floor1AAAUpgradeIngestor.TryInstantiateNormalized("f1_reception_desk.glb", parent, 1.12f);
                if (go != null) go.transform.localScale = new Vector3(1.18f, 1.0f, 1.05f);
            }
            if (go == null)
                go = TryInstantiateEditorGlb($"Assets/Models/{folder}/{model}.glb", parent);
            if (!go) throw new InvalidOperationException("Missing required model: " + model);
            go.transform.SetPositionAndRotation(pos, Quaternion.Euler(0,yaw,0));
            return go;
        }

        static GameObject PlaceStageProp(Transform parent, string prop, Vector3 position, float yaw = 0f)
        {
            return PlaceModel(parent, "f1_prop_" + prop, position, yaw, "Floor1_AAA/Props_Stage1");
        }

        static void BuildLiftPortals(Transform root, Dictionary<string, Material> mats, out Transform left, out Transform right)
        {
            left = right = null;
            Material marqueePrint = null;
            PlaceModel(root, "elevator_cabin_interior", new Vector3(0,0,-4)).transform.localScale = new Vector3(1,1.24f,1);
            foreach (int side in new[]{-1,1})
            {
                float yaw = side < 0 ? 180 : 0;
                Vector3 face = new Vector3(0,0, -4+side*4.5f);
                var facade = PlaceModel(root, "elevator_lobby_facade", face, yaw);
                // Keep the built-in mesh and both original maps. The backlit ink should
                // read through the glass rather than mirror individual lamp hotspots.
                foreach (var surface in facade.GetComponentsInChildren<MeshRenderer>())
                {
                    if (!surface.name.EndsWith("_marquee", StringComparison.Ordinal)) continue;
                    if (!marqueePrint)
                    {
                        var source = surface.sharedMaterial;
                        if (!source || !source.HasProperty("baseColorTexture") || !source.HasProperty("emissiveTexture"))
                            continue; // Keep the imported facade finish if it has no backlit texture pair.
                        var print = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                        print.SetTexture("_BaseMap", source.GetTexture("baseColorTexture"));
                        print.SetTexture("_EmissionMap", source.GetTexture("emissiveTexture"));
                        print.SetColor("_EmissionColor", new Color(1.9f, 1.9f, 1.9f));
                        print.SetFloat("_Smoothness", .19f);
                        print.SetFloat("_SpecularHighlights", 0);
                        print.EnableKeyword("_SPECULARHIGHLIGHTS_OFF");
                        print.EnableKeyword("_EMISSION");
                        marqueePrint = SaveGeneratedMat("LiftBacklitMarqueeInk", print);
                    }
                    surface.sharedMaterial = marqueePrint;
                }
                var medallion = PlaceModel(root, "elevator_floor_medallion", face + new Vector3(0, side < 0 ? .0002f : .008f, side * 2.34f), yaw);
                if (side < 0)
                {
                    medallion.transform.localScale = new Vector3(1f, .025f, 1f);
                    var center = medallion.transform.position;
                    CreatePointLight(root, "NorthLift_SoftKey", center + new Vector3(-1.3f, 2.65f, -1.9f), new Color(.56f,.74f,1), 2.2f, 4.8f);
                    CreatePointLight(root, "NorthLift_CoolRim", center + new Vector3(1.35f, 2.05f, .9f), new Color(.59f,.76f,1f), 3.6f, 3.5f);
                    CreatePointLight(root, "NorthLift_AmberRim", center + new Vector3(-1.25f, 1.5f, .85f), Color.white, 2.7f, 3.2f, 2750);
                }
                foreach(int leaf in new[]{-1,1})
                {
                    var door=PlaceModel(root,"elevator_door_leaf",face+new Vector3(.603f*leaf,1.264f,side*.105f),yaw);
                    door.AddComponent<BoxCollider>().size = new Vector3(1.204f, 2.496f, .103f);
                    if(side>0) door.name=leaf<0?"SouthLeafLeft":"SouthLeafRight";
                    if(side<0 && leaf<0) left=door.transform;
                    if(side<0 && leaf>0) right=door.transform;
                }
                Vector3 panelPos=face+new Vector3(side*1.82f,1.38f,side*.374f);
                var panel = PlaceModel(root,"prop_elevator_panel_broken",panelPos,yaw);
                var fixedPanel = PlaceModel(root,"prop_elevator_panel_fixed",panelPos,yaw);
                var station=new GameObject("ElevatorCallStation");
                station.transform.SetParent(root,false);
                station.transform.position=panelPos;
                station.AddComponent<BoxCollider>().size=new Vector3(.46f,.72f,.3f);
                if (side < 0) station.AddComponent<InteractableStation>().Kind=StationKind.NorthElevatorPanel;
                VolumetricLightningVFX.AttachContinuousArc(panel.transform,new Vector3(-.035f,-.205f,.036f),new Vector3(.028f,-.16f,.031f),.022f,2);
                var state=station.AddComponent<FloorFixtureState>();
                state.Before=panel; state.After=fixedPanel; fixedPanel.SetActive(false);
                var cabin=PlaceModel(root,"prop_elevator_cabin_panel",new Vector3(1.52f,1.38f,-4+side*4.166f),180-yaw);
                cabin.AddComponent<BoxCollider>().size=new Vector3(.29f,.55f,.12f);
                if (side < 0)
                {
                    cabin.name = "NorthElevatorCabinPanel";
                    cabin.AddComponent<InteractableStation>().Kind = StationKind.NorthElevatorCabinEscape;
                }
                if (side < 0)
                {
                    foreach (float x in new[] { -2.82f, -1.49f, 1.49f, 2.82f })
                    {
                        float depth = Mathf.Abs(x) > 2 ? .97f : .87f;
                        var light = CreatePointLight(root, "PilasterGrazingLight", face + new Vector3(x, .28f, -depth),
                            new Color32(77, 179, 247, 255), 4.4f, 5.5f);
                        light.type = LightType.Spot;
                        light.spotAngle = 78f;
                        light.innerSpotAngle = 21f;
                        light.transform.rotation = Quaternion.LookRotation(new Vector3(0, 1, .07f), Vector3.forward);
                    }
                    CreatePointLight(root, "CabinThresholdSpill", face + new Vector3(.12f, 1.96f, 1.04f),
                        new Color(.08f,.65f,1f), 22f, 7.4f);
                }
                else CreatePointLight(root, "CabinLight", face + new Vector3(0, 2.7f, -1.5f), Color.white, 5, 7, 2950);
                float length = side < 0 ? 12.30f : 11.16f;
                foreach(int edge in new[]{-1,1})
                    foreach(float margin in new[]{2.18f,2.32f})
                        CreateBoxMesh(root,"RunnerGoldInlay",new Vector3(edge*margin,.029f,side<0?-18.35f:9.78f),
                            new Vector3(margin>2.2f?.055f:.022f,.004f,length),mats["letter_brass"],false);
            }
        }

        static void FurnishParity(Transform parent, Floor1LayoutDto layout, Dictionary<string,Material> mats)
        {
            PlaceStageProp(parent, "phone_booth", new Vector3(28.7f, .02f, -5.7f), -25f);
            PlaceStageProp(parent, "lounge_sofa", new Vector3(28.25f, .02f, 2.95f), 155f);
            PlaceStageProp(parent, "coffee_table", new Vector3(28.82f, .02f, 1.73f), 155f);
            PlaceStageProp(parent, "lounge_sofa", new Vector3(-32.2f, .02f, 3.4f), -140f);
            PlaceStageProp(parent, "coffee_table", new Vector3(-33.07f, .02f, 2.37f), -140f);
            PlaceModel(parent,"prop_coat_rack",new Vector3(5.77f,0,15.84f),192);
            PlaceModel(parent,"prop_concrete_plant",new Vector3(2.74f,0,15.62f),25);
            PlaceModel(parent,"prop_concrete_plant",new Vector3(-2.6f,0,14.96f),140);
            PlaceModel(parent,"prop_wall_art",new Vector3(-4.54f,2.45f,-1.75f),-90);
            SpawnStationLandmark(parent,"WestServerRack","prop_server_rack",new Vector3(-22.5f,0,-12.5f),180,new Vector3(.94f,2.05f,.92f),mats["brushed_steel"],StationKind.ServerRack);
            SpawnStationLandmark(parent,"ServerRack","prop_server_rack",new Vector3(12.85f,0,-12.8f),180,new Vector3(.94f,2.05f,.92f),mats["brushed_steel"],StationKind.ServerRack);
            SpawnStationLandmark(parent,"EastLineRack","prop_server_rack",new Vector3(12.2f,0,1.4f),0,new Vector3(.94f,2.05f,.92f),mats["brushed_steel"],StationKind.ServerRack);
            SpawnStationLandmark(parent,"WestLineRack","prop_server_rack",new Vector3(-12.2f,0,1.4f),0,new Vector3(.94f,2.05f,.92f),mats["brushed_steel"],StationKind.ServerRack);
            BuildBuffetAlcove(parent, mats);
            PlaceModel(parent,"prop_server_rack",new Vector3(14.45f,.02f,-16.51f),180);
            PlaceModel(parent,"prop_server_rack",new Vector3(15.53f,.02f,-16.51f),180);
            PlaceModel(parent,"prop_extinguisher",new Vector3(-3.56f,0,-8.84f),180);
            PlaceModel(parent,"prop_concrete_plant",new Vector3(9.04f,0,11.35f));
            PlaceModel(parent,"prop_ficus_tree",new Vector3(-12.15f,0,-16.99f),15);
            PlaceModel(parent,"prop_extinguisher",new Vector3(13.14f,0,1.75f));
            PlaceModel(parent, "prop_server_cart", new Vector3(-21.53f, .021f, -12.4f), 9);
            foreach (float x in new[] { -5.30f, 5.30f })
                PlaceModel(parent, "prop_concrete_plant", new Vector3(x, 0, -9.55f), x * 7);
            // West meeting table was removed to keep the panoramic skyline unobstructed — do not spawn orphaned tabletop props.
            PlaceModel(parent,"prop_node_modules_crate",new Vector3(-22.9f,0,-11.55f));
            var slotHead = PlaceModel(parent,"char_hr_veronika_slot_head",new Vector3(-2.20f,1.10f,14.48f),180,"Characters");
            if (LevelDesignStageConfig.HideAllCharacters && slotHead != null) slotHead.SetActive(false);
            var slotLever = PlaceModel(parent,"char_hr_veronika_slot_lever",new Vector3(-2.53f,1.10f,14.48f),180,"Characters");
            if (LevelDesignStageConfig.HideAllCharacters && slotLever != null) slotLever.SetActive(false);
            foreach(var bench in layout.benchIslandSpines)
            {
                var center=ToV3(bench.center);float span=bench.spanWidth;
                float lightWidth=Mathf.Max(1.9f,span-.35f);
                CreateBoxMesh(parent,"BenchWalnutSpine",center+Vector3.up*.69f,new Vector3(span,1.38f,.11f),mats["dark_walnut"],false);
                CreateBoxMesh(parent,"BenchBrassCap",center+Vector3.up*1.38f,new Vector3(span+.06f,.05f,.14f),mats["architectural_bronze"],false);
                CreateBoxMesh(parent,"BenchPrivacyGlass",center+Vector3.up*1.535f,new Vector3(span-.12f,.27f,.04f),mats["glass"],false);
                CreateBoxMesh(parent,"BenchBrassRail",center+Vector3.up*1.685f,new Vector3(span+.06f,.032f,.07f),mats["architectural_bronze"],false);
                foreach (float px in new[] { -(span * 0.5f - 0.015f), 0f, (span * 0.5f - 0.015f) })
                    CreateBoxMesh(parent,"BenchBrassPost",center+new Vector3(px,1.535f,0f),new Vector3(.048f,.30f,.068f),mats["architectural_bronze"],false);
                var light=center+Vector3.up*bench.lightY;
                CreateBoxMesh(parent,"LinearPendant",light,new Vector3(lightWidth,.12f,.22f),mats["dark_walnut"],false);
                Area(parent, "Desk pendant wash", light + Vector3.down * .12f, Vector3.down,
                    new Vector2(lightWidth - .09f, .55f), WarmStrip, 13.5f);
                // Cross-light the aisle side of people and monitor housings. The baked strip
                // supplies the broad downlight; this oblique lobe keeps moving faces readable.
                var aisle = CreatePointLight(parent, "Pendant aisle wash", light + Vector3.down * .22f,
                    new Color32(246, 228, 206, 255), 12f, 10.5f, scaleForScene: false);
                aisle.type = LightType.Spot;
                aisle.spotAngle = 105f;
                aisle.innerSpotAngle = 48f;
                aisle.transform.rotation = Quaternion.LookRotation(new Vector3(0, -.72f, -1f));
                CreateBoxMesh(parent,"LinearDiffuser",light-Vector3.up*.066f,new Vector3(lightWidth-.09f,.018f,.16f),mats["pendant_opal"],false);
                foreach(int side in new[]{-1,1})
                {
                    float drop=layout.bounds.ceilingHeight-bench.lightY;
                    CreateBoxMesh(parent,"SuspensionCable",light+new Vector3(side*lightWidth*.38f,drop*.5f,0),new Vector3(.019f,drop,.019f),mats["brushed_steel"],false);
                }
            }
            for (int i = 0; i < layout.galleyDesks.Length; i++)
            {
                Vector3 desk = ToV3(layout.galleyDesks[i].deskPosition);
                BuildBankerLamp(parent, desk + new Vector3(.745f, .75f, .035f));
            }
            foreach(var p in new[]{new Vector3(-4.54f,2.35f,-4.25f),new Vector3(-14.80f,2.30f,19.84f)})
            {
                bool option=p.z<0; float yaw=p.x>-5?-90:180;
                PlaceModel(parent,"prop_poster_frame",p,yaw);
                BuildSign(parent,option?"decal_poster_option":"decal_poster_moscow_city",option?"РАБОТАЕМ\nЗА ОПЦИОН":"ТЕХНО-СИТИ",p+Quaternion.Euler(0,yaw,0)*Vector3.forward*.037f,yaw+180,.8f,1.10f,mats);
            }
        }

        static Material GateLensMaterial(bool open)
        {
            string path = $"{MaterialsDir}/ScudLens_{(open ? "Green" : "Red")}.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat) return mat;
            mat = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
            mat.SetColor("_BaseColor", open ? new Color(.08f, 1f, .32f) : new Color(1f, .07f, .02f));
            AssetDatabase.CreateAsset(mat, path);
            return mat;
        }

        static void BuildQuarantine(Transform parent, Floor1LayoutDto layout, Dictionary<string, Material> mats)
        {
            var bandMaterial = GetOrCreateAtriumFrostedBandMaterial();
            foreach (QuarantineZone zone in Enum.GetValues(typeof(QuarantineZone)))
            {
                var root = new GameObject(zone + "QuarantineGate");
                root.transform.SetParent(parent, false);
                var gate = root.AddComponent<QuarantineGateController>();
                gate.Zone = zone;
                var leaves = new List<Transform>();
                var lights = new List<Light>();
                var clearedSigns = new List<GameObject>();

                void Leaf(Vector3 foot, float width, float height, float yaw, bool addSign)
                {
                    Vector3 center = foot + Vector3.up * (height * .5f);
                    var pane = CreateBoxMesh(root.transform, "GlassLeaf", center, new Vector3(width, height, .1f), mats["glass"], true);
                    pane.transform.rotation = Quaternion.Euler(0, yaw, 0);
                    // Frame each sliding security door leaf from floor to lintel so it reads as a solid architectural airlock door
                    BuildAtriumGlazingFrame(pane.transform, mats["plaque"], mats["letter_brass"], bandMaterial, mats["brushed_steel"]);
                    leaves.Add(pane.transform);
                    var lintelCenter = foot + Vector3.up * (height + .08f);
                    var header = CreateBoxMesh(root.transform, "BronzeLintel", lintelCenter,
                        new Vector3(width, .16f, .24f), mats["architectural_bronze"], false);
                    header.transform.rotation = pane.transform.rotation;
                    var lamp = CreatePointLight(root.transform, "Interlock", lintelCenter, Color.red, 2, 3);
                    var lens = CreateBoxMesh(lamp.transform, "StatusLens", lamp.transform.position,
                        new Vector3(.38f, .046f, .252f), GateLensMaterial(false), false);
                    lens.transform.rotation = header.transform.rotation;
                    lights.Add(lamp);
                    if (!addSign) return;
                    float angle=yaw+180;
                    var sign=ArchPlate(root.transform,"tech_section_gate","ТЕХ. ЧАСТЬ\nДОСТУП СБ",
                        center+Quaternion.Euler(0,angle,0)*Vector3.back*.155f,angle,.72f,.22f,mats);
                    sign.transform.SetParent(pane.transform,true);
                }

                if (layout.quarantineGates != null)
                {
                    foreach (var bay in layout.quarantineGates)
                    {
                        Vector3 pos = ToV3(bay.position);
                        var bayZone = !bay.alignedAlongZ ? QuarantineZone.North :
                            pos.x < 0 ? QuarantineZone.West : QuarantineZone.East;
                        if (bayZone == zone) Leaf(pos, bay.clearWidth + .08f, bay.height, bay.alignedAlongZ ? 90 : 0, false);
                    }
                }

                // Seal the two North Technical Section approaches alongside the elevator core & wing flanks.
                if (zone == QuarantineZone.North)
                foreach (int side in new[] { -1, 1 })
                {
                    Leaf(new Vector3(side * 7.05f, 0, -7.4f), 5.2f, 3.2f, 0, addSign: true);
                    Leaf(new Vector3(side * 12f, 0, -7.4f), 4.8f, 3.2f, 0, addSign: false);
                    var glazing = CreateBoxMesh(root.transform, "AtriumGlazing", new Vector3(side * 26.2f, 2.4f, -7.4f),
                        new Vector3(23.6f, 4.8f, .14f), mats["glass"], true);
                    // The individual breakable panes carry their own film; only the frame survives a break.
                    BuildAtriumGlazingFrame(glazing.transform, mats["plaque"], mats["letter_brass"], null, mats["brushed_steel"]);
                    glazing.GetComponent<Renderer>().enabled = false;
                    glazing.GetComponent<Collider>().enabled = false;
                    const float pitch = 23.6f / 8f;
                    for (int bay = 0; bay < 8; bay++)
                        InstallGlass(root.transform, $"AtriumPane_{side}_{bay}", new Vector3(side * 26.2f - 11.8f + (bay + .5f) * pitch, 2.4f, -7.4f),
                            pitch - .10f, 4.48f, 0, mats, bandMaterial);
                }

                gate.Leaves = leaves.ToArray();
                gate.StatusLights = lights.ToArray();
                gate.LockedLens = GateLensMaterial(false);
                gate.OpenLens = GateLensMaterial(true);
                gate.ClearedSigns = clearedSigns.ToArray();

            }

            BuildZoneArchPlaques(parent, mats);
        }

        [MenuItem("HowToVibeCoder/Apply Sprint 2 Scene Updates (No Rebake)")]
        public static void ApplySprint2SceneUpdates()
        {
            MuteBatchAudio();

            Debug.Log("[Sprint2Scene] Opening Floor1_Entropic.unity for Sprint 2 level logic updates (no lightmap rebake)...");
            var layout = LoadFloor1Layout();
            GameAssetRegistryBuilder.RebuildRegistry();

            var scene = UnityEditor.SceneManagement.EditorSceneManager.OpenScene(ScenePath, UnityEditor.SceneManagement.OpenSceneMode.Single);
            if (!scene.IsValid()) throw new InvalidOperationException("Failed to open " + ScenePath);

            ApplySprint2Layout(scene, layout);
            UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(scene);
            if (!UnityEditor.SceneManagement.EditorSceneManager.SaveScene(scene, ScenePath))
                throw new System.IO.IOException("Failed to save " + ScenePath);
            AssetDatabase.SaveAssets();
        }

        // Both a complete build and an in-place refresh must include the same entrance geometry.
        private static void ApplySprint2Layout(UnityEngine.SceneManagement.Scene scene, Floor1LayoutDto layout)
        {
            var propsRoot = GameObject.Find("Floor1_Props_And_Stations");
            if (propsRoot == null) throw new InvalidOperationException("Missing Floor1_Props_And_Stations");

            // 1. Remove old gates, plaques, entrance facade & stairwell structures, then rebuild North Tech airlock + Ground Broken Hall + Tech Stairs + Solid 2026 Office Entrance Wall
            string[] toRemove = { "WestQuarantineGate", "EastQuarantineGate", "NorthQuarantineGate", "Floor1_ZoneArchPlaques", "Floor1_OfficeEntranceFacade", "Floor1_GroundHallAndTechStairs", "Floor1_SplitFloorWithStairwell" };
            foreach (var name in toRemove)
            {
                foreach (var go in UnityEngine.Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                {
                    if (go != null && go.name == name)
                    {
                        UnityEngine.Object.DestroyImmediate(go.gameObject);
                    }
                }
            }

            var mats = CreateArchitecturalMaterials();
            BuildQuarantine(propsRoot.transform, layout, mats);
            BuildGroundHallAndTechStairs(propsRoot.transform, mats);
            BuildOfficeEntranceFacade(propsRoot.transform, mats);
            FinishArchHardware(mats, layout);

            // 2. Place the iconic Entrance Claude diorama (BOTH Claudes as built!) right outside the solid 2026 office entrance door on Floor 1
            var kyc = GameObject.Find("KYC_Barricade_Setpiece");
            if (kyc != null)
            {
                kyc.transform.SetPositionAndRotation(new Vector3(3.15f, 0f, 3.65f), Quaternion.Euler(0f, 212f, 0f));
                foreach (var child in kyc.GetComponentsInChildren<Transform>(true))
                {
                    if (child != null && child.name.IndexOf("VoxelGuard", StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        child.gameObject.SetActive(!LevelDesignStageConfig.HideAllCharacters);
                    }
                }
                if (kyc.GetComponent<EntranceClaudeReaction>() == null)
                    kyc.AddComponent<EntranceClaudeReaction>();
                kyc.SetActive(!LevelDesignStageConfig.HideAllCharacters);
                EditorUtility.SetDirty(kyc);
            }

            // 2b. Move Player spawn to Ground Floor wrecked street entry hall (Y=-3.75m, facing broken elevator & tech stairs!)
            var playerObj = UnityEngine.Object.FindFirstObjectByType<HowToVibeCoder.Player.PlayerFPSController>();
            if (playerObj != null)
            {
                playerObj.transform.SetPositionAndRotation(HowToVibeCoder.Player.PlayerFPSController.LobbyRespawn, Quaternion.Euler(0f, 84f, 0f));
                EditorUtility.SetDirty(playerObj.gameObject);
            }

            var macbook = GameObject.Find("MacBook_WiFi_BaitDesk");
            if (macbook != null)
            {
                macbook.transform.position = new Vector3(-12.4f, 0f, 7.7f);
                EditorUtility.SetDirty(macbook);
            }
            var macGlow = GameObject.Find("Accent_MacBookBaitGlow");
            if (macGlow != null)
            {
                macGlow.transform.position = new Vector3(-12.4f, 1.45f, 7.7f);
                EditorUtility.SetDirty(macGlow);
            }

            // 3. Ensure BossIntroCutsceneController is wired on GameSystems with AutoSyncWithBossState=true
            var sys = GameObject.Find("GameSystems");
            if (sys != null)
            {
                var cs = sys.GetComponent<BossIntroCutsceneController>();
                if (cs == null) cs = sys.AddComponent<BossIntroCutsceneController>();
                cs.AutoSyncWithBossState = true;
                EditorUtility.SetDirty(sys);
            }

            // Runtime caches a Collider on each leaf itself and changes a child lens on each lamp.
            var gates = scene.GetRootGameObjects().SelectMany(go => go.GetComponentsInChildren<QuarantineGateController>(true)).ToArray();
            foreach (QuarantineZone zone in Enum.GetValues(typeof(QuarantineZone)))
            {
                var matching = gates.Where(candidate => candidate.Zone == zone).ToArray();
                if (matching.Length != 1)
                    throw new InvalidOperationException($"Floor 1: expected one {zone} quarantine controller, found {matching.Length}.");
                var gate = matching[0];
                if (gate.Leaves == null || gate.Leaves.Length == 0 || gate.StatusLights == null ||
                    gate.StatusLights.Length != gate.Leaves.Length || !gate.LockedLens || !gate.OpenLens)
                    throw new InvalidOperationException($"Floor 1: incomplete {zone} quarantine interlock.");
                for (int i = 0; i < gate.Leaves.Length; i++)
                {
                    var leaf = gate.Leaves[i];
                    var lamp = gate.StatusLights[i];
                    if (!leaf || !leaf.TryGetComponent<Collider>(out var solid) || !solid.enabled || solid.isTrigger ||
                        !lamp || !lamp.GetComponentInChildren<MeshRenderer>())
                        throw new InvalidOperationException($"Floor 1: missing solid leaf or status lens at {zone} interlock {i}.");
                }
            }

            ApplyLobbyPolish(scene);
            SceneShadowBudget.Apply(1);

            Debug.Log($"[Sprint2Scene] Rebuilt {gates.Length} quarantine zones; KYC at entrance: {(kyc ? kyc.transform.position.ToString() : "MISSING")}.");
        }

        // The shelf projects towards the visitor. Keep its top clear for the
        // actual exhibition frog; the old full-height box swallowed its E ray.
        internal static void FitReceptionCounter(GameObject booth)
        {
            var boxes = booth.GetComponents<BoxCollider>();
            if (boxes.Length > 2) throw new System.InvalidOperationException("Unexpected reception collision.");
            var face = boxes.Length > 0 ? boxes[0] : booth.AddComponent<BoxCollider>();
            var desk = boxes.Length > 1 ? boxes[1] : booth.AddComponent<BoxCollider>();
            face.center = new Vector3(0f, 1.55f, -.20f);
            face.size = new Vector3(3.6f, .91f, .55f);
            desk.center = new Vector3(0f, .535f, .01f);
            desk.size = new Vector3(3.6f, 1.12f, 1.0f);
        }

        // Shared by full builds and in-place patches, after the lift and reception hardware exist.
        internal static void ApplyLobbyPolish(Scene scene)
        {
            DressReception(scene);
            PolishCorridorAndStairwell(scene);
            Floor1StairLanding.Fit(scene);

            // Reuse the installed fixtures. Short pools leave a dark return between wall bays;
            // neither exposure nor the sign materials need to change to bring out the metal.
            foreach (var root in scene.GetRootGameObjects())
            foreach (var light in root.GetComponentsInChildren<Light>(true))
            {
                switch (light.name)
                {
                    case "SconceDownBeam":
                        SetFixtureLight(light, .62f, 1.85f, 3050f);
                        break;
                    case "SconceUpBeam":
                        SetFixtureLight(light, .38f, 1.35f, 3050f);
                        break;
                    case "SconceGlow":
                        SetFixtureLight(light, .17f, 1.4f, 3050f);
                        break;
                    case "HallWash":
                        SetFixtureLight(light, 1.2f, 4.6f, 3650f);
                        break;
                    case "RecessedDownlight":
                        SetFixtureLight(light, 1.15f, 4.3f, 3450f);
                        break;
                    case "StairWallWash":
                    case "LandingWash":
                        SetFixtureLight(light, .85f, 3.2f, 3500f);
                        break;
                    case "WallSconceLight_-1":
                    case "WallSconceLight_1":
                    case "EntranceSconceLight_L":
                    case "EntranceSconceLight_R":
                        SetFixtureLight(light, .52f, 2.15f, 3100f);
                        break;
                    case "FoyerEntrance_KeyL":
                    case "FoyerEntrance_KeyR":
                        SetFixtureLight(light, 1.6f, 5.2f, 3700f);
                        break;
                    case "StreetGlazingFill":
                        SetFixtureLight(light, .95f, 3.8f, 6100f);
                        break;
                    case "LiftPortalFill":
                        // Rake across the steel leaves below the indicator, away from the call plate.
                        SetFixtureLight(light, .86f, 2.9f, 5300f);
                        light.spotAngle = 64f;
                        light.innerSpotAngle = 32f;
                        var leafTarget = new Vector3(2.02f, -2.55f, -1.68f);
                        light.transform.localRotation = Quaternion.LookRotation(leafTarget - light.transform.localPosition);
                        break;
                }
            }
        }

        private static void SetFixtureLight(Light light, float intensity, float range, float kelvin)
        {
            light.intensity = intensity;
            light.range = range;
            light.useColorTemperature = true;
            light.colorTemperature = kelvin;
            light.color = Color.white;
        }

        private static void PolishCorridorAndStairwell(Scene scene)
        {
            var props = scene.GetRootGameObjects().Single(go => go.name == "Floor1_Props_And_Stations");
            var hall = RequireChild(props.transform, "Floor1_GroundHallAndTechStairs");
            FitStairGuardCapJoints(hall);
            var brass = LobbyFinish("SatinBrass");
            var steel = LobbyFinish("BrushedMetal");
            var rubber = RequireChild(hall, "MaintenanceMat").GetComponent<Renderer>().sharedMaterial;
            Mesh stripeMesh = null;
            foreach (Transform item in hall)
            {
                switch (item.name)
                {
                    case "BeltStripe":
                        // Shear the old rectangular print inside the ribbon height. Both faces
                        // are inked; the original direct child still disappears on lift repair.
                        var filter = item.GetComponent<MeshFilter>();
                        if (!filter.sharedMesh.name.StartsWith("BiasCutTapeStripe", StringComparison.Ordinal))
                        {
                            if (!stripeMesh)
                            {
                                stripeMesh = UnityEngine.Object.Instantiate(filter.sharedMesh);
                                stripeMesh.name = "BiasCutTapeStripe";
                                var vertices = stripeMesh.vertices;
                                for (int i = 0; i < vertices.Length; i++)
                                    vertices[i].z += vertices[i].y * .70f;
                                stripeMesh.vertices = vertices;
                                stripeMesh.RecalculateNormals();
                                stripeMesh.RecalculateBounds();
                            }
                            filter.sharedMesh = stripeMesh;
                        }
                        var position = item.localPosition;
                        position.x = .46f;
                        item.localPosition = position;
                        item.localScale = new Vector3(.015f, .074f, .065f);
                        break;
                    case "f1_prop_safety_cone":
                        // Molded traction pads sit on the square foot, inside the GLB bounds.
                        if (!item.Find("TreadPad"))
                            foreach (float x in new[] { -.10f, .10f })
                                foreach (float z in new[] { -.10f, .10f })
                                    FixtureBox(item, "TreadPad", new Vector3(x, .033f, z),
                                        new Vector3(.048f, .004f, .014f), rubber);
                        break;
                    case "f1_prop_aframe_repair":
                        // Paired folding stays, below the imported caution pictograms.
                        if (!item.Find("FoldingStay"))
                            foreach (float x in new[] { -.128f, .128f })
                                FixtureBox(item, "FoldingStay", new Vector3(x, .18f, 0f),
                                    new Vector3(.012f, .014f, .276f), steel);
                        break;
                    case "prop_ficus_tree":
                        if (!item.Find("WaterGaugeTube"))
                        {
                            // Between the pebbles and inside the fluted pot, not in the walkway.
                            FixtureBox(item, "WaterGaugeTube", new Vector3(.22f, .588f, .13f),
                                new Vector3(.018f, .13f, .014f), steel);
                            FixtureBox(item, "WaterGaugeFloat", new Vector3(.22f, .643f, .14f),
                                new Vector3(.011f, .017f, .007f), LobbyFinish("BookSage"));
                        }
                        break;
                }
            }

            if (hall.Find("StairHallFinish")) return;
            var finish = new GameObject("StairHallFinish").transform;
            finish.SetParent(hall, false);
            try
            {
                // Cap the existing returns individually, never across the stair or lift openings.
                foreach (Transform skirt in hall)
                {
                    if (skirt.name != "DividerSkirt" && skirt.name != "LiftSkirtLeft" &&
                        skirt.name != "LiftSkirtRight" && skirt.name != "PerimeterSkirt") continue;
                    var size = skirt.localScale;
                    var top = skirt.localPosition + Vector3.up * (size.y * .5f + .004f);
                    FixtureBox(finish, "SkirtingCap", top, new Vector3(size.x, .008f, size.z), brass);
                }
                BuildShiftNoticeboard(finish, brass);
            }
            catch
            {
                UnityEngine.Object.DestroyImmediate(finish.gameObject);
                throw;
            }
        }

        private static void FitStairGuardCapJoints(Transform hall)
        {
            // These wall and cap meshes are axis-aligned unit cubes under the same hall root.
            Bounds Wall(string side)
            {
                var wall = RequireChild(hall, "Floor1_StairGuard_" + side);
                return new Bounds(wall.localPosition, wall.localScale);
            }

            var south = Wall("South");
            var west = Wall("West");
            var east = Wall("East");
            var cross = RequireChild(hall, "Floor1_StairGuard_RailTopS");
            var left = RequireChild(hall, "Floor1_StairGuard_RailTopW");
            var right = RequireChild(hall, "Floor1_StairGuard_RailTopE");
            float startX = west.center.x - left.localScale.x * .5f;
            float endX = east.center.x + right.localScale.x * .5f;
            cross.localScale = new Vector3(endX - startX, cross.localScale.y, cross.localScale.z);
            cross.localPosition = new Vector3((startX + endX) * .5f, south.max.y + cross.localScale.y * .5f, south.center.z);

            // The cross-piece owns both corners. Butt each return to its inside face,
            // keeping the open ends at their own parapets, clear of the stair exit.
            float jointZ = south.center.z - cross.localScale.z * .5f;
            void FitReturn(Transform cap, Bounds wall)
            {
                float overhang = (cap.localScale.x - wall.size.x) * .5f;
                float openEndZ = wall.min.z - overhang;
                if (!south.Intersects(wall) || Mathf.Abs(wall.max.y - south.max.y) > .001f ||
                    overhang < 0f || openEndZ >= jointZ)
                    throw new InvalidOperationException($"Floor 1: {cap.name} has no level, supported corner joint.");

                cap.localScale = new Vector3(cap.localScale.x, cross.localScale.y, jointZ - openEndZ);
                cap.localPosition = new Vector3(wall.center.x, wall.max.y + cap.localScale.y * .5f, (openEndZ + jointZ) * .5f);
            }
            FitReturn(left, west);
            FitReturn(right, east);
        }

        private static Material LobbyFinish(string name) =>
            AssetDatabase.LoadAssetAtPath<Material>($"Assets/Materials/PBR_2026/PBR_{name}.mat") ??
            throw new InvalidOperationException("Missing Floor 1 lobby finish: " + name);

        private static void BuildShiftNoticeboard(Transform parent, Material brass)
        {
            // Opposite the stair entrance, on a blank north-wall bay between its bronze fins.
            var board = FixtureRoot(parent, "ShiftCorkboard",
                parent.TransformPoint(new Vector3(-5.18f, -2.13f, -5.26f)), parent.forward);
            var texture = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Art/UI/contracts_corkboard.png");
            if (!texture) throw new InvalidOperationException("Missing contracts cork texture.");
            // Sample just the actual cork grain; the UI artwork's bezel and pin never appear.
            var cork = new Material(LobbyFinish("KraftCardboard")) { name = "ShiftBoardCork" };
            cork.SetTexture("_BaseMap", texture);
            cork.SetTextureScale("_BaseMap", new Vector2(.42f, .45f));
            cork.SetTextureOffset("_BaseMap", new Vector2(.35f, .27f));
            cork.SetColor("_BaseColor", Color.white);
            FixtureBox(board, "WalnutFrame", new Vector3(0f, 0f, .022f),
                new Vector3(.99f, .66f, .044f), LobbyFinish("WalnutWood"));
            FixtureBox(board, "CorkInfill", new Vector3(0f, 0f, .044f),
                new Vector3(.95f, .62f, .014f), cork);

            var paper = LobbyFinish("A4Paper");
            var ink = LobbyFinish("BookNavy");
            var stickyPaper = LobbyFinish("BookOchre");
            var roster = FixtureRoot(board, "ShiftRoster", board.TransformPoint(new Vector3(-.20f, .005f, .053f)), board.forward);
            roster.localRotation = Quaternion.Euler(0, 0, 3f);
            FixtureBox(roster, "RosterSheet", Vector3.zero, new Vector3(.24f, .34f, .002f), paper);
            FixtureBox(roster, "Header", new Vector3(-.027f, .11f, .002f), new Vector3(.14f, .014f, .001f), ink);
            for (int i = 0; i < 4; i++)
                FixtureBox(roster, "ShiftRow", new Vector3(0f, .055f - i * .041f, .002f),
                    new Vector3(.19f, .004f, .001f), ink);
            FixtureBox(roster, "CurrentShiftTab", new Vector3(.105f, .014f, .003f), new Vector3(.052f, .025f, .0015f), stickyPaper);
            FixtureBox(roster, "PaperClip", new Vector3(.048f, .16f, .005f), new Vector3(.034f, .021f, .008f), brass);
            var workOrder = FixtureRoot(board, "WorkOrder", board.TransformPoint(new Vector3(.132f, .052f, .054f)), board.forward);
            workOrder.localRotation = Quaternion.Euler(0, 0, -4f);
            FixtureBox(workOrder, "MemoSheet", Vector3.zero, new Vector3(.23f, .16f, .002f), paper);
            FixtureBox(workOrder, "MemoClip", new Vector3(-.056f, .071f, .005f), new Vector3(.031f, .018f, .008f), brass);
            FixtureBox(workOrder, "FollowUpSticky", new Vector3(.085f, -.076f, .003f),
                new Vector3(.084f, .085f, .003f), stickyPaper);
        }

        internal static void BuildGroundHallAndTechStairs(Transform parent, Dictionary<string, Material> mats)
        {
            // 1. Cut an exact clean stairwell opening X=[-6.8..-3.2], Z=[0.6..4.8] out of Floor 1 MarbleFloor so the player
            //    physically walks UP real concrete service stairs from the Ground Floor wrecked street hall (Y=-3.80) to Floor 1 (Y=0.00)!
            var origFloor = GameObject.Find("MarbleFloor");
            if (origFloor != null) origFloor.SetActive(false);

            var splitRoot = new GameObject("Floor1_SplitFloorWithStairwell").transform;
            splitRoot.SetParent(parent, false);
            Material marbleMat = mats["marble_lobby_cream"];
            // Exact 4 slabs framing the stairwell opening X=[-6.8..-3.2], Z=[0.6..4.8] across full 76x76 floor
            CreateBoxMesh(splitRoot, "FloorSlab_North", new Vector3(0f, -0.15f, -18.7f), new Vector3(76f, 0.30f, 38.6f), marbleMat, true);
            CreateBoxMesh(splitRoot, "FloorSlab_South", new Vector3(0f, -0.15f, 21.4f), new Vector3(76f, 0.30f, 33.2f), marbleMat, true);
            CreateBoxMesh(splitRoot, "FloorSlab_West", new Vector3(-22.4f, -0.15f, 2.7f), new Vector3(31.2f, 0.30f, 4.2f), marbleMat, true);
            CreateBoxMesh(splitRoot, "FloorSlab_East", new Vector3(17.4f, -0.15f, 2.7f), new Vector3(41.2f, 0.30f, 4.2f), marbleMat, true);

            // Shorten & modernize SouthLobbyRunner so NO Soviet burgundy carpet bleeds into the modern Floor 1 foyer (starts cleanly inside office at Z=5.5..15.3)
            var southRunner = GameObject.Find("SouthLobbyRunner");
            if (southRunner != null)
            {
                southRunner.transform.position = new Vector3(0f, 0.012f, 10.40f);
                southRunner.transform.localScale = new Vector3(4.6f, 0.022f, 9.80f);
                var rend = southRunner.GetComponent<Renderer>();
                if (rend != null) rend.sharedMaterial = mats["office_carpet_modular"];
                EditorUtility.SetDirty(southRunner);
            }

            // 2. Ground Floor Wrecked Street Entry Hall (Y = -3.80 .. -0.30, X = -10.0 .. +2.0, Z = -5.4 .. +5.4)
            var root = new GameObject("Floor1_GroundHallAndTechStairs").transform;
            root.SetParent(parent, false);

            Material darkGranite = mats["marble_black"];
            Material concrete = mats["concrete_boardformed"];
            Material steel = mats["brushed_steel"];
            Material travertine = mats["travertine_honed"];
            Material hazardYellow = SaveGeneratedMat("GroundHazardYellow",
                RuntimeModelLoader.CreateUrpLitMaterial(new Color32(235, 178, 28, 255), 0.1f, 0.35f, new Color(0.18f, 0.12f, 0.01f)));
            Material bronze = mats["architectural_bronze"];
            Material graphite = mats["plaque"];
            var terrazzo = RuntimeModelLoader.CreateUrpLitMaterial(Color.white,.06f,.38f);
            terrazzo.SetTexture("_BaseMap",AssetDatabase.LoadAssetAtPath<Texture2D>(
                "Assets/Textures/Architecture/hall_terrazzo_albedo.png"));
            Material slate = SaveGeneratedMat("HallHonedTerrazzo",terrazzo);
            Material alarmRed = SaveGeneratedMat("BrokenLiftAlarmRed",
                RuntimeModelLoader.CreateUrpLitMaterial(new Color32(255, 42, 32, 255), 0.1f, 0.4f, new Color(2.6f, 0.25f, 0.15f)));
            Material nightStreetMat = SaveGeneratedMat("StreetNightGlassBackdrop",
                RuntimeModelLoader.CreateUrpLitMaterial(new Color32(18, 28, 48, 255), 0.08f, 0.85f, new Color(0.10f, 0.16f, 0.32f)));
            Material stepStrip = SaveGeneratedMat("StairAntiSlipBlack",
                RuntimeModelLoader.CreateUrpLitMaterial(new Color32(24, 26, 30, 255), 0.15f, 0.25f));
            Material coldLedMat = SaveGeneratedMat("StairColdLedTube",
                RuntimeModelLoader.CreateUrpLitMaterial(new Color32(235, 245, 255, 255), 0.05f, 0.4f, new Color(.75f, .62f, .46f)));

            const float gy = -3.80f;
            const float ceilY = -0.32f;
            const float hallH = ceilY - gy; // 3.48m

            GameObject Piece(string name, float x, float y, float z, float w, float h, float d, Material material)
                => CreateBoxMesh(root, name, new Vector3(x, gy + y, z), new Vector3(w, h, d), material, false);

            void Tube(string name, Vector3 a, Vector3 b, float diameter, Material material)
            {
                var tube = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                tube.name = name;
                tube.transform.SetParent(root, false);
                tube.transform.SetPositionAndRotation((a + b) / 2, Quaternion.FromToRotation(Vector3.up, b - a));
                tube.transform.localScale = new Vector3(diameter, Vector3.Distance(a, b) / 2, diameter);
                tube.GetComponent<Renderer>().sharedMaterial = material;
                UnityEngine.Object.DestroyImmediate(tube.GetComponent<Collider>());
            }

            CreateBoxMesh(root, "GroundHall_Subfloor", new Vector3(-4f, gy - .17f, 0), new Vector3(12.6f,.30f,11.4f), graphite, true);
            for (int bay = 0; bay < 6; bay++)
            for (int row = 0; row < 8; row++)
            {
                float x = -9f + 2f * bay, z = -4.725f + 1.35f * row;
                bool grate = bay == 0 && (row == 2 || row == 3);
                CreateBoxMesh(root, grate ? "EntranceMatTray" : "HonedTerrazzoSlab",
                    new Vector3(x, gy - (grate ? .014f : .01f), z),
                    new Vector3(1.993f, grate ? .012f : .02f, 1.343f), grate ? graphite : slate, true);
                if (grate)
                    for (int rib = 0; rib < 32; rib++)
                        Piece("GrateScraper", x - .96875f + rib * .0625f, -.004f, z, .025f,.008f,1.33f,steel);
            }
            CreateBoxMesh(root, "GroundHall_WallNorth", new Vector3(-4f, gy + hallH / 2, -5.4f),
                new Vector3(12.4f, hallH, .28f), concrete, true);
            CreateBoxMesh(root, "GroundHall_WallSouth", new Vector3(-4.0f, gy + hallH * 0.5f, 5.4f), new Vector3(12.4f, hallH, 0.28f), concrete, true);
            // Travertine returns surround the recessed lift pocket.
            Piece("LiftWallLeft",2,hallH/2,-4.5f,.28f,hallH,2f,travertine);
            Piece("LiftWallRight",2,hallH/2,2.5f,.28f,hallH,6f,travertine);
            Piece("LiftWallHead",2,3.065f,-2,.28f,.83f,3,travertine);
            CreateBoxMesh(root,"LiftShaftBacking",new Vector3(2.18f,gy+hallH/2,0),new Vector3(.08f,hallH,11),graphite,true);
            // West street glazing wall behind player spawn (X=-10.0) with night city glow & modern street double doors
            CreateBoxMesh(root, "StreetBackdrop_West", new Vector3(-10.15f, gy + hallH * 0.5f, 0.0f), new Vector3(0.12f, hallH, 11.0f), nightStreetMat, true);
            for (float mz = -4.5f; mz <= 4.5f; mz += 2.25f)
            {
                CreateBoxMesh(root, $"StreetMullion_{mz:F1}", new Vector3(-9.98f, gy + hallH * 0.5f, mz), new Vector3(0.16f, hallH, 0.14f), darkGranite, false);
            }
            CreateBoxMesh(root, "StreetDoorHandle_L", new Vector3(-9.86f, gy + 1.15f, -2.35f), new Vector3(0.05f, 0.95f, 0.05f), steel, false);
            CreateBoxMesh(root, "StreetDoorHandle_R", new Vector3(-9.86f, gy + 1.15f, -1.65f), new Vector3(0.05f, 0.95f, 0.05f), steel, false);

            Piece("LiftHead",1.99f,2.54f,-2,.30f,.22f,3,steel);
            foreach (float z in new[] {-3.42f,-.58f})
                Piece("LiftJamb",1.99f,1.215f,z,.30f,2.43f,.16f,steel);
            Piece("LiftThreshold",1.97f,.012f,-2,.34f,.024f,2.68f,steel);
            foreach (float z in new[] {-2.70f,-1.30f})
                Piece("LiftLeaf",2.08f,1.22f,z,.08f,2.39f,1.28f,steel);
            Piece("CallStation",1.83f,1.24f,-3.78f,.06f,.43f,.27f,graphite);
            Piece("CallButton",1.791f,1.15f,-3.78f,.018f,.052f,.052f,steel);
            ArchPlate(root,"ServiceNotice","РЕМОНТ",new Vector3(1.82f,gy+1.62f,-3.78f),90,.34f,.13f,mats);
            Piece("ReaderGlass",1.791f,1.37f,-3.78f,.015f,.085f,.13f,graphite);
            Piece("FaultIndicator",1.793f,1.25f,-3.78f,.014f,.016f,.15f,alarmRed);
            foreach (float z in new[] { -3.48f, -.52f })
                PlaceStageProp(root, "stanchion_belt", new Vector3(.46f, gy, z));
            Piece("CautionBelt",.46f,.91f,-2,.012f,.075f,2.9f,hazardYellow);
            for (int i=0;i<18;i++)
                Piece("BeltStripe",.452f,.91f,-3.36f+i*.16f,.003f,.075f,.065f,graphite);
            PlaceStageProp(root, "aframe_repair", new Vector3(-.04f, gy, -3.30f), -90f);
            PlaceStageProp(root, "toolbox", new Vector3(1.12f, gy, -3.06f), -90f);
            foreach (float z in new[] { -1.66f, -.99f })
                PlaceStageProp(root, "safety_cone", new Vector3(1.27f, gy, z));
            // Constant-section spiral laid flat beside the case.
            var cable = new GameObject("CoiledServiceLead").AddComponent<LineRenderer>();
            cable.transform.SetParent(root,false);
            cable.sharedMaterial = stepStrip;
            cable.useWorldSpace = false;
            cable.alignment = LineAlignment.TransformZ;
            cable.transform.SetPositionAndRotation(new Vector3(1.19f,gy+.009f,-2.34f),Quaternion.Euler(90,0,0));
            cable.startWidth = cable.endWidth = .018f;
            cable.positionCount = 121;
            for(int i=0;i<cable.positionCount;i++)
            {
                float t=i/120f, angle=t*8*Mathf.PI, radius=.115f+.09f*t;
                cable.SetPosition(i,new Vector3(radius*Mathf.Cos(angle),radius*Mathf.Sin(angle),0));
            }
            PlaceModel(root,"lift_indicator_err",new Vector3(1.826f,gy+2.96f,-2),-90,"Floor1_AAA/Arch_Detail");
            Piece("MaintenanceMat",1.02f,.006f,-2,.86f,.012f,2.8f,stepStrip);
            for (int i=0;i<7;i++) Piece("LiftWallInlay",1.852f,1.74f,-.35f+i*.81f,.015f,3.48f,.018f,bronze);

            // Stairwell enclosure walls downstairs (separating broken hall Z < 0.6 from concrete tech stairwell Z = 0.6..4.8)
            // Leave wide open doorway X = -6.7 .. -5.1 at Z = 0.60 into Flight 1!
            CreateBoxMesh(root, "StairwellDown_WallEast", new Vector3(-3.12f, gy + hallH * 0.5f, 2.70f), new Vector3(0.24f, hallH, 4.40f), concrete, true);
            CreateBoxMesh(root, "StairwellDown_WallWest", new Vector3(-6.88f, gy + hallH * 0.5f, 2.70f), new Vector3(0.24f, hallH, 4.40f), concrete, true);
            CreateBoxMesh(root, "StairwellDown_WallSouth", new Vector3(-5.00f, gy + hallH * 0.5f, 4.88f), new Vector3(3.96f, hallH, 0.24f), concrete, true);
            CreateBoxMesh(root, "StairwellDown_DoorDivider", new Vector3(-4.10f, gy + hallH * 0.5f, 0.60f), new Vector3(2.00f, hallH, 0.24f), concrete, true);
            CreateBoxMesh(root, "StairwellDown_DoorHeader", new Vector3(-5.90f, gy + 2.98f, 0.60f), new Vector3(1.85f, 1.00f, 0.24f), concrete, false);
            ArchPlate(root,"StairLintel","ЛЕСТНИЦА",new Vector3(-5.9f,gy+2.77f,.425f),0,1.43f,.24f,mats);
            foreach(float z in new[]{-5.24f,5.24f})
            {
                Piece("PerimeterSkirt",-4.04f,.079f,z,11.8f,.158f,.04f,graphite);
                if (z < 0)
                {
                    Piece("Dado",-6.8f,1.03f,z,6.28f,.024f,.042f,bronze);
                    Piece("Dado",-.435f,1.03f,z,4.59f,.024f,.042f,bronze);
                }
                else Piece("Dado",-4.04f,1.03f,z,11.8f,.024f,.042f,bronze);
                for(int bay=0;bay<5;bay++)
                    Piece("WallFin",-8.8f+2.35f*bay,1.74f,z,.056f,3.48f,.076f,bronze);
            }
            Piece("StreetSkirt",-9.89f,.08f,0,.05f,.16f,10.5f,graphite);
            Piece("LiftSkirtLeft",1.84f,.08f,-4.38f,.04f,.16f,1.76f,graphite);
            Piece("LiftSkirtRight",1.84f,.08f,2.38f,.04f,.16f,5.76f,graphite);
            foreach(float x in new[]{-7.02f,-2.98f})
                Piece("StairEnclosureSkirt",x,.08f,2.70f,.04f,.16f,4.4f,graphite);
            Piece("EnclosureRearSkirt",-5,.08f,5.02f,3.96f,.16f,.04f,graphite);
            Piece("DividerSkirt",-4.10f,.08f,.46f,2,.16f,.04f,graphite);
            ArchPlate(root,"StairDirectory","<size=150%>↑ 01</size>\nЛЕСТНИЦА",new Vector3(-4.68f,gy+1.72f,.413f),0,.52f,.45f,mats);
            PlaceStageProp(root,"fire_cabinet_pk",new Vector3(-3.64f,gy+.80f,.47f),180);
            Piece("ManualAlarm",-3.22f,1.38f,.44f,.11f,.14f,.08f,alarmRed);
            Material walnut=mats["dark_walnut"];
            for(int i=0;i<34;i++)
                Piece("StairFlute",-7.028f,1.70f,.57f+i*.123f,.056f,3.40f,.073f,i%8==0?bronze:walnut);
            foreach(float x in new[]{-6.98f,-5.085f,-3.13f})
                Piece("BronzeArris",x,1.73f,.466f,.033f,3.46f,.038f,bronze);
            StageSconce(new Vector3(-7.06f,gy+2.18f,1.52f),270);
            StageSconce(new Vector3(-3.23f,gy+2.18f,.475f),180);
            PlaceStageProp(root,"lounge_sofa",new Vector3(-9.24f,gy,2.51f),90);
            PlaceModel(root,"prop_ficus_tree",new Vector3(-8.68f,gy,3.82f));
            PlaceModel(root,"prop_trash_bin",new Vector3(-9.28f,gy,4.52f));
            // Stepped tower relief over the waiting bay, aligned to the stone joints.
            Piece("ReliefWalnutField",-8.51f,1.87f,5.215f,2.53f,1.57f,.08f,walnut);
            foreach(float x in new[]{-9.74f,-7.28f}) Piece("ReliefEdge",x,1.87f,5.158f,.023f,1.53f,.035f,bronze);
            foreach(float y in new[]{1.12f,2.62f}) Piece("ReliefEdge",-8.51f,y,5.158f,2.48f,.023f,.035f,bronze);
            for(int i=0;i<11;i++){
                float reliefHeight=.28f+(5-Mathf.Abs(i-5))*.166f;
                Piece("TowerRelief",-9.42f+i*.18f,1.26f+reliefHeight*.5f,5.15f,.14f,reliefHeight,.07f,i%3==0?mats["letter_brass"]:bronze);
            }
            Piece("ReaderPlinth",-9.22f,.035f,-3.35f,.29f,.07f,.26f,graphite);
            Piece("ReaderPost",-9.22f,.52f,-3.35f,.15f,.98f,.13f,steel);
            Piece("BadgeReader",-9.22f,1.04f,-3.35f,.20f,.12f,.16f,graphite);
            Piece("BadgeReaderLED",-9.22f,1.106f,-3.35f,.11f,.008f,.024f,coldLedMat);
            foreach(float x in new[]{-4.81f,-4.39f})
                Tube("ExitDropRod",new Vector3(x,gy+2.76f,-.08f),new Vector3(x,gy+3.46f,-.08f),.015f,steel);
            ArchPlate(root,"ExitBlade","ВЫХОД",new Vector3(-4.60f,gy+2.66f,-.09f),0,.55f,.20f,mats);
            foreach(float x in new[]{-6.59f,-6.29f}) Piece("TrayRail",x,3.14f,2.18f,.027f,.068f,2.95f,graphite);
            for(int i=0;i<10;i++) Piece("TrayRung",-6.44f,3.12f,.78f+.30f*i,.30f,.022f,.035f,graphite);
            CreatePointLight(root,"StreetGlazingFill",new Vector3(-9.55f,gy+2.42f,2.63f),new Color(.42f,.62f,1),4,5.2f);
            for(int i=0;i<26;i++){
                float x=-9.77f+i*.45f;
                Piece("WalnutAcousticBlade",x,3.30f,-1.42f,.062f,.16f,3.55f,walnut);
            }
            foreach(float z in new[]{-3.32f,.40f}){
                Piece("BronzeCeilingFascia",-4.04f,3.29f,z,11.87f,.17f,.09f,bronze);
                Piece("CoveLens",-4.04f,3.214f,z-.051f,11.82f,.018f,.02f,coldLedMat);
            }
            for(int i=0;i<4;i++) foreach(float z in new[]{-3.72f,-.68f}){
                float x=-8.64f+2.70f*i;
                Vector3 c=new Vector3(x,gy+3.204f,z);
                Tube("DownlightBezel",c,c+Vector3.up*.18f,.185f,graphite);
                Tube("DownlightLens",c-Vector3.up*.004f,c,.135f,coldLedMat);
                var spot=CreatePointLight(root,"RecessedDownlight",c-Vector3.up*.01f,Color.white,2.4f,4.3f,3000);
                spot.type=LightType.Spot;spot.spotAngle=76;spot.innerSpotAngle=52;spot.transform.rotation=Quaternion.Euler(90,0,0);
            }
            foreach(float x in new[]{-7.8f,-4.2f,-.6f}){
                for(int j=0;j<3;j++) Piece("HVACSlot",x,3.369f,-4.35f+j*.042f,1.38f,.026f,.022f,graphite);
                var h=new Vector3(x,gy+3.37f,-4.72f);
                Tube("SprinklerStem",h-Vector3.up*.064f,h,.035f,steel);
                Tube("Deflector",h-Vector3.up*.068f,h-Vector3.up*.064f,.078f,bronze);
            }
            var detector=new Vector3(-5.42f,gy+3.37f,-3.92f);
            Tube("SmokeDetector",detector-Vector3.up*.046f,detector,.15f,travertine);
            foreach(float x in new[]{-6.66f,-6.48f}) Tube("StairConduit",new Vector3(x,gy+3.23f,.68f),new Vector3(x,gy+3.23f,3.70f),.05f,graphite);
            for(int i=0;i<5;i++) Piece("StepMarker",-6.747f,.46f+i*.38f,1.02f+i*.6f,.028f,.036f,.16f,coldLedMat);
            foreach(float z in new[]{-4.05f,-2.70f,-1.35f,0}) Piece("StoneDivider",-4,.001f,z,11.96f,.002f,.008f,bronze);
            // The panel joints continue through the fixture bays. The narrow slot
            // between the paired liners exposes the recessed reflector.
            for(int bay=0;bay<6;bay++)
            {
                float x=-9f+2*bay;
                Piece("CeilingPanelStreet",x,3.43f,-3.82f,1.988f,.10f,2.79f,mats["ceiling_plaster"]);
                Piece("CeilingPanelHall",x,3.43f,-.97f,1.988f,.10f,2.76f,mats["ceiling_plaster"]);
            }
            void StageSconce(Vector3 center, float yaw)
            {
                PlaceStageProp(root, "wall_sconce_bronze", center, yaw);
                Vector3 normal = Quaternion.Euler(0, yaw, 0) * Vector3.forward;
                CreatePointLight(root, "SconceGlow", center + normal * .24f, Color.white, .45f, 2.1f, 2850);
            }
            foreach(float x in new[]{-7f,-3f,1f})
            {
                float sconceX = x == -3f ? x + .95f : x;
                StageSconce(new Vector3(sconceX,gy+2.05f,-5.26f),0);
                Piece("CeilingChannel",x,3.458f,-2.38f,1.66f,.04f,.082f,graphite);
                Piece("RegressedDiffuser",x,3.432f,-2.38f,1.53f,.012f,.055f,coldLedMat);
                CreatePointLight(root,"HallWash",new Vector3(x,gy+2.9f,-2.38f),new Color(1,.94f,.86f),4.5f,6.5f);
            }

            // 3. Real 2-Flight Concrete Service Staircase (Y = -3.80 -> -1.90 -> 0.00) with smooth ramp colliders!
            const int stepsPerFlight = 10;
            const float stepH = 1.90f / stepsPerFlight; // 0.19m
            const float stepD = 3.00f / stepsPerFlight; // 0.30m

            // Flight 1: X = -5.90 (width 1.60m), climbs Z = 0.80 -> 3.80, Y = -3.80 -> -1.90
            for (int s = 0; s < stepsPerFlight; s++)
            {
                float sy = gy + (s + 0.5f) * stepH;
                float sz = 0.80f + (s + 0.5f) * stepD;
                CreateBoxMesh(root, $"Flight1_Step_{s}", new Vector3(-5.90f, sy, sz), new Vector3(1.62f, stepH, stepD), concrete, false);
                CreateBoxMesh(root, $"Flight1_Nose_{s}", new Vector3(-5.90f, gy + (s + 1) * stepH + 0.005f, sz - stepD * 0.42f), new Vector3(1.60f, 0.015f, 0.045f), stepStrip, false);
            }
            var ramp1 = new GameObject("Flight1_SmoothRampCollider");
            ramp1.transform.SetParent(root, false);
            float flightLen = Mathf.Sqrt(3.00f * 3.00f + 1.90f * 1.90f);
            float flightAngle = Mathf.Atan2(1.90f, 3.00f) * Mathf.Rad2Deg;
            ramp1.transform.SetPositionAndRotation(new Vector3(-5.90f, gy + 0.95f - 0.06f, 2.30f), Quaternion.Euler(-flightAngle, 0f, 0f));
            var rc1 = ramp1.AddComponent<BoxCollider>();
            rc1.size = new Vector3(1.62f, 0.14f, flightLen + 0.12f);

            // Mid Landing at Y = -1.90 (X = -6.80 .. -3.20, Z = 3.80 .. 4.80)
            CreateBoxMesh(root, "Stair_MidLanding", new Vector3(-5.00f, -1.90f - 0.10f, 4.30f), new Vector3(3.60f, 0.20f, 1.00f), concrete, true);

            // Flight 2: X = -4.10 (width 1.60m), climbs Z = 3.80 -> 0.80, Y = -1.90 -> 0.00
            for (int s = 0; s < stepsPerFlight; s++)
            {
                float sy = -1.90f + (s + 0.5f) * stepH;
                float sz = 3.80f - (s + 0.5f) * stepD;
                CreateBoxMesh(root, $"Flight2_Step_{s}", new Vector3(-4.10f, sy, sz), new Vector3(1.62f, stepH, stepD), concrete, false);
                CreateBoxMesh(root, $"Flight2_Nose_{s}", new Vector3(-4.10f, -1.90f + (s + 1) * stepH + 0.005f, sz + stepD * 0.42f), new Vector3(1.60f, 0.015f, 0.045f), stepStrip, false);
            }
            var ramp2 = new GameObject("Flight2_SmoothRampCollider");
            ramp2.transform.SetParent(root, false);
            ramp2.transform.SetPositionAndRotation(new Vector3(-4.10f, -0.95f - 0.06f, 2.30f), Quaternion.Euler(flightAngle, 0f, 0f));
            var rc2 = ramp2.AddComponent<BoxCollider>();
            rc2.size = new Vector3(1.62f, 0.14f, flightLen + 0.12f);

            for (int flight=0; flight<2; flight++)
            {
                bool up = flight == 0;
                float cx = up ? -5.9f : -4.1f;
                float baseY = up ? gy : -1.90f;
                float inner = up ? -5.16f : -4.84f;
                float outer = up ? -6.65f : -3.35f;
                Vector3 Along(float x,float t,float height) => new Vector3(x,baseY+t*1.9f+height,up ? .80f+3*t : 3.80f-3*t);
                var waist = CreateBoxMesh(root,"CastConcreteWaist",Along(cx,.5f,-.12f),
                    new Vector3(1.62f,.29f,flightLen),concrete,false);
                waist.transform.rotation = Quaternion.Euler(up ? -flightAngle : flightAngle,0,0);
                foreach(float x in new[]{cx-.82f,cx+.82f})
                {
                    var channel = CreateBoxMesh(root,"FoldedEdgeStringer",Along(x,.5f,-.04f),new Vector3(.038f,.34f,flightLen),graphite,false);
                    channel.transform.rotation=waist.transform.rotation;
                }
                foreach(float height in new[]{.45f,.69f,.98f})
                    Tube("GuardRail",Along(inner,0,height),Along(inner,1,height),height>.9f ? .052f : .024f,steel);
                Tube("WallHandrail",Along(outer,0,.92f),Along(outer,1,.92f),.046f,bronze);
                for(int step=0;step<=9;step+=3)
                {
                    float t=(step+.5f)/10;
                    Vector3 foot=Along(inner,t,.095f);
                    Tube("PostFlange",foot,foot+Vector3.up*.018f,.12f,graphite);
                    Tube("GuardPost",foot,Along(inner,t,.98f),.045f,graphite);
                    Vector3 mount=Along(outer,t,.82f);
                    if (!up && mount.z < 2.05f && mount.y > -.30f)
                        Tube("ExitRailSupport",Along(outer,t,.095f),mount,.042f,steel);
                    else
                        Tube("WallBracket",mount+Vector3.right*(up ? -.11f : .11f),mount,.026f,steel);
                    Tube("BracketNeck",mount,Along(outer,t,.92f),.026f,steel);
                }
            }
            foreach(float h in new[]{.45f,.69f,.98f})
                Tube("LandingReturn",new Vector3(-5.16f,-1.9f+h,3.8f),new Vector3(-4.84f,-1.9f+h,3.8f),h>.9f ? .052f : .024f,steel);
            CreatePointLight(root,"StairWallWash",new Vector3(-6.25f,-.20f,3.18f),new Color(1,.93f,.81f),1.8f,4.8f);
            Piece("LandingSkirt",-5,1.98f,4.74f,3.5f,.16f,.04f,graphite);
            StageSconce(new Vector3(-6.76f,-.67f,3.38f),90);
            StageSconce(new Vector3(-5.96f,.30f,4.76f),180);
            CreatePointLight(root,"LandingWash",new Vector3(-5.3f,-.42f,4.20f),new Color(1,.84f,.67f),2.5f,5f);
            foreach(float x in new[]{-6.63f,-5.29f})
                Tube("PlaqueStud",new Vector3(x,-.56f,4.76f),new Vector3(x,-.56f,4.73f),.035f,steel);
            var stairMidSign = ArchPlate(root,"stair_mid_sign","ЭТАЖ 1   /   ОФИС «ЭНТРОПИК» →",new Vector3(-6.08f,-.56f,4.70f),0,1.56f,.28f,mats);
            stairMidSign.transform.localScale = new Vector3(StairMidSignWidthScale, 1f, 1f);

            // 4. Floor 1 Stairwell Safety Guardrail & Concrete Exit Portal Frame around X=[-6.8..-3.2], Z=[0.6..4.8]
            // Guardrails protect South (Z=4.8), West (X=-6.8), and East-South (X=-3.2, Z=2.2..4.8), leaving wide open exit X=-3.2, Z=0.6..2.2 into Floor 1 Foyer!
            CreateBoxMesh(root, "Floor1_StairGuard_South", new Vector3(-5.00f, 0.55f, 4.82f), new Vector3(3.75f, 1.10f, 0.12f), concrete, true);
            CreateBoxMesh(root, "Floor1_StairGuard_West", new Vector3(-6.82f, 0.55f, 2.70f), new Vector3(0.12f, 1.10f, 4.30f), concrete, true);
            CreateBoxMesh(root, "Floor1_StairGuard_East", new Vector3(-3.18f, 0.55f, 3.45f), new Vector3(0.12f, 1.10f, 2.80f), concrete, true);
            CreateBoxMesh(root, "Floor1_StairGuard_RailTopS", new Vector3(-5.00f, 1.14f, 4.82f), new Vector3(3.80f, 0.06f, 0.16f), steel, false);
            CreateBoxMesh(root, "Floor1_StairGuard_RailTopW", new Vector3(-6.82f, 1.14f, 2.70f), new Vector3(0.16f, 0.06f, 4.36f), steel, false);
            CreateBoxMesh(root, "Floor1_StairGuard_RailTopE", new Vector3(-3.18f, 1.14f, 3.45f), new Vector3(0.16f, 0.06f, 2.86f), steel, false);
            // Open steel fire door tucked flat along East guardrail (zero sightline obstruction!) + clean Floor 1 exit sign
            CreateBoxMesh(root, "Floor1_FireDoorLeaf", new Vector3(-3.08f, 1.15f, 2.75f), new Vector3(0.06f, 2.30f, 1.02f), steel, false);
            var f1ExitSign = BuildSign(root, "floor1_stair_exit", "ЭТАЖ 1 / ВХОД В ОФИС", new Vector3(-3.10f, 2.55f, 1.40f), 90f, 1.95f, 0.30f, mats);
            var feBg = f1ExitSign.GetComponent<Image>(); if (feBg != null) feBg.color = new Color32(16, 68, 40, 250);
            var feTxt = f1ExitSign.GetComponentInChildren<Text>(); if (feTxt != null) feTxt.color = new Color32(238, 255, 244, 255);
        }

        internal static void BuildOfficeEntranceFacade(Transform parent, Dictionary<string, Material> mats)
        {
            // REAL Modern 2026 Moscow-City IT Office Entrance Wall at Z = 5.20 — SOLID travertine/concrete architectural walls +
            // dark graphite acoustic slats + steel-framed office double doors with pull bars + green SKUD card reader +
            // sleek minimalist backlit corporate «ЭНТРОПИК» wall sign (ZERO flimsy brown wooden stick arches or invisible glass!).
            var root = new GameObject("Floor1_OfficeEntranceFacade").transform;
            root.SetParent(parent, false);

            const float zLine = 5.20f;
            const float wallH = 4.20f;
            const float doorHalfW = 1.85f; // 3.70m wide modern office entrance portal
            const float doorH = 2.68f;

            Material stoneWall = mats["travertine_honed"];
            Material concrete = mats["concrete_boardformed"];
            Material graphite = mats["marble_black"];
            Material steel = mats["brushed_steel"];
            Material glassMat = mats["glass"];
            Material ledWarm = mats["ceiling_cove"];
            Material skudGreen = SaveGeneratedMat("SkudGreenLed",
                RuntimeModelLoader.CreateUrpLitMaterial(new Color32(36, 245, 124, 255), 0.1f, 0.6f, new Color(0.25f, 2.4f, 0.85f)));
            Material orangeAccent = SaveGeneratedMat("EntropicOrangeLedLine",
                RuntimeModelLoader.CreateUrpLitMaterial(new Color32(255, 118, 36, 255), 0.1f, 0.5f, new Color(2.4f, 0.85f, 0.18f)));
            Material matDark = mats["office_carpet_modular"];

            // 1. SOLID Left & Right Office Entrance Walls (X = -9.6..-1.85 and X = +1.85..+9.6, full floor-to-ceiling height 4.20m!)
            void BuildSolidOfficeWall(string sideName, float xMin, float xMax)
            {
                float w = xMax - xMin;
                float cx = 0.5f * (xMin + xMax);
                // Main thick solid architectural stone wall
                CreateBoxMesh(root, $"{sideName}_SolidWall", new Vector3(cx, wallH * 0.5f, zLine), new Vector3(w, wallH, 0.28f), stoneWall, true);
                // Steel baseboard & top ceiling shadow-gap trim
                CreateBoxMesh(root, $"{sideName}_SteelBase", new Vector3(cx, 0.08f, zLine - 0.15f), new Vector3(w, 0.16f, 0.04f), graphite, false);
                CreateBoxMesh(root, $"{sideName}_TopTrim", new Vector3(cx, wallH - 0.08f, zLine - 0.15f), new Vector3(w, 0.16f, 0.04f), graphite, false);
                // Soft architectural recessed warm LED wash along top cornice
                CreateBoxMesh(root, $"{sideName}_TopLed", new Vector3(cx, wallH - 0.18f, zLine - 0.15f), new Vector3(w - 0.4f, 0.035f, 0.03f), ledWarm, false);
                // Vertical dark-graphite acoustic feature slats spaced cleanly along outer section
                float slatStart = sideName.Contains("West") ? xMin + 0.6f : xMax - 3.6f;
                for (int i = 0; i < 11; i++)
                {
                    float sx = slatStart + i * 0.28f;
                    if (sx > xMin + 0.2f && sx < xMax - 0.2f)
                        CreateBoxMesh(root, $"{sideName}_Slat_{i}", new Vector3(sx, wallH * 0.5f, zLine - 0.155f), new Vector3(0.08f, wallH - 0.36f, 0.05f), graphite, false);
                }
            }

            BuildSolidOfficeWall("OfficeWall_West", -9.60f, -doorHalfW);
            BuildSolidOfficeWall("OfficeWall_East", doorHalfW, 9.60f);

            // Solid wall header above the 2.68m office doorway (X = -1.85..+1.85, Y = 2.68..4.20)
            float headerH = wallH - doorH;
            CreateBoxMesh(root, "OfficePortal_SolidHeader", new Vector3(0f, doorH + headerH * 0.5f, zLine), new Vector3(doorHalfW * 2f, headerH, 0.28f), stoneWall, true);

            // Solid foyer side enclosure walls (X = ±9.6, Z = 3.3..5.2) so the Floor 1 foyer is a genuine architectural hallway
            foreach (float sideX in new[] { -9.60f, 9.60f })
            {
                string tag = sideX < 0f ? "West" : "East";
                CreateBoxMesh(root, $"FoyerSideSolidWall_{tag}", new Vector3(sideX, wallH * 0.5f, 4.25f), new Vector3(0.26f, wallH, 1.95f), concrete, true);
            }

            // 2. Modern Brushed-Steel & Graphite Office Double-Door Portal (X = -1.85..+1.85, H = 2.68m, WIDE OPEN!)
            CreateBoxMesh(root, "OfficeDoor_JambL", new Vector3(-doorHalfW, doorH * 0.5f, zLine), new Vector3(0.12f, doorH, 0.34f), graphite, false);
            CreateBoxMesh(root, "OfficeDoor_JambR", new Vector3(doorHalfW, doorH * 0.5f, zLine), new Vector3(0.12f, doorH, 0.34f), graphite, false);
            CreateBoxMesh(root, "OfficeDoor_HeadFrame", new Vector3(0f, doorH, zLine), new Vector3(doorHalfW * 2f + 0.16f, 0.12f, 0.34f), graphite, false);
            CreateBoxMesh(root, "OfficeDoor_SteelSill", new Vector3(0f, 0.01f, zLine), new Vector3(doorHalfW * 2f, 0.02f, 0.32f), steel, false);

            // Modern dark welcome mat right in front of the office threshold
            CreateBoxMesh(root, "OfficeDoor_WelcomeMat", new Vector3(0f, 0.008f, zLine - 0.72f), new Vector3(3.55f, 0.016f, 1.12f), matDark, false);

            // Two open modern office glass doors with aluminum stiles & vertical brushed-steel pull bars tucked cleanly inside
            var bandMaterial = GetOrCreateAtriumFrostedBandMaterial();
            foreach (float s in new[] { -1f, 1f })
            {
                string tag = s < 0f ? "L" : "R";
                float dx = s * (doorHalfW - 0.10f);
                InstallGlass(root, $"OfficeDoorLeaf_{tag}", new Vector3(dx, (doorH - .08f) * .5f, zLine + .62f), 1.06f, doorH - .10f, 90f, mats, bandMaterial);
                CreateBoxMesh(root, $"OfficeDoorStile_{tag}", new Vector3(dx, (doorH - 0.08f) * 0.5f, zLine + 1.12f), new Vector3(0.07f, doorH - 0.10f, 0.08f), graphite, false);
                CreateBoxMesh(root, $"OfficeDoorPullBar_{tag}", new Vector3(dx - s * 0.06f, 1.12f, zLine + 0.96f), new Vector3(0.035f, 0.92f, 0.035f), steel, false);
            }

            // Real SKUD / RFID Card Reader mounted right next to the office entrance door (X = +2.18, Y = 1.28, Z = 5.03)
            CreateBoxMesh(root, "OfficeDoor_SkudBox", new Vector3(2.18f, 1.28f, zLine - 0.16f), new Vector3(0.13f, 0.22f, 0.05f), graphite, false);
            CreateBoxMesh(root, "OfficeDoor_SkudLed", new Vector3(2.18f, 1.35f, zLine - 0.19f), new Vector3(0.08f, 0.022f, 0.015f), skudGreen, false);

            // 3. Sleek 2026 Corporate Minimalist Wall Sign «ЭНТРОПИК» + Flanking Architectural Vertical Wall Sconces!
            const float signW = 2.45f;
            const float signH = 0.32f;
            Vector3 signPos = new Vector3(0f, 3.42f, zLine - 0.165f);
            var sign = BuildSign(root, "arch_entropic_office", "ЭНТРОПИК", signPos, 0f, signW, signH, mats);
            var bg = sign.GetComponent<Image>();
            if (bg != null) bg.color = new Color32(20, 22, 28, 255);
            var txt = sign.GetComponentInChildren<Text>();
            if (txt != null) txt.color = new Color32(246, 248, 252, 255);

            // Sleek vertical architectural matte-black + warm-glow wall sconces flanking the office portal (Class-A 2026 look!)
            foreach (float sx in new[] { -2.42f, 2.55f })
            {
                string tag = sx < 0f ? "L" : "R";
                CreateBoxMesh(root, $"EntranceSconceBody_{tag}", new Vector3(sx, 2.02f, zLine - 0.17f), new Vector3(0.055f, 0.88f, 0.055f), graphite, false);
                CreateBoxMesh(root, $"EntranceSconceGlow_{tag}", new Vector3(sx, 2.02f, zLine - 0.155f), new Vector3(0.085f, 0.82f, 0.024f), mats["ceiling_cove"], false);
                CreatePointLight(root, $"EntranceSconceLight_{tag}", new Vector3(sx, 2.02f, zLine - 0.48f), Color.white, 3.8f, 4.6f, 2950);
            }

            // Balanced warm architectural foyer downlights illuminating the silky travertine wall, entrance portal & orange Claudes
            CreatePointLight(root, "FoyerEntrance_KeyL", new Vector3(-2.6f, 3.55f, 3.1f), Color.white, 6.2f, 9.5f, 3200);
            CreatePointLight(root, "FoyerEntrance_KeyR", new Vector3(2.8f, 3.55f, 3.1f), Color.white, 7.2f, 9.5f, 3050);
        }

        internal static void BuildZoneArchPlaques(Transform parent, Dictionary<string, Material> mats)
        {
            var plaques = new GameObject("Floor1_ZoneArchPlaques").transform;
            plaques.SetParent(parent, false);

            void ArchPlaque(string name, string key, string caption, Vector3 pos, float yaw, float width, float height, bool doubleSided, Color32 bgCol, Color32 textCol)
            {
                var anchor = new GameObject(name).transform;
                anchor.SetParent(plaques, false);
                anchor.SetPositionAndRotation(pos, Quaternion.Euler(0f, yaw, 0f));

                int[] sides = doubleSided ? new[] { 0, 180 } : new[] { 0 };
                foreach (int s in sides)
                {
                    float faceYaw = yaw + s;
                    float mountDepth = key=="arch_entropic_office_w" || key=="arch_entropic_office_e" ? .128f : .124f;
                    Vector3 facePos = pos + Quaternion.Euler(0f, faceYaw, 0f) * Vector3.back * mountDepth;
                    ArchPlate(anchor,key,caption,facePos,faceYaw,width,height,mats);
                }
            }

            // Main office entrance plaque now sits directly on the glass entrance facade at Z=5.08 (BuildOfficeEntranceFacade), NOT floating over Veronika's desk!
            // Open West & East Office Wing archway plaques (showing the open office wings clearly inside the office)
            ArchPlaque(
                "WestOfficeWingPlaque",
                "arch_entropic_office_w",
                "ЗАПАДНОЕ КРЫЛО",
                new Vector3(-9.60f, 3.55f, 8.05f),
                -90f,
                1.65f,
                0.27f,
                true,
                new Color32(42, 26, 20, 248),
                new Color32(252, 214, 134, 255));
            ArchPlaque(
                "EastOfficeWingPlaque",
                "arch_entropic_office_e",
                "ВОСТОЧНОЕ КРЫЛО",
                new Vector3(9.60f, 3.55f, 8.05f),
                90f,
                1.65f,
                0.27f,
                true,
                new Color32(42, 26, 20, 248),
                new Color32(252, 214, 134, 255));

            // 3. North wing airlock overhead plaques (distinct authentic Moscow-City wayfinding per wing, zero duplicate symmetry)
            foreach (int side in new[] { -1, 1 })
            {
                ArchPlaque(
                    side < 0 ? "NorthServerNocArchPlaque_W" : "NorthTechSectionArchPlaque_E",
                    side < 0 ? "arch_server_noc" : "arch_tech_section",
                    side < 0 ? "СЕРВЕРНАЯ / NOC" : "ТЕХНИЧЕСКАЯ ЧАСТЬ",
                    new Vector3(side * 7.05f, 3.28f, -7.4f),
                    180f,
                    1.9f,
                    0.14f,
                    true,
                    new Color32(64, 18, 22, 252),
                    new Color32(255, 224, 160, 255));
            }
        }

        internal static Material GetOrCreateAtriumFrostedBandMaterial()
        {
            const string assetName = "AtriumFrostedAmberBand";
            string path = $"{MaterialsDir}/{assetName}.mat";
            var existing = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (existing != null) return existing;

            EnsureFolder("Assets/Materials");
            EnsureFolder(MaterialsDir);

            var mat = new Material(RuntimeModelLoader.UrpLitShader);
            mat.name = assetName;
            if (mat.HasProperty("_Surface")) mat.SetFloat("_Surface", 1f);
            if (mat.HasProperty("_Blend")) mat.SetFloat("_Blend", 0f);
            if (mat.HasProperty("_SrcBlend")) mat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            if (mat.HasProperty("_DstBlend")) mat.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            if (mat.HasProperty("_ZWrite")) mat.SetFloat("_ZWrite", 0f);
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", new Color(0.96f, 0.74f, 0.34f, 0.44f));
            if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", 0.16f);
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", 0.22f);
            if (mat.HasProperty("_EmissionColor"))
            {
                mat.EnableKeyword("_EMISSION");
                mat.SetColor("_EmissionColor", new Color(0.36f, 0.22f, 0.05f));
            }
            mat.renderQueue = 3010;
            return SaveGeneratedMat(assetName, mat);
        }

        internal static bool BuildAtriumGlazingFrame(Transform glazing, Material darkFrameMat, Material brassMat,
            Material frostedBandMat, Material brushedSteel = null)
        {
            if (glazing == null || glazing.Find("GlazingMullions") != null) return false;
            if (!brushedSteel) brushedSteel = AssetDatabase.LoadAssetAtPath<Material>($"{MaterialsDir}/brushed_steel.mat");
            var transomMat = brushedSteel ? brushedSteel : darkFrameMat;

            Vector3 s = glazing.localScale;
            float width = Mathf.Max(0.5f, Mathf.Abs(s.x));
            float height = Mathf.Max(0.5f, Mathf.Abs(s.y));
            float depth = Mathf.Max(0.04f, Mathf.Abs(s.z));
            float floorY = -height * 0.5f;
            float topY = height * 0.5f;

            var frameRoot = new GameObject("GlazingMullions");
            frameRoot.transform.SetParent(glazing, false);
            frameRoot.transform.localPosition = Vector3.zero;
            frameRoot.transform.localRotation = Quaternion.identity;
            frameRoot.transform.localScale = new Vector3(1f / width, 1f / height, 1f / depth);

            void AddPart(string partName, Vector3 localPos, Vector3 size, Material mat)
            {
                var part = GameObject.CreatePrimitive(PrimitiveType.Cube);
                part.name = partName;
                part.transform.SetParent(frameRoot.transform, false);
                part.transform.localPosition = localPos;
                part.transform.localRotation = Quaternion.identity;
                part.transform.localScale = size;
                var col = part.GetComponent<Collider>();
                if (col != null) UnityEngine.Object.DestroyImmediate(col);
                var rend = part.GetComponent<Renderer>();
                if (rend != null) rend.sharedMaterial = mat;
            }

            // Solid floor base track (h = 0.16m) + satin brass inlay
            AddPart("FloorBaseTrack", new Vector3(0f, floorY + 0.08f, 0f), new Vector3(width + 0.04f, 0.16f, 0.24f), darkFrameMat);
            AddPart("FloorBaseBrassTrim", new Vector3(0f, floorY + 0.168f, 0f), new Vector3(width + 0.02f, 0.022f, 0.254f), brassMat);

            // Ceiling header rail (h = 0.18m) + satin brass fillet
            AddPart("CeilingHeaderRail", new Vector3(0f, topY - 0.09f, 0f), new Vector3(width + 0.04f, 0.18f, 0.24f), darkFrameMat);
            AddPart("CeilingHeaderBrassTrim", new Vector3(0f, topY - 0.19f, 0f), new Vector3(width + 0.02f, 0.024f, 0.254f), brassMat);

            // Vertical dark-bronze/steel mullion posts every ~3.0m with slim satin brass reveals
            int bays = Mathf.Max(2, Mathf.RoundToInt(width / 3.0f));
            for (int i = 0; i <= bays; i++)
            {
                float x = -width * 0.5f + i * (width / bays);
                AddPart($"MullionPost_{i}", new Vector3(x, 0f, 0f), new Vector3(0.11f, height, 0.22f), darkFrameMat);
                AddPart($"MullionBrassInlay_{i}", new Vector3(x, 0f, 0f), new Vector3(0.026f, Mathf.Max(0.2f, height - 0.34f), 0.236f), brassMat);
            }

            // Continue the wall's 1.18–1.25 m dado in brushed steel, recessed behind the brass mullion faces.
            AddPart("MidTransomBar", new Vector3(0f, floorY + 1.215f, 0f), new Vector3(width, .07f, .20f), transomMat);
            if (height >= 3.6f)
            {
                AddPart("UpperTransomBar", new Vector3(0f, floorY + 3.20f, 0f), new Vector3(width, .055f, .195f), transomMat);
            }

            if (frostedBandMat)
                AddGlassPrivacyBands(frameRoot.transform, glazing.position, new Vector3(width, height, depth), height * .5f, frostedBandMat);
            return true;
        }

        static void BuildBuffetAlcove(Transform parent, Dictionary<string, Material> mats)
        {
            // +Z is the customer side. The existing west-wing vending machine stays on the floor.
            var kiosk = FixtureRoot(parent, "BuffetAlcove", new Vector3(-35.97f, 0, -19.58f), Vector3.right);
            void Piece(string name, float x, float y, float z, float w, float h, float d, string material)
            {
                FixtureBox(kiosk, name, new Vector3(x, y, z), new Vector3(w, h, d), mats[material]);
            }
            Piece("WalnutBack", 0, 1.31f, 0, 3.20f, 2.62f, .15f, "walnut_wood_slat");
            Piece("BronzeSkirting", 0, .08f, .03f, 3.28f, .16f, .18f, "plaque");
            Piece("PosterCabinet", -.86f, 1.39f, .49f, 1.13f, 2.44f, .98f, "smoked_walnut");
            Piece("PosterStoneInset", -.86f, 1.59f, .992f, 1.02f, 1.59f, .045f, "travertine_honed");
            Piece("PosterCabinetFoot", -.86f, .09f, .49f, 1.17f, .18f, 1.01f, "plaque");
            BuildFramedPoster(kiosk, kiosk.TransformPoint(new Vector3(-.86f, 1.60f, 1.019f)), kiosk.forward, false, mats);
            foreach (int side in new[] { -1, 1 })
            {
                float x = side * 1.52f;
                Piece("WalnutReturn", x, 1.30f, .57f, .18f, 2.60f, 1.16f, "dark_walnut");
                Piece("BronzeFoot", x, .10f, .58f, .25f, .20f, 1.25f, "plaque");
                for (int flute = 0; flute < 8; flute++)
                    Piece("ReturnFlute", x, 1.43f, flute * .141f + .10f, .225f, 2.45f, .048f, "walnut_wood_slat");
                Piece("FlutedPierCapital", x, 2.59f, .59f, .32f, .11f, 1.29f, "architectural_bronze");
                Piece("PierFrontInlay", x, 1.40f, 1.16f, .038f, 2.40f, .035f, "letter_brass");
            }
            Piece("CanopySoffit", 0, 2.68f, .66f, 3.42f, .14f, 1.54f, "smoked_walnut");
            Piece("RecessedLight", 0, 2.602f, 1.23f, 2.95f, .019f, .082f, "ceiling_cove");
            var wash = CreatePointLight(kiosk, "BuffetCanopyLight", new Vector3(0, 2.48f, 1.13f), Color.white, 4.8f, 3.3f);
            wash.useColorTemperature = true;
            wash.colorTemperature = 2800;
            Piece("WalnutFascia", 0, 2.91f, .63f, 3.34f, .34f, 1.41f, "dark_walnut");
            var header = BuildSign(kiosk, "buffet", "ЭНТРОПИК БУФЕТ 24/7",
                kiosk.TransformPoint(new Vector3(0, 2.91f, 1.339f)), -90, 2.40f, .25f, mats);
            Piece("CrownLip", 0, 3.11f, .66f, 3.51f, .075f, 1.57f, "architectural_bronze");
            Piece("CrownStep", 0, 3.19f, .63f, 3.28f, .09f, 1.39f, "walnut_wood_slat");
            Piece("CrownFillet", 0, 3.25f, .63f, 3.12f, .035f, 1.26f, "letter_brass");
        }

        internal static void FinishArchHardware(Dictionary<string,Material> mats=null)
            => FinishArchHardware(mats, LoadFloor1Layout());

        private static void FinishArchHardware(Dictionary<string,Material> mats, Floor1LayoutDto layout)
        {
            // Components are parented locally so the office layout can rotate or scale each desk.
            mats ??= CreateArchitecturalMaterials();
            const string folder="Floor1_AAA/Arch_Detail";
            Transform ChildModel(Transform parent,string model,Vector3 at,float yaw)
            {
                var local=PlaceModel(parent,model,Vector3.zero,0,folder).transform;
                local.localPosition=at;local.localRotation=Quaternion.Euler(0,yaw,0);
                return local;
            }
            // Older saved scenes may still contain the localized canvas faces on room friezes.
            var doors=layout.roomDoors;
            foreach(var canvas in UnityEngine.Object.FindObjectsByType<Canvas>(FindObjectsSortMode.None))
            {
                if(canvas.renderMode!=RenderMode.WorldSpace) continue;
                var door=doors == null ? null : Array.Find(doors,d=>d != null && d.kind==canvas.name);
                string caption=canvas.name=="decal_door_service"?"СЛУЖЕБНЫЙ ВХОД":
                    canvas.name=="decal_door_tech"?"ТЕХ. ПОМЕЩЕНИЕ":door?.plaqueRu;
                if(string.IsNullOrEmpty(caption)) continue;
                var t=canvas.transform;
                ArchPlate(t.parent,canvas.name,caption,t.position,t.eulerAngles.y,1.92f,.35f,mats);
                UnityEngine.Object.DestroyImmediate(canvas.gameObject);
            }
            foreach(var inscription in UnityEngine.Object.FindObjectsByType<TMPro.TextMeshPro>(FindObjectsSortMode.None))
            {
                var sign=inscription.transform.parent;
                if(!sign || !inscription.name.EndsWith("Inscription")) continue;
                foreach(Transform part in sign)
                {
                    var surface=part.GetComponent<MeshRenderer>();
                    if(!surface || !surface.enabled) continue;
                    bool bezel=part.name.EndsWith("Bezel");
                    if(!bezel && !part.name.EndsWith("Fastener")) continue;
                    var model=ChildModel(part,bezel?"plaque_bezel":"plaque_pin",Vector3.zero,180);
                    var size=part.localScale;
                    model.localScale=bezel ? new Vector3(1,2.5f,31.25f)
                        : new Vector3(1/size.x,1/size.y,1/size.z);
                    surface.enabled=false;
                }
            }
            var sanctuaryObject = GameObject.Find("HR_Veronika_SanctuaryArchitecture");
            if (sanctuaryObject)
            {
                var sanctuary = sanctuaryObject.transform;
                var counter=sanctuary.Find("f1_reception_desk");
                var nameplate=sanctuary.Find("HRNameplate");
                if(counter && nameplate) ConfigureReceptionNameplate(nameplate,counter);
                var cup=sanctuary.Find("porcelain_cup");
                if(counter && cup) cup.position=counter.position+new Vector3(1.20f,.95f*1.12f/1.10f,-.16f);
                var ledger=sanctuary.Find("spiral_ledger");
                if(ledger && !sanctuary.Find("intake_folders"))
                    ChildModel(sanctuary,"intake_folders",ledger.localPosition+new Vector3(-.25f,0,-.07f),12);
            }
            var office=GameObject.Find("OfficeProps_347");
            int index=0;
            if(office) foreach(Transform desk in office.transform)
            {
                if(!desk.name.EndsWith("DualMonitorDesk") || !desk.Find("spiral_ledger")) continue;
                if(!desk.Find("power_bar"))
                {
                    ChildModel(desk,"power_bar",new Vector3(.42f,0,.19f),90);
                    ChildModel(desk,"memo_pad",new Vector3(-.64f,.75f,-.30f),-12+index*3);
                    if(index%3==0)
                    {
                        var lamp=new GameObject("TaskLamp").transform;
                        BuildBankerLamp(lamp,Vector3.zero);
                        lamp.SetParent(desk,false);
                        lamp.localPosition=new Vector3(-.73f,.75f,.26f);
                    }
                }
                index++;
            }
            var hallObject = GameObject.Find("Floor1_GroundHallAndTechStairs");
            if (!hallObject) throw new InvalidOperationException("Cannot finish Floor 1 hardware without the ground hall.");
            var hall = hallObject.transform;
            var steel=RuntimeModelLoader.CreateUrpLitMaterial(Color.white,.78f,.47f);
            steel.SetTexture("_BaseMap",AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Textures/Architecture/lift_satin_grain.png"));
            var stainless=SaveGeneratedMat("LiftSatinStainless",steel);
            foreach(Transform part in hall)
                if((part.name=="LiftLeaf" || part.name=="LiftHead" || part.name=="LiftJamb") &&
                    part.TryGetComponent<Renderer>(out var liftSurface))
                    liftSurface.sharedMaterial=stainless;
            if(!hall.Find("LiftReveal"))
            {
                foreach(float z in new[]{-3.55f,-.45f})
                    CreateBoxMesh(hall,"LiftReveal",new Vector3(1.827f,-2.45f,z),new Vector3(.087f,2.70f,.085f),mats["travertine_honed"],false);
                CreateBoxMesh(hall,"LiftReveal",new Vector3(1.827f,-1.068f,-2),new Vector3(.087f,.064f,3.19f),mats["travertine_honed"],false);
                var cool=CreatePointLight(hall,"LiftPortalFill",new Vector3(.76f,-1.83f,-2.65f),new Color(.60f,.76f,1),2.3f,3);
                cool.type=LightType.Spot;cool.spotAngle=96;cool.innerSpotAngle=52;
                cool.transform.rotation=Quaternion.LookRotation(new Vector3(1,-.23f,.32f));
                for(int tile=0;tile<6;tile++) for(int ridge=0;ridge<4;ridge++)
                    CreateBoxMesh(hall,"TactileFloorBar",new Vector3(-5.89f+(ridge-1.5f)*.048f,-3.7975f,-1.45f+tile*.31f),
                        new Vector3(.022f,.005f,.24f),stainless,false);
            }
            var transom=hall.Find("lift_indicator_err");
            if(transom) transom.localPosition=new Vector3(1.826f,-.84f,-2f);
            var exitFace=hall.Find("ExitBlade/ExitBladeInset");
            if(exitFace && exitFace.TryGetComponent<Renderer>(out var exitSurface))
                exitSurface.sharedMaterial=SaveGeneratedMat("ExitBladeEnamel",
                    RuntimeModelLoader.CreateUrpLitMaterial(new Color32(16,75,48,255),.12f,.42f,new Color(.004f,.048f,.015f)));
            var cabinet=hall.Find("f1_prop_fire_cabinet_pk");
            if(cabinet)
            {
                var enamel=SaveGeneratedMat("FireCabinetOxbloodEnamel",
                    RuntimeModelLoader.CreateUrpLitMaterial(new Color32(159,36,30,255),.32f,.48f));
                foreach(var renderer in cabinet.GetComponentsInChildren<MeshRenderer>())
                {
                    var slots=renderer.sharedMaterials;
                    for(int i=0;i<slots.Length;i++)
                        if(slots[i] && (slots[i].name=="PK_BrushedSteel" || slots[i].name=="PK_BronzeFrame"))
                            slots[i]=enamel;
                    renderer.sharedMaterials=slots;
                }
            }
            if(!hall.Find("SconceDownBeam"))
            {
                foreach(var fixture in hall.GetComponentsInChildren<Transform>())
                {
                    if(fixture.name!="f1_prop_wall_sconce_bronze") continue;
                    foreach(float direction in new[]{-1f,1f})
                    {
                        var offset=fixture.forward*.14f;
                        var beam=CreatePointLight(hall,direction<0?"SconceDownBeam":"SconceUpBeam",
                            fixture.position+offset+Vector3.up*(direction*.21f),Color.white,2.8f,2.25f,3000);
                        beam.type=LightType.Spot;beam.innerSpotAngle=30;beam.spotAngle=58;
                        beam.transform.rotation=Quaternion.LookRotation(Vector3.up*direction-fixture.forward*.15f,fixture.forward);
                    }
                }
            }
            if(!hall.Find("lift_call_station"))
                ChildModel(hall,"lift_call_station",new Vector3(1.766f,-2.55f,-3.78f),-90);
        }

        static GameObject ArchPlate(Transform parent,string name,string caption,Vector3 face,float yaw,float w,float h,Dictionary<string,Material> mats)
        {
            var q=Quaternion.Euler(0,yaw,0);
            var assembly=new GameObject(name);
            // Start in world metres, with axes aligned to the face. A sliding pane parent has
            // nonuniform mesh scale; preserving the world transform prevents giant door plates.
            assembly.transform.SetPositionAndRotation(face,q);
            assembly.transform.SetParent(parent,true);
            parent=assembly.transform;
            // Folded enamel cassette on a concealed rail: physical edge, no luminous border.
            bool identity=name.StartsWith("arch_entropic_office");
            if(identity)
            {
                var carrier=PlaceModel(parent,"plaque_bezel",face+q*Vector3.back*.005f,0,"Floor1_AAA/Arch_Detail");
                carrier.name=name+"FoldedBronzeReturn";carrier.transform.rotation=q;
                carrier.transform.localScale=new Vector3(w,h/.40f,.020f/.032f);
                var edge=SaveGeneratedMat("SignBrushedBronzeReturn",RuntimeModelLoader.CreateUrpLitMaterial(new Color32(155,132,91,255),.72f,.32f));
                foreach(var renderer in carrier.GetComponentsInChildren<Renderer>())renderer.sharedMaterial=edge;
                if(name=="arch_entropic_office_w" || name=="arch_entropic_office_e")
                {
                    // Concealed cassette pads bridge the 3 mm return-to-wall gap.
                    foreach(int side in new[]{-1,1})
                    {
                        var mount=PlaceModel(parent,"plaque_bezel",face+q*new Vector3(side*.55f,0,.005f),0,"Floor1_AAA/Arch_Detail");
                        mount.name="ConcealedWingWallMount";mount.transform.rotation=q;
                        mount.transform.localScale=new Vector3(.10f,.06f/.40f,.012f/.032f);
                        foreach(var renderer in mount.GetComponentsInChildren<Renderer>())renderer.sharedMaterial=edge;
                    }
                }
            }
            var plate=PlaceModel(parent,"plaque_bezel",face,0,"Floor1_AAA/Arch_Detail");
            plate.name=name+"SatinPlate";
            plate.transform.SetPositionAndRotation(face+q*Vector3.back*(identity?.017f:0),q);
            plate.transform.localScale=new Vector3(w-(identity?.008f:0),(h-(identity?.008f:0))/.40f,(identity?.003f:SatinPlateThickness)/.032f);
            if(name=="tech_section_gate")
            {
                // A machined bridge is bolted to the central mullion, clear of the glass.
                var mount=PlaceModel(parent,"plaque_bezel",face+q*Vector3.forward*.022f,0,"Floor1_AAA/Arch_Detail");
                mount.name="GateMullionMount";mount.transform.rotation=q;
                mount.transform.localScale=new Vector3(w+.06f,(h+.06f)/.40f,.04f/.032f);
                foreach(var renderer in mount.GetComponentsInChildren<Renderer>())renderer.sharedMaterial=mats["architectural_bronze"];
            }
            bool exit=name=="ExitBlade";
            var surface=SaveGeneratedMat(exit?"SignSafetyGreen":identity?"SignIdentityEnamel":"SignSatinChampagne",
                RuntimeModelLoader.CreateUrpLitMaterial(exit?new Color32(16,75,48,255):identity?new Color32(35,47,45,255):new Color32(192,174,139,255),identity?.05f:exit?.05f:.64f,identity?.36f:.27f));
            foreach(var renderer in plate.GetComponentsInChildren<Renderer>())
            {
                var slots=renderer.sharedMaterials;
                for(int i=0;i<slots.Length;i++)slots[i]=surface;
                renderer.sharedMaterials=slots;
            }
            if(!identity) foreach(int x in new[]{-1,1}) foreach(int y in new[]{-1,1})
            {
                var screw=PlaceModel(parent,"plaque_pin",face+q*new Vector3(x*(w/2-.018f),y*(h/2-.018f),-.004f),0,"Floor1_AAA/Arch_Detail");
                screw.name=name+"Fastener";
                screw.transform.rotation=q*Quaternion.Euler(0,180,0);
                screw.transform.localScale=Vector3.one*.45f;
            }
            var text=new GameObject(name+"Inscription",typeof(RectTransform)).AddComponent<TMPro.TextMeshPro>();
            text.transform.SetParent(parent,false);
            text.transform.SetPositionAndRotation(face+q*Vector3.back*(identity?.019f:.004f),q);
            text.rectTransform.sizeDelta=new Vector2(w-.075f,h-.035f);
            text.font=OfficeSignageBuilder.LoadUnboundedPlateFont();text.text=CleanOfficeCaption(caption);text.alignment=TMPro.TextAlignmentOptions.Center;
            text.characterSpacing=2;text.enableAutoSizing=true;text.fontSizeMin=.1f;text.fontSizeMax=9;
            text.color=(exit||identity)?new Color32(245,238,214,255):new Color32(37,39,35,255);
            text.ForceMeshUpdate();
            return assembly;
        }

        static void ConfigureReceptionNameplate(Transform nameplate,Transform counter)
        {
            nameplate.SetPositionAndRotation(counter.position+new Vector3(.23f,1.030f,-.377f),Quaternion.Euler(15,0,0));
            var parent=nameplate.parent;
            foreach(string part in new[]{"HRNameplateDeskBase","HRNameplateRearSupport"})
            {
                var existing=parent.Find(part);
                if(existing)UnityEngine.Object.DestroyImmediate(existing.gameObject);
            }
            var metal=SaveGeneratedMat("SignStandSatinMetal",RuntimeModelLoader.CreateUrpLitMaterial(new Color32(149,139,117,255),.75f,.30f));
            var basePlate=PlaceModel(parent,"plaque_bezel",counter.position+new Vector3(.23f,.967f,-.35f),0,"Floor1_AAA/Arch_Detail");
            basePlate.name="HRNameplateDeskBase";basePlate.transform.rotation=Quaternion.Euler(90,0,0);
            basePlate.transform.localScale=new Vector3(.53f,.13f/.4f,.006f/.032f);
            var rear=PlaceModel(parent,"plaque_bezel",counter.position+new Vector3(.23f,1.026f,-.316f),0,"Floor1_AAA/Arch_Detail");
            rear.name="HRNameplateRearSupport";rear.transform.rotation=Quaternion.Euler(-28,0,0);
            rear.transform.localScale=new Vector3(.48f,.13f/.4f,.004f/.032f);
            foreach(var model in new[]{basePlate,rear})foreach(var r in model.GetComponentsInChildren<Renderer>())r.sharedMaterial=metal;
        }

        static string CleanOfficeCaption(string caption)
        {
            if(caption=="ЭНТРОПИК • ОФИС" || caption=="ЭНТРОПИК / ОФИС")return "ЭНТРОПИК";
            return caption.Replace(" • "," / ").Replace(" · "," / ").Replace("↗","→");
        }

        [MenuItem("HowToVibeCoder/Refresh Office Signage Only")]
        public static void ApplyOfficeSignageRefresh()
        {
            MuteBatchAudio();
            var scene=EditorSceneManager.OpenScene(ScenePath);
            var mats=CreateArchitecturalMaterials();
            var records=new List<(GameObject Old,Transform Parent,string Name,string Caption,Vector3 Face,Quaternion Rotation,float Width,float Height)>();
            foreach(var text in UnityEngine.Object.FindObjectsByType<TMPro.TextMeshPro>(FindObjectsSortMode.None))
            {
                if(!text.name.EndsWith("Inscription") || !text.transform.parent)continue;
                var old=text.transform.parent;
                bool thin=old.Find(old.name+"SatinPlate")!=null;
                var size=text.rectTransform.sizeDelta;
                float w=size.x+(thin ? .075f : .095f),h=size.y+(thin ? .035f : .044f);
                if(old.name=="arch_entropic_office"){w=2.45f;h=.32f;}
                if(old.name=="arch_entropic_office_w" || old.name=="arch_entropic_office_e"){w=1.65f;h=.27f;}
                if(old.name=="arch_server_noc" || old.name=="arch_tech_section"){w=1.9f;h=.14f;}
                if(old.name=="tech_section_gate"){w=.72f;h=.22f;}
                if(old.name.StartsWith("decal_door_") || old.name=="meeting" || old.name=="coworking")
                {
                    // The west exit and a room frieze share the service localization key, not the hardware.
                    bool westExit=old.name=="decal_door_service" && Mathf.Abs(text.transform.forward.x)>.9f;
                    w=westExit ? 1.92f : 1.30f;
                    h=westExit ? .35f : .23f;
                }
                // Current cassettes store the mounting datum on their root. Recover it from
                // the text offset only on legacy assemblies, never from a scaled TMP child.
                var face=thin ? old.position : text.transform.position+text.transform.forward*.023f;
                var rotation=thin ? old.rotation : text.transform.rotation;
                if(old.name=="arch_server_noc" || old.name=="arch_tech_section")
                {
                    float side=old.name=="arch_server_noc" ? -1f : 1f;
                    face=new Vector3(side*7.05f,3.28f,-7.4f)-text.transform.forward*.124f;
                }
                if(old.name=="tech_section_gate")
                {
                    if(!old.parent) throw new InvalidOperationException("The tech section sign has no sliding leaf mount.");
                    face=old.parent.position-text.transform.forward*.155f;
                }
                if(old.name=="arch_entropic_office_w" || old.name=="arch_entropic_office_e")
                {
                    float side=old.name.EndsWith("_e") ? 1f : -1f;
                    face=new Vector3(side*9.60f,3.55f,8.05f)-text.transform.forward*.128f;
                }
                if(old.name=="StairDirectory"){w=.52f;h=.45f;face=new Vector3(-4.68f,-3.8f+1.72f,.413f);}
                if(old.name=="ExitBlade")face=new Vector3(-4.60f,-3.8f+2.66f,-.09f);
                records.Add((old.gameObject,old.parent,old.name,CleanOfficeCaption(text.text),face,rotation,w,h));
            }
            foreach(var record in records)
            {
                UnityEngine.Object.DestroyImmediate(record.Old);
                var sign=ArchPlate(record.Parent,record.Name,record.Caption,record.Face,record.Rotation.eulerAngles.y,record.Width,record.Height,mats);
                sign.transform.rotation=record.Rotation;
                if(record.Name=="stair_mid_sign") sign.transform.localScale=new Vector3(StairMidSignWidthScale,1f,1f);
            }
            foreach(var node in UnityEngine.Object.FindObjectsByType<Transform>(FindObjectsSortMode.None))
            {
                if(!node) continue; // An obsolete parent can already have removed this child.
                bool obsolete=node.name=="CorporateSign_MattePlate" || node.name=="CorporateSign_OrangeBar";
                bool framed=(node.name=="Backing" || node.name=="BrassBezel") && node.parent && node.parent.parent && node.parent.parent.name=="Floor1_ZoneArchPlaques";
                if(obsolete || framed)UnityEngine.Object.DestroyImmediate(node.gameObject);
            }
            var exitRods=UnityEngine.Object.FindObjectsByType<Transform>(FindObjectsSortMode.None)
                .Where(rod=>rod.name=="ExitDropRod").OrderBy(rod=>rod.position.x).ToArray();
            for(int i=0;i<exitRods.Length;i++)
            {
                var rod=exitRods[i];
                var p=rod.position;p.x=i==0 ? -4.81f : -4.39f;p.z=-.08f;p.y=-3.8f+(2.76f+3.46f)*.5f;rod.position=p;
                var scale=rod.localScale;scale.y=.35f;rod.localScale=scale;
            }
            var sanctuary=GameObject.Find("HR_Veronika_SanctuaryArchitecture");
            if(sanctuary)
            {
                var legacy=sanctuary.transform.Find("decal_arcana_banner");
                if(legacy)UnityEngine.Object.DestroyImmediate(legacy.gameObject);
                var department=sanctuary.transform.Find("HRDepartmentPlate");
                if(department)UnityEngine.Object.DestroyImmediate(department.gameObject);
                ArchPlate(sanctuary.transform,"HRDepartmentPlate","ОТДЕЛ КАДРОВ",new Vector3(0,3.10f,15.19f),0,1.72f,.28f,mats);
                var counter=sanctuary.transform.Find("f1_reception_desk");
                var nameplate=sanctuary.transform.Find("HRNameplate");
                if(counter && nameplate)ConfigureReceptionNameplate(nameplate,counter);
            }
            foreach(var canvas in UnityEngine.Object.FindObjectsByType<Canvas>(FindObjectsSortMode.None))
            {
                if(canvas.name!="buffet" || canvas.renderMode!=RenderMode.WorldSpace)continue;
                var mount=canvas.transform.parent;
                if(!mount) throw new InvalidOperationException("The buffet sign has no fascia mount.");
                var bezel=mount.Find("HeaderBrassBezel");
                if(bezel)UnityEngine.Object.DestroyImmediate(bezel.gameObject);
                UnityEngine.Object.DestroyImmediate(canvas.gameObject);
                ArchPlate(mount,"buffet","ЭНТРОПИК БУФЕТ 24/7",mount.TransformPoint(new Vector3(0,2.91f,1.339f)),-90,2.40f,.25f,mats);
            }
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene))
                throw new System.IO.IOException("Cannot save refreshed Floor 1 signage.");
            AssetDatabase.SaveAssets();
            Debug.Log("[OfficeSignage] Refreshed "+records.Count+" physical signs; architecture preserved.");
        }

        static GameObject BuildSign(Transform parent,string key,string caption,Vector3 pos,float yaw,float width,float height,Dictionary<string,Material> mats)
        {
            if (key.StartsWith("arch_") || key=="floor1_stair_exit" || key=="buffet") return ArchPlate(parent,key,caption,pos,yaw,width,height,mats);
            var canvas=new GameObject(key,typeof(RectTransform),typeof(Canvas)).GetComponent<Canvas>();
            canvas.renderMode=RenderMode.WorldSpace;
            var rt=(RectTransform)canvas.transform;
            rt.SetParent(parent,false);
            rt.SetPositionAndRotation(pos,Quaternion.Euler(0,yaw,0));
            rt.localScale=Vector3.one*.002f;
            rt.sizeDelta=new Vector2(width,height)*500;
            var art=AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Art/Decals/"+key+".png");
            if(art)
            {
                var img=canvas.gameObject.AddComponent<RawImage>(); img.texture=art; img.raycastTarget=false;
            }
            else
            {
                var bg=canvas.gameObject.AddComponent<Image>(); bg.color=key.Contains("arcana")?new Color32(99,26,51,255):new Color32(44,32,34,255);
                var label=new GameObject("Inscription",typeof(RectTransform)).AddComponent<Text>();
                label.rectTransform.SetParent(rt,false);
                label.rectTransform.anchorMin=Vector2.zero;label.rectTransform.anchorMax=Vector2.one;
                label.rectTransform.offsetMin=new Vector2(10,4);label.rectTransform.offsetMax=new Vector2(-10,-4);
                label.font=AssetDatabase.LoadAssetAtPath<Font>("Assets/Fonts/01_Unbounded.ttf");
                label.text=key.Contains("arcana")?"☾\nA R C A N A":caption;
                label.resizeTextForBestFit=true;label.resizeTextMaxSize=Mathf.RoundToInt(Mathf.Min(rt.sizeDelta.y*.72f,rt.sizeDelta.x*.16f));
                label.alignment=TextAnchor.MiddleCenter;label.color=new Color32(255,218,152,255);
            }
            return canvas.gameObject;
        }
    }
}
