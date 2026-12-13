#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using HowToVibeCoder.Audio;
using HowToVibeCoder.Coop;
using HowToVibeCoder.Core;
using HowToVibeCoder.Floor3;
using HowToVibeCoder.Floor4;
using HowToVibeCoder.Player;
using HowToVibeCoder.UI;
using HowToVibeCoder.VFX;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace HowToVibeCoder.Editor
{
    /// <summary>Two separate authored offices: a nocturnal GPU trading floor and a two-storey security bunker.</summary>
    public static class UpperFloorSceneBuilder
    {
        public const string Floor3Path="Assets/Scenes/Floor3_Fintech.unity";
        public const string Floor4Path="Assets/Scenes/Floor4_Security.unity";
        static int _floor;
        static HowToVibeCoder.Narrative.LunEmergencyExitPresentation _lunExit;
        static Transform _root,_props;
        static string Cad=>"Assets/Models/Floor"+_floor+"_CAD/";

        [MenuItem("HowToVibeCoder/Build Floor 3 Fintech Scene")]
        public static void BuildFloor3()
        {
            var entry=Begin(3);
            var shaftCover=Architecture3();
            Gameplay3(entry,shaftCover);
            TradingSwitchgear.Fit(_props);
            DepartmentEnvironmentFitoutBuilder.Build(3,_props);
            FinishTradingDisplays();
            Systems();
            Lighting();
            DepartmentSpatialDepthBuilder.Build(3);
            UpperFloorTaskLightingBuilder.PolishReadability(3);
            TradingConcourse.Apply(_root);
            TradingArchive.Fit(_root);
            TradingRackService.Fit(_props);
            Save(Floor3Path);
        }
        [MenuItem("HowToVibeCoder/Build Floor 4 Security Scene")]
        public static void BuildFloor4()
        {
            var entry=Begin(4);
            Architecture4();
            Gameplay4(entry);
            DepartmentEnvironmentFitoutBuilder.Build(4,_props);
            Systems();
            Lighting();
            DepartmentSpatialDepthBuilder.Build(4);
            SecurityWorkZonesBuilder.BuildForScene(_root);
            UpperFloorTaskLightingBuilder.PolishReadability(4);
            SecurityPassageBuilder.Apply(_root);
            SecurityCeiling.Apply(_root);
            SecurityAuditIsland.Apply(_root);
            SecurityServiceBench.Apply(_root);
            Save(Floor4Path);
        }

        static Transform Begin(int floor)
        {
            if(Application.isBatchMode) AudioListener.volume = 0f;
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);_floor=floor;_lunExit=null;
            foreach(var name in floor==3?new[]{"f3_gpu_rack","f3_floor","f3_wall","f3_valve_body","f3_valve_wheel"}:new[]{"f4_floor","f4_wall","f4_staircase","f4_camera_drone"})
                if(!AssetDatabase.LoadAssetAtPath<GameObject>(Cad+name+".glb"))throw new FileNotFoundException(Cad+name);
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
            _root=new GameObject("Floor"+floor+"_Architecture").transform;_props=new GameObject("Floor"+floor+"_Props").transform;
            OfficeSignageBuilder.LoadUnboundedPlateFont();
            if(!AssetDatabase.IsValidFolder("Assets/Materials/UpperFloors"))AssetDatabase.CreateFolder("Assets/Materials","UpperFloors");
            MaterialAsset("UpperFloorSignSatin", () =>
            {
                if (!RuntimeModelLoader.UrpLitShader) throw new InvalidOperationException("No supported sign material shader.");
                return RuntimeModelLoader.CreateUrpLitMaterial(new Color32(171,186,192,255),.72f,.30f);
            });
            var entry=Anchor("F"+floor+"_Entry",new Vector3(0,0,20));
            Anchor("F"+floor+"_Exit",new Vector3(0,0,-22));
            return entry;
        }

        static Transform Anchor(string name,Vector3 position,Transform parent=null)
        {
            var t=new GameObject(name).transform;t.SetParent(parent?parent:_props,false);t.position=position;return t;
        }
        static GameObject Place(string id,Vector3 pos,float yaw=0,Vector3? scale=null,bool collision=false,Transform parent=null,string folder=null)
        {
            string path=(folder??Cad)+id+".glb";var prefab=AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if(!prefab)throw new FileNotFoundException(path);
            var go=InstantiateModel(prefab,path,id,parent);
            go.transform.SetPositionAndRotation(pos,Quaternion.Euler(0,yaw,0));go.transform.localScale=scale??Vector3.one;
            if(id=="f3_wall" || id=="f4_wall") DepartmentWallMaterialBuilder.Apply(go,id);
            if(collision)BoundsCollider(go);return go;
        }
        static GameObject InstantiateModel(GameObject prefab,string path,string name,Transform parent)
        {
            var go=PrefabUtility.InstantiatePrefab(prefab,parent?parent:_props) as GameObject;
            if(!go)throw new InvalidOperationException("Could not instantiate model: "+path);
            go.name=name;
            return go;
        }
        static Bounds MeshBoundsIn(GameObject model,Transform space)
        {
            bool first=true;Bounds b=default;
            foreach(var mf in model.GetComponentsInChildren<MeshFilter>())
            {
                if(!mf.sharedMesh)continue;var m=mf.sharedMesh.bounds;
                for(int i=0;i<8;i++)
                {
                    var p=new Vector3((i&1)==0?m.min.x:m.max.x,(i&2)==0?m.min.y:m.max.y,(i&4)==0?m.min.z:m.max.z);
                    p=space.InverseTransformPoint(mf.transform.TransformPoint(p));
                    if(first){b=new Bounds(p,Vector3.zero);first=false;}else b.Encapsulate(p);
                }
            }
            if(first)throw new InvalidOperationException("No mesh for collider bounds: "+model.name);
            return b;
        }
        static void BoundsCollider(GameObject go)
        {
            var bounds=MeshBoundsIn(go,go.transform);
            var collider=go.AddComponent<BoxCollider>();
            collider.center=bounds.center;
            collider.size=bounds.size;
        }
        static BoxCollider Physics(string name,Vector3 center,Vector3 size,Transform parent=null,bool trigger=false)
        {
            var t=Anchor(name,center,parent);var c=t.gameObject.AddComponent<BoxCollider>();c.size=size;c.isTrigger=trigger;return c;
        }
        static GameObject Character(string name,Vector3 pos,float yaw,float height,Transform parent=null)
        {
            string folder="Assets/Models/Floor"+_floor+"_Characters/";
            string path=folder+name+".glb";
            var prefab=AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if(!prefab){Debug.LogWarning("[Floor"+_floor+"] Unique character art still required: "+name);return null;}
            var go=InstantiateModel(prefab,path,name,parent);
            go.transform.SetPositionAndRotation(pos,Quaternion.Euler(0,yaw,0));
            CharacterAnimationBuilder.AttachLoopingIdle(go,path);
            CharacterAnimationBuilder.FitActualGeometry(go,pos,height);
            CharacterAnimationBuilder.AttachNativeLod(go,path);
            return go;
        }
        static void Label(string name,string text,Vector3 pos,float yaw=0,float width=1.8f,float height=.23f)
        {
            OfficeSignageBuilder.Plate(_props,name,text,pos,Quaternion.Euler(0,yaw,0),width,height,
                new Color32(171,186,192,255),new Color32(18,30,38,255));
        }
        static void DeskLabel(string name,string text,Vector3 tablePoint,float yaw,float width,float height)
        {
            OfficeSignageBuilder.DeskStand(_props,name,text,tablePoint,yaw,width,height,
                new Color32(171,186,192,255),new Color32(18,30,38,255));
        }
        static void CommonPortals()
        {
            Place("f"+_floor+"_wall_closure",Vector3.zero,parent:_root);
            var entry=Place("elevator_lobby_facade_floor"+_floor,new Vector3(0,0,22.7f),180,parent:_root,folder:"Assets/Models/Environment/");
            var exit=Place("elevator_lobby_facade_floor"+_floor,new Vector3(0,0,-23),0,parent:_root,folder:"Assets/Models/Environment/");
            UpperLiftCabinBuilder.Attach(entry, brassPortal: true);
            var exitCabin=UpperLiftCabinBuilder.Attach(exit, brassPortal: true);
            if(_floor==4)_lunExit=LunSceneBuilder.AttachExit(exit,exitCabin);
            foreach(var portal in new[]{entry,exit})foreach(var r in portal.GetComponentsInChildren<Renderer>())
                if(r.name.IndexOf("marquee",StringComparison.OrdinalIgnoreCase)>=0)r.enabled=false;
            Label("F"+_floor+"_Title",_floor==3?"03  КРИПТО И GPU-ФЕРМА":"04  БЕЗОПАСНОСТЬ И NDA",
                entry.transform.TransformPoint(new Vector3(0,3.20f,.742f)),0,2.50f,.32f);
            Label("F"+_floor+"_LiftLabel","ЛИФТОВОЙ ХОЛЛ",exit.transform.TransformPoint(new Vector3(0,3.20f,.742f)),180,2.50f,.32f);
        }
        static Material MaterialAsset(string name, Func<Material> create)
        {
            string path = "Assets/Materials/UpperFloors/" + name + ".asset";
            var stored = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (stored && stored.shader && stored.shader.isSupported && stored.shader.name != "Hidden/InternalErrorShader") return stored;
            if (!stored && File.Exists(path)) throw new InvalidOperationException("Could not load material: " + path);
            var material = create();
            try
            {
                if (stored)
                {
                    EditorUtility.CopySerialized(material, stored);
                    stored.name = name;
                    EditorUtility.SetDirty(stored);
                    return stored;
                }
                AssetDatabase.CreateAsset(material, path);
                if (AssetDatabase.GetAssetPath(material) != path) throw new IOException("Could not save material: " + path);
                return material;
            }
            finally
            {
                if (!AssetDatabase.Contains(material)) UnityEngine.Object.DestroyImmediate(material);
            }
        }

        static Transform Architecture3()
        {
            for(int x=-25;x<=25;x+=2)for(int z=-23;z<=23;z+=2)
            {
                if(Mathf.Abs(x)<4 && z>=-19 && z<=-13)continue;
                Place("f3_floor",new Vector3(x,0,z),parent:_root);
            }
            Physics("WestFloor",new Vector3(-15,-.1f,0),new Vector3(22,.2f,48));
            Physics("EastFloor",new Vector3(15,-.1f,0),new Vector3(22,.2f,48));
            Physics("SouthFloor",new Vector3(0,-.1f,6),new Vector3(8,.2f,36));
            Physics("NorthFloor",new Vector3(0,-.1f,-22),new Vector3(8,.2f,4));
            // The dark shaft is visible below a physical structural glass cover; no invisible walkable bridge.
            Place("f3_floor",new Vector3(0,-2.5f,-16),scale:new Vector3(4,1,4),parent:_root);
            Physics("ShaftFloor",new Vector3(0,-2.6f,-16),new Vector3(8,.2f,8));
            var lid=Anchor("F3_ShaftCover",new Vector3(0,0,-16),_root);
            for(int x=-1;x<=1;x+=2)for(int z=-1;z<=1;z+=2)
            {
                var pane=Place("f3_server_cage",new Vector3(x*2,-.03f,-16+z*2),0,new Vector3(4f/3,4f/3,1),parent:lid);
                pane.transform.rotation=Quaternion.Euler(90,0,0);pane.transform.position+=Vector3.back*2;
            }
            var cover=lid.gameObject.AddComponent<BoxCollider>();cover.center=new Vector3(0,-.06f,0);cover.size=new Vector3(8,.12f,8);
            Place("f3_pit_rim",new Vector3(0,.01f,-16),parent:_root);
            for(int x=-24;x<=24;x+=4)foreach(int side in new[]{-1,1})
            {
                if(Mathf.Abs(x)>4)Place("f3_wall",new Vector3(x,0,side*24),side<0?0:180,collision:true,parent:_root);
                else if(x!=0)Place("f3_wall",new Vector3(Mathf.Sign(x)*5.2f,0,side*24),side<0?0:180,new Vector3(.4f,1,1),true,_root);
            }
            for(int z=-22;z<=22;z+=4)
            {
                Place("f3_wall",new Vector3(-26,0,z),90,collision:true,parent:_root);
                Place("f2_window_bay",new Vector3(26,0,z),90,new Vector3(1,1.1f,1),true,_root,"Assets/Models/Floor2_CAD/");
            }
            DepartmentEnvironmentFitoutBuilder.BuildCeiling(3,_root);
            BuildCityRooflight(24, -6, 3);

            const string deskware = "Assets/Models/Floor1_AAA/Arch_Detail/";
            const string plants = "Assets/Models/OfficePlants/";
            var marketFinishes = AssetDatabase.LoadAllAssetsAtPath(Cad + "f3_trading_terminal_0.glb").OfType<Material>().ToArray();
            var candles = marketFinishes.Single(m => m.name == "LCD market_0.png");
            var orderBook = marketFinishes.Single(m => m.name == "LCD market_1.png");
            var succulentFinish = AssetDatabase.LoadAllAssetsAtPath(plants + "potted_plant_04_LOD0.glb").OfType<Material>()
                .Single(m => m.name == "potted_plant_04");
            var heatSignal = AssetDatabase.LoadAllAssetsAtPath(Cad + "f3_gpu_rack.glb").OfType<Material>()
                .Single(m => m.name == "GPU heat");
            var graphite = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/Generated/FixGraphiteMetal.mat");
            var amberLed = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/Generated/EntropicOrangeLedLine.mat");
            var lettering = OfficeSignageBuilder.LoadUnboundedPlateFont();

            void Print(Transform parent, string caption, Vector3 localPosition, Quaternion rotation, Vector2 size)
            {
                var text = new GameObject(caption, typeof(RectTransform)).AddComponent<TMPro.TextMeshPro>();
                text.transform.SetParent(parent, false);
                text.transform.localPosition = localPosition;
                text.transform.localRotation = rotation;
                text.rectTransform.sizeDelta = size;
                text.font = lettering;
                text.text = caption;
                text.color = new Color32(239, 230, 199, 255);
                text.alignment = TMPro.TextAlignmentOptions.Center;
                text.textWrappingMode = TMPro.TextWrappingModes.NoWrap;
                text.fontSizeMin = .05f;
                text.fontSizeMax = 1.5f;
                text.enableAutoSizing = true;
                text.ForceMeshUpdate();
            }

            int deskIndex = 0;
            foreach(float x in new[]{-20f,-15f,-10f})foreach(float z in new[]{13f,7f,1f})
            {
                bool riskDesk = deskIndex % 2 == 0;
                var terminal = Place(riskDesk ? "f3_trading_terminal_0" : "f3_trading_terminal_1", new Vector3(x,0,z), collision:true);
                // Both banks show candles and bid/ask columns. Keep one localized live-preview
                // slot in the middle; the third LCD retains its risk or cooling dashboard.
                if (!riskDesk)
                {
                    foreach (var screen in terminal.GetComponentsInChildren<MeshRenderer>())
                    {
                        var original = screen.sharedMaterials;
                        var slots = original.Select(m => m.name switch
                        {
                            "LCD market_3.png" => candles,
                            "LCD market_4.png" => orderBook,
                            _ => m
                        }).ToArray();
                        if (original.SequenceEqual(slots)) continue;
                        screen.sharedMaterials = slots;
                        PrefabUtility.RecordPrefabInstancePropertyModifications(screen);
                    }
                }

                // Both CAD variants already have individual keycaps and a wheeled mouse at +Z.
                // Keep that input area open. All deskware rests on the .795 m composite top.
                var top = new Vector3(x, .795f, z);
                float side = riskDesk ? 1f : -1f;
                var folders = Place("intake_folders", top + new Vector3(side * 1.01f, 0, .25f),
                    side * 86f, parent:terminal.transform, folder:deskware);
                Print(folders.transform, riskDesk ? "IPO" : "ISDA", new Vector3(-.008f, .030f, .035f),
                    Quaternion.Euler(90, 180, 0), new Vector2(.115f, .039f));
                Place("f1_cad_desk_lamp", top + new Vector3(side * 1.01f, 0, .038f),
                    scale:Vector3.one * .71f, parent:terminal.transform, folder:deskware);
                Place("porcelain_cup", top + new Vector3(-side * (.88f + .07f * (deskIndex % 3)), 0, .22f),
                    35f * deskIndex, parent:terminal.transform, folder:deskware);
                Place("memo_pad", top + new Vector3(-side * .74f, 0, .32f),
                    side * 8f, parent:terminal.transform, folder:deskware);
                if (deskIndex % 3 != 1)
                {
                    // This small prop uses the low mesh with the species' original UV atlas.
                    var plant = Place("potted_plant_04_LOD2", top + new Vector3(-side * 1.21f, 0, .03f),
                        deskIndex * 51f, Vector3.one * .62f, parent:terminal.transform, folder:plants);
                    foreach (var renderer in plant.GetComponentsInChildren<MeshRenderer>())
                    {
                        renderer.sharedMaterial = succulentFinish;
                        PrefabUtility.RecordPrefabInstancePropertyModifications(renderer);
                    }
                }
                Place("f1_ergo_chair",new Vector3(x,0,z+1.1f),180,new Vector3(.9f,.9f,.9f),true,folder:"Assets/Models/Floor1_AAA/");
                deskIndex++;
            }

            void ThermalGauge(Transform rack, string name, string caption, Vector3 position, Quaternion rotation)
            {
                // The rack owns its remote pipe probe too: both lenses follow its actual
                // power/cooling state through Floor3Director, not a painted temperature.
                var gauge = Anchor(name, position, rack);
                gauge.rotation = rotation;
                GatePart(gauge, "InstrumentHousing", Vector3.zero, new Vector3(.30f,.115f,.036f), graphite);
                GatePart(gauge, "ThermalTellTale", new Vector3(-.105f,0,-.021f), new Vector3(.045f,.061f,.009f),
                    heatSignal, animatedFinish:true);
                Print(gauge, caption, new Vector3(.032f,0,-.019f), Quaternion.identity, new Vector2(.172f,.070f));
            }
            // GPU cages: physically separated rows, amber rack fans and copper trunks.
            foreach(float x in new[]{11f,15f,19f,23f})foreach(float z in new[]{11f,5f,-1f,-7f})
            {
                var rack = Place("f3_gpu_rack",new Vector3(x,0,z),0,collision:true);
                ThermalGauge(rack.transform, "ExhaustProbe", "GPU °C",
                    new Vector3(x, 2.141f, z + .486f), Quaternion.Euler(0, 180, 0));
                if (x == 11f)
                {
                    // East supply pipe runs towards -Z in four-metre sections; mount on its middle collar.
                    float collarZ = Mathf.Round((z + 2f) / 4f) * 4f - 2f;
                    ThermalGauge(rack.transform, "SupplyPipeProbe", "IN °C",
                        new Vector3(7.22f, .311f, collarZ), Quaternion.Euler(68, -90, 0));
                }
            }
            foreach(float x in new[]{9f,25f})foreach(float z in new[]{11f,8f,2f,-1f,-7f})Place("f3_server_cage",new Vector3(x,0,z),90,collision:true);
            foreach(float x in new[]{10.5f,13.5f,16.5f,19.5f,22.5f})Place("f3_server_cage",new Vector3(x,0,14),0,collision:true);
            foreach(float x in new[]{10.5f,13.5f,19.5f,22.5f})Place("f3_server_cage",new Vector3(x,0,-10),0,collision:true);
            for(int z=-20;z<=8;z+=4)foreach(int side in new[]{-1,1})Place("f3_copper_trunk",new Vector3(side*7,0,z),0,parent:_root);
            Place("f3_copper_trunk",new Vector3(7,0,12),parent:_root);
            TradingDesk.FitReturns(_root);
            foreach(float x in new[]{-22f,-18f,-14f,14f,18f,22f})Place("f3_coolant_tank",new Vector3(x,0,-18),0,collision:true);
            for(int i=0;i<4;i++)Place("f3_gpu_rack",new Vector3(-2.8f+i*1.85f,-2.4f,-17),0);
            // Service equipment follows the rear wall, preserving the arena and valve approaches.
            foreach(float x in new[]{-22f,-18f,-14f,14f,18f,22f})
            {
                Place("f3_power_cabinet",new Vector3(x,0,-23.45f),0,collision:true);
                Place("f3_copper_trunk",new Vector3(x,0,-22.6f),180,parent:_root);
            }
            foreach(float x in new[]{-22f,-18f,-14f})
            {
                Place("f4_archive_cabinet",new Vector3(x,0,22.95f),180,collision:true,folder:"Assets/Models/Floor4_CAD/");
            }
            BuildEastSkyline();
            CommonPortals();
            var header = OfficeSignageBuilder.Suspended(_props,"F3_Trading","БИРЖЕВАЯ ЛИНИЯ",new Vector3(-15,2.8f,15.2f),180,2.2f,.23f,4.065f,
                new Color32(171,186,192,255),new Color32(245,239,226,255));
            var ticker = OfficeSignageBuilder.Plate(header, "F3_QuoteTape",
                "EXCHANGE FEED / FINTECH     ENT/USD     BID 1.2849     ASK 1.2852",
                header.position + Vector3.down * .275f, header.rotation, 5.65f, .245f,
                new Color32(34,42,40,255), new Color32(255,206,125,255));
            var tapeText = ticker.GetComponentInChildren<TMPro.TextMeshPro>();
            tapeText.textWrappingMode = TMPro.TextWrappingModes.NoWrap;
            tapeText.ForceMeshUpdate();
            GatePart(ticker, "QuoteTapeChassis", new Vector3(0,0,.033f), new Vector3(5.67f,.25f,.062f), graphite);
            GatePart(ticker, "AmberLens", new Vector3(0,-.112f,-.004f), new Vector3(5.57f,.008f,.004f), amberLed);
            foreach (int side in new[]{-1,1})
                GatePart(header, "TapeHanger", new Vector3(side * .792f,-.137f,.012f), new Vector3(.032f,.058f,.030f), graphite);
            Label("F3_Server","ВЫЧИСЛИТЕЛЬНЫЙ КОНТУР",new Vector3(17,2.7f,14.016f),180,2.4f);
            Label("F3_Cooling","КРИОКОНТУР / СЕРВИС",new Vector3(-18,2.6f,-23.896f),180,2.1f);
            return lid;
        }

        static void BuildCityRooflight(int columnX, int firstBayZ, int bayCount)
        {
            const float bay = 4f, windowHeight = 4.4f, rise = .90f;
            const float slabDepth = .12f, frameDepth = .13f;
            const string windows = "Assets/Models/Floor2_CAD/";
            var lantern = Anchor("EastRoofLantern", Vector3.zero, _root);
            for (int i = 0; i < bayCount; i++)
            {
                float z = firstBayZ + bay * i;
                var slab = _root.Cast<Transform>().Single(t => t.name == "f2_ceiling_plain" &&
                    Mathf.Approximately(t.position.x, columnX) && Mathf.Approximately(t.position.z, z));
                float sill = slab.position.y - slabDepth * .5f;
                float west = columnX - bay * .5f, east = columnX + bay * .5f;
                // Stand the original acoustic slab on edge as the west reveal. The hall keeps
                // its registered ceiling bays, but there is no opaque tile behind the roof glass.
                slab.SetPositionAndRotation(new Vector3(west + slabDepth * .5f, sill + rise * .5f, z),
                    Quaternion.Euler(0, 0, 90));
                slab.localScale = new Vector3(rise * .5f, 1, bay * .5f);
                PrefabUtility.RecordPrefabInstancePropertyModifications(slab);

                Place("f2_window_bay", new Vector3(east - frameDepth * .5f, sill, z), 90,
                    new Vector3(1, rise / windowHeight, 1), parent: lantern, folder: windows);
                var roof = Place("f2_window_bay", new Vector3(west, sill + rise + frameDepth * .5f, z),
                    scale: new Vector3(1, bay / windowHeight, 1), parent: lantern, folder: windows);
                roof.transform.rotation = Quaternion.LookRotation(Vector3.up, Vector3.right);
                PrefabUtility.RecordPrefabInstancePropertyModifications(roof.transform);

                var lining = slab.GetComponentInChildren<MeshRenderer>().sharedMaterial;
                if (i == 0) CloseEnd(-1);
                if (i == bayCount - 1) CloseEnd(1);
                void CloseEnd(int side)
                {
                    float clearWidth = bay - slabDepth - frameDepth;
                    GatePart(lantern, "LanternEndReveal",
                        new Vector3(west + slabDepth + clearWidth * .5f, sill + rise * .5f,
                            z + side * (bay - slabDepth) * .5f), new Vector3(clearWidth, rise, slabDepth), lining);
                }
            }
        }

        static void BuildEastSkyline()
        {
            // Both floors look onto the same district, one storey apart. The near spiral crown
            // sits in the balcony rooflight; the lower shoulders read through the trading windows.
            var city = Anchor("F" + _floor + "_NightCitySkyline", Vector3.down * (_floor == 4 ? 4.8f : 0f), _root);
            const string glass = "f1_skyline_glass_tower.glb", spiral = "f1_skyline_evolution.glb";
            Tower(glass,  new Vector3(130, -95, -82), 118,  .69f, -21);
            Tower(glass,  new Vector3(105, -87, -32),  98,  .77f,  14);
            Tower(spiral, new Vector3( 91, -80,   5), 122,  .62f, -19);
            Tower(glass,  new Vector3(145, -87,  45), 107,  .80f,  27);
            Tower(glass,  new Vector3(112, -94,  80), 100,  .72f,  -8);

            void Tower(string model, Vector3 basePosition, float height, float girth, float yaw)
            {
                var tower = Floor1AAAUpgradeIngestor.TryInstantiateNormalized(model, city, height, yaw);
                if (!tower) throw new InvalidOperationException("Missing skyline model: " + model);
                tower.transform.localPosition = basePosition;
                tower.transform.localScale = new Vector3(girth, 1, girth);
            }
        }

        static void FinishTradingDisplays()
        {
            // Share one scene-owned finish per LCD, including the desks facing the opposite aisle.
            // Keep the imported maps and exact material names for localization and the live quote feed.
            var finishes = new Dictionary<Material, Material>();
            foreach (var renderer in _props.GetComponentsInChildren<MeshRenderer>())
            {
                var slots = renderer.sharedMaterials;
                bool changed = false;
                for (int i = 0; i < slots.Length; i++)
                {
                    var source = slots[i];
                    if (!source || !source.name.StartsWith("LCD market_", StringComparison.Ordinal)) continue;
                    if (!finishes.TryGetValue(source, out var display))
                    {
                        DepartmentWallMaterialBuilder.RequirePbr(source, source.name);
                        bool gltf = DepartmentWallMaterialBuilder.UsesGltfPbr(source);
                        display = new Material(source) { name = source.name };
                        // The image, not the reflected desk lamp, supplies the panel's whites.
                        display.SetColor(gltf ? "baseColorFactor" : "_BaseColor", new Color(.32f, .32f, .32f, 1));
                        display.SetColor(gltf ? "emissiveFactor" : "_EmissionColor", new Color(.96f, .96f, .96f, 1));
                        display.SetFloat(gltf ? "roughnessFactor" : "_Smoothness", gltf ? .82f : .18f);
                        finishes.Add(source, display);
                    }
                    slots[i] = display;
                    changed = true;
                }
                if (!changed) continue;
                renderer.sharedMaterials = slots;
                PrefabUtility.RecordPrefabInstancePropertyModifications(renderer);
            }
        }

        static Floor3Station S3(Floor3StationKind kind,string name,Vector3 p,int index=0,Vector3? size=null)
        {
            var s=Anchor("F3_"+name,p).gameObject.AddComponent<Floor3Station>();s.Kind=kind;s.Index=index;
            var c=s.gameObject.AddComponent<BoxCollider>();c.size=size??new Vector3(.85f,1.5f,.7f);c.center=Vector3.up*c.size.y*.5f;c.isTrigger=true;return s;
        }
        static void Gameplay3(Transform entry,Transform shaftCover)
        {
            Character("f3_hr_kristina",new Vector3(-8,0,16),86,1.74f);
            S3(Floor3StationKind.Briefing,"Briefing",new Vector3(-8,0,15.75f),size:new Vector3(.86f,1.8f,1.24f));
            Place("f3_trading_terminal_1",TradingDesk.QuoteDesk,180,collision:true);
            TradingDesk.FitControls(S3(Floor3StationKind.ExchangeFeed,"ExchangeFeed",TradingDesk.QuoteDesk), -1);
            var fuses=new[]{new Vector3(-17,0,9),new Vector3(13,0,3.7f),new Vector3(-18,0,-7)};
            for(int i=0;i<3;i++)
            {
                Place("f3_power_cabinet",fuses[i]+Vector3.back*.3f,collision:true);
                var s=S3(Floor3StationKind.GpuFuse,"Fuse_"+i,fuses[i],i);
                Place("f3_gpu_fuse",fuses[i]+Vector3.up*1.15f,0,new Vector3(2,2,2),parent:s.transform);
            }
            Place("f3_power_cabinet",new Vector3(5,0,8),180,collision:true);S3(Floor3StationKind.PowerPanel,"PowerPanel",new Vector3(5,0,7.5f));
            var valves=new[]{new Vector3(-5,0,-12),new Vector3(5,0,-12),new Vector3(0,0,-20)};
            for(int i=0;i<3;i++)
            {
                var p=valves[i];var s=S3(Floor3StationKind.CryoValve,"CryoValve_"+i,p,i,new Vector3(1.4f,1.4f,.7f));
                Place("f3_valve_body",p,0,collision:true);
                var handle=Place("f3_valve_wheel",p+new Vector3(0,1,.28f),0,parent:s.transform);s.ValveHandle=handle.transform;
                Place("f3_valve_sign_bracket",p,0,folder:"Assets/Models/Floor3_CAD/");
                Label("F3_ValveLabel"+i,"КЛАПАН "+new[]{"I","II","III"}[i],p+new Vector3(1f,.65f,.133f),180,.38f,.12f);
                Hazard3(Floor3HazardKind.CryoMist,i,p+new Vector3(0,.1f,1.3f),new Vector3(3,.3f,2.5f));
            }
            Hazard3(Floor3HazardKind.LiveCable,0,new Vector3(12,.1f,8),new Vector3(3,.3f,1));
            Hazard3(Floor3HazardKind.LiveCable,1,new Vector3(-12,.1f,-5),new Vector3(3,.3f,1));
            Place("f3_trading_terminal_0",TradingDesk.StartDesk,0,collision:true);
            TradingDesk.FitControls(S3(Floor3StationKind.BossStart,"BossStart",TradingDesk.StartDesk), 1);
            var arsenal = Place("upgrade_terminal",new Vector3(-22,0,-1),0,collision:true,folder:"Assets/Models/Upper_CAD/");
            S3(Floor3StationKind.UpgradeTerminal, "UpgradeTerminal", arsenal.transform.TransformPoint(Vector3.forward * .3f),
                size: new Vector3(.6f, 1.67f, .36f));
            Supply3(new Vector3(-22,0,-4),Floor3StationKind.Coffee,"КОФЕ / ПЕРЕРЫВ");
            Supply3(new Vector3(-22,0,-9),Floor3StationKind.ToolSupply,"ПАЯЛЬНИК / СЕРВИС");
            foreach(int side in new[]{-1,1})
            {
                var p=new Vector3(side*3,0,-22);Place("f4_contract_lectern",p,180,collision:true,folder:"Assets/Models/Floor4_CAD/");
                S3(side<0?Floor3StationKind.SettlementFixed:Floor3StationKind.SettlementMarket,"Settlement_"+side,p);
                DeskLabel("F3_SettlementLabel"+side,side<0?"ФИКСИРОВАННЫЙ РАСЧЁТ":"РЫНОЧНЫЙ РАСЧЁТ",p+new Vector3(0,1.11f,.15f),180,.68f,.15f);
            }
            S3(Floor3StationKind.Exit,"ExitStation",new Vector3(0,0,-22),size:new Vector3(1.8f,2,.7f));
            var boss=Anchor("F3_MinerLeviathan",new Vector3(0,0,-15)).gameObject.AddComponent<MinerLeviathanBoss>();
            boss.ShaftCover=shaftCover;
            var visual=Anchor("LeviathanVisual",boss.transform.position,boss.transform);boss.VisualRoot=visual;
            Character("f3_boss_leviathan",boss.transform.position,0,3.4f,visual);
            boss.CoreAnchor=Anchor("LeviathanCore",boss.transform.position+new Vector3(0,1.9f,1.1f),visual);
            var core=Place("f3_reactor_core",boss.CoreAnchor.position,0,parent:boss.CoreAnchor);boss.CoreRenderer=core.GetComponentInChildren<Renderer>();
            boss.CableTips=new Transform[4];for(int i=0;i<4;i++){float a=(45+i*90)*Mathf.Deg2Rad;boss.CableTips[i]=Anchor("CableTip_"+i,boss.transform.position+new Vector3(Mathf.Cos(a)*1.6f,1.4f,Mathf.Sin(a)*1.6f),visual);}
            var director=new GameObject("F3_Gameplay").AddComponent<Floor3Director>();director.EntryAnchor=entry;director.Boss=boss;
        }
        static void Supply3(Vector3 p,Floor3StationKind kind,string caption)
        {
            Place("f1_desk_empty",p,collision:true,folder:"Assets/Models/Floor1_AAA/");S3(kind,"Supply_"+kind,p+Vector3.forward*.6f);
            Place("intake_folders",p+Vector3.up*.76f,folder:"Assets/Models/Floor1_AAA/Arch_Detail/");DeskLabel("F3_Supply"+kind,caption,p+new Vector3(0,.76f,.25f),180,.90f,.14f);
        }
        static void Hazard3(Floor3HazardKind kind,int branch,Vector3 center,Vector3 size)
        {
            var area=Physics("F3_Hazard_"+kind+branch,center,size,trigger:true);var h=area.gameObject.AddComponent<Floor3Hazard>();h.Kind=kind;h.BranchIndex=branch;h.Area=area;
            float startX=-1.4f,endX=1.4f;
            if(kind==Floor3HazardKind.LiveCable)
            {
                var cable=Place("f3_live_cable",new Vector3(center.x,0,center.z),parent:area.transform);
                var span=MeshBoundsIn(cable,area.transform);
                // Keep the foot-contact height and width; match both live ends to the imported cable.
                area.center=new Vector3(span.center.x,0,0);
                area.size=new Vector3(span.size.x,size.y,size.z);
                startX=span.min.x;
                endX=span.max.x;
            }
            h.ArcStart=Anchor("CableStart",area.transform.TransformPoint(Vector3.right*startX),area.transform);
            h.ArcEnd=Anchor("CableEnd",area.transform.TransformPoint(Vector3.right*endX),area.transform);
            if(kind==Floor3HazardKind.CryoMist)
            {
                var ps=new GameObject("CryogenicMist").AddComponent<ParticleSystem>();ps.transform.SetParent(area.transform,false);
                var main=ps.main;main.startLifetime=3;main.startSpeed=.18f;main.startSize=1.3f;main.startColor=new Color(.30f,.75f,.8f,.17f);main.maxParticles=30;main.simulationSpace=ParticleSystemSimulationSpace.World;
                var emission=ps.emission;emission.rateOverTime=6;var shape=ps.shape;shape.shapeType=ParticleSystemShapeType.Box;shape.scale=new Vector3(size.x,.05f,size.z);
                ps.GetComponent<ParticleSystemRenderer>().sharedMaterial=MaterialAsset("UpperCryoMist", () =>
                {
                    var shader=Shader.Find("Universal Render Pipeline/Particles/Unlit");
                    if (!shader || !shader.isSupported) shader = Shader.Find("Universal Render Pipeline/Particles/Simple Lit");
                    if (!shader || !shader.isSupported) throw new InvalidOperationException("No supported URP particle shader for cryogenic mist.");
                    var material=new Material(shader);material.SetFloat("_Surface",1);material.SetFloat("_SrcBlend",(float)BlendMode.SrcAlpha);material.SetFloat("_DstBlend",(float)BlendMode.OneMinusSrcAlpha);material.SetFloat("_ZWrite",0);material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");material.renderQueue=3000;
                    material.SetTexture("_BaseMap",AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Art/UI/fx_smoke_puff.png"));
                    return material;
                });
                h.Mist=ps;
            }
        }

        static void Architecture4()
        {
            for(int x=-24;x<=24;x+=4)for(int z=-22;z<=22;z+=4)Place("f4_floor",new Vector3(x,0,z),scale:new Vector3(2,1,2),parent:_root);
            Physics("ContinuousSecurityFloor",new Vector3(0,-.08f,0),new Vector3(52,.16f,48));
            for(int x=-24;x<=24;x+=4)foreach(int side in new[]{-1,1})
            {
                if(Mathf.Abs(x)>4)Place("f4_wall",new Vector3(x,0,side*24),side<0?0:180,scale:new Vector3(1,1.5f,1),collision:true,parent:_root);
                else if(x!=0)Place("f4_wall",new Vector3(Mathf.Sign(x)*5.2f,0,side*24),side<0?0:180,new Vector3(.4f,1.5f,1),true,_root);
                else Place("f4_wall",new Vector3(0,4.8f,side*24),side<0?0:180,scale:new Vector3(2.2f,.5f,1),collision:true,parent:_root);
            }
            for(int z=-22;z<=22;z+=4)foreach(int side in new[]{-1,1})Place("f4_wall",new Vector3(side*26,0,z),side<0?90:270,new Vector3(1,1.5f,1),true,_root);
            DepartmentEnvironmentFitoutBuilder.BuildCeiling(4,_root);
            BuildCityRooflight(8, -18, 2);
            BuildEastSkyline();
            // Controlled entry and two side corridors, with four-metre thresholds.
            foreach(float z in new[]{16f,8f,0f,-8f})Place("f4_portal_rib",new Vector3(0,0,z),parent:_root);
            // The first western bay opens onto Viktoria from the lift, not behind the player.
            foreach (float x in new[] { -7f, 7f })
                foreach (float z in new[] { x < 0 ? 22f : 18f, 14f, 6f, 2f, -6f })
                    Place("f4_wall",new Vector3(x,0,z),90,collision:true,parent:_root);
            // Two independent stairs climb toward the balcony. Every tread receives its own physical contact surface.
            foreach(int side in new[]{-1,1})
            {
                var at=new Vector3(side*11,0,-9);Place("f4_staircase",at,0,parent:_root);
                for(int i=0;i<20;i++)Physics("BalconyStairTread",at+new Vector3(0,.08f+i*.16f,-i*.27f),new Vector3(2.2f,.12f,.27f));
                Place("f4_floor",new Vector3(side*11,3.2f,-14.75f),0,new Vector3(1.1f,1,.5f),parent:_root);
                Physics("BalconyLanding",new Vector3(side*11,3.10f,-14.75f),new Vector3(2.2f,.2f,1f));
                for(int section=0;section<4;section++)
                {
                    // Finish against the rear wall, not over a one-metre slot behind the guard.
                    float depth = section == 3 ? 3f : 2f;
                    float z = -15f - section * 2f - depth * .5f;
                    Place("f4_floor",new Vector3(side*10,3.2f,z),0,new Vector3(2,1,depth*.5f),parent:_root);
                    Physics("BalconyDeck",new Vector3(side*10,3.10f,z),new Vector3(4,.2f,depth));
                }
            }
            for(int x=-7;x<=7;x+=2)
            {
                Place("f4_floor",new Vector3(x,3.2f,-22),0,new Vector3(1,1,2),parent:_root);
                Physics("BalconyRearDeck",new Vector3(x,3.1f,-22),new Vector3(2,.2f,4));
            }
            BuildBalconyRails();
            // Glass polygraph suite, law archive and operator desks are distinct side rooms.
            foreach(float x in new[]{-20f,-17f,-14f})Place("f3_server_cage",new Vector3(x,0,-10),0,collision:true,parent:_root,folder:"Assets/Models/Floor3_CAD/");
            foreach(float z in new[]{-8.5f,-5.5f})Place("f3_server_cage",new Vector3(-22,0,z),90,collision:true,parent:_root,folder:"Assets/Models/Floor3_CAD/");
            foreach(float x in new[]{-20f,-16f})
            {
                Place("f4_polygraph",new Vector3(x,0,-7),0,collision:true);
                Place("f1_ergo_chair",new Vector3(x,0,-5.85f),180,new Vector3(.9f,.9f,.9f),true,folder:"Assets/Models/Floor1_AAA/");
            }
            foreach(float x in new[]{15f,19f,23f})foreach(float z in new[]{12f,6f})
            {
                var desk=Floor1AAAUpgradeIngestor.TryBuildAtomicWorkstation(_props,true,(int)x+(int)z,true);if(desk){desk.transform.position=new Vector3(x,0,z);foreach(Transform c in desk.transform)if(c.name.Contains("desk_empty")||c.name.Contains("ergo_chair"))BoundsCollider(c.gameObject);}
            }
            foreach(float x in new[]{15f,18f,21f,24f})Place("f4_archive_cabinet",new Vector3(x,0,-9),0,collision:true);
            foreach(float x in new[]{15f,18f,21f,24f})Place("f4_archive_cabinet",new Vector3(x,0,-17.5f),0,collision:true);
            foreach(float x in new[]{17f,22f})Place("f4_evidence_bench",new Vector3(x,0,-13),0,collision:true);
            // Intake lounge and acoustic joinery turn the security foyer into a used workplace.
            foreach(float x in new[]{-22f,-19f})
            {
                Place("f2_lounge_sofa",new Vector3(x,0,20.7f),180,collision:true,folder:"Assets/Models/Floor2_CAD/");
                Place("f4_archive_cabinet",new Vector3(x,0,23.2f),180,collision:true);
            }
            Place("f2_low_table",new Vector3(-20.5f,0,18.9f),0,collision:true,folder:"Assets/Models/Floor2_CAD/");
            foreach(float x in new[]{-23f,-21f,-19f,-17f,-15f,-13f})Place("f2_oak_slat_panel",new Vector3(x,0,23.82f),180,parent:_root,folder:"Assets/Models/Floor2_CAD/");
            foreach(float x in new[]{-18f,0f,18f})foreach(float z in new[]{17f,5f,-8f,-21f})Place("f4_security_camera",new Vector3(x,4.1f,z),x<0?45:x>0?-45:180,parent:_root);
            CommonPortals();
            Place("f4_room_header",new Vector3(-15,0,-4),0,parent:_root);
            Label("F4_Polygraph","ПОЛИГРАФ / КОМПЛАЕНС",new Vector3(-15,2.65f,-3.891f),180,1.8f);
            OfficeSignageBuilder.StandoffPlate(_props,"F4_Archive","АРХИВ СОГЛАШЕНИЙ",new Vector3(25.7845f,2.85f,-9),Quaternion.Euler(0,90,0),2.2f,.23f,
                new Color32(171,186,192,255),new Color32(18,30,38,255),spacerDepth:.0535f);
            Label("F4_Balcony","НАБЛЮДЕНИЕ / ВЕРХНИЙ ЯРУС",new Vector3(0,4.45f,-23.896f),180,2.8f);
        }

        static void BuildBalconyRails()
        {
            const float deckY = 3.2f, halfShoe = .0475f;
            var ink = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/Generated/OfficeSign_Enamel_ABBAC0.mat");
            if (!ink) throw new InvalidOperationException("Missing balcony glass marking finish.");
            // Butt each return against the shoe, keeping the stair mouths and rear crossing open.
            for (int side = -1; side <= 1; side += 2)
            {
                Run(new Vector2(side*12, -23.8f), new Vector2(side*12, -14.25f), 3);
                Run(new Vector2(side*8, -20), new Vector2(side*8, -15 - 2*halfShoe), 2);
                Run(new Vector2(side*(8 - halfShoe), -15 - halfShoe), new Vector2(side*9.9f, -15 - halfShoe), 1);
            }
            Run(new Vector2(-8 - halfShoe, -20 - halfShoe), new Vector2(8 + halfShoe, -20 - halfShoe), 5);

            void Run(Vector2 start, Vector2 end, int panels)
            {
                Vector2 span = (end - start) / panels;
                float yaw = Mathf.Atan2(-span.y, span.x) * Mathf.Rad2Deg;
                for (int i = 0; i < panels; i++)
                {
                    Vector2 center = start + (i + .5f) * span;
                    var rail = Place("f4_glass_rail", new Vector3(center.x, deckY, center.y), yaw,
                        new Vector3(span.magnitude / 3f, 1, 1), collision: true, parent: _root);
                    // One interrupted ceramic frit line makes each clear pane readable from both
                    // levels without frosting out drones or covering the machined posts and cap.
                    GatePart(rail.transform, "GlassSightBand", new Vector3(0, .84f, 0),
                        new Vector3(2.64f, .036f, .031f), ink);
                }
            }
        }

        static Floor4Station S4(Floor4StationKind kind,string name,Vector3 p,int index=0,Vector3? size=null)
        {
            var s=Anchor("F4_"+name,p).gameObject.AddComponent<Floor4Station>();s.Kind=kind;s.Index=index;
            var c=s.gameObject.AddComponent<BoxCollider>();c.size=size??new Vector3(.85f,1.6f,.7f);c.center=Vector3.up*c.size.y*.5f;c.isTrigger=true;return s;
        }
        static void PlaceSecurityReader(Floor4StationKind kind, string name, int index, Vector3 position, float yaw)
        {
            var reader = Place("f4_biometric_reader", position, yaw, collision: true).transform;
            // Both the display and the palm rest are on local +Z; approach from that face.
            var station = S4(kind, name, reader.TransformPoint(Vector3.forward * .30f), index);
            station.transform.rotation = reader.rotation;
        }
        internal static void AuditLabels(Transform parent)
        {
            // The folder leaves a clear 95 mm strip at the visitor edge of each lectern.
            void Stand(string name, string caption, float x)
            {
                OfficeSignageBuilder.DeskStand(parent, name, caption, new Vector3(x, 1.11f, 12.46f),
                    0, .68f, .14f, new Color32(171, 186, 192, 255), new Color32(18, 30, 38, 255),
                    doubleSided: true, tilt: 10f, footOverhang: .008f);
            }

            Stand("F4_PersonalKeys", "ЛИЧНЫЕ КЛЮЧИ", -14.4f);
            Stand("F4_ServiceReplay", "СЕРВИСНЫЙ ТОКЕН", -11.6f);
        }

        static void Gameplay4(Transform entry)
        {
            Character("f4_hr_viktoria",new Vector3(-13,0,15),69,1.76f);
            Place("f4_contract_lectern",new Vector3(-13,0,13.6f),180,collision:true);
            S4(Floor4StationKind.Briefing,"Briefing",new Vector3(-13,0,15),size:new Vector3(.86f,1.8f,.86f));
            Place("f4_contract_lectern",new Vector3(-14.4f,0,12.7f),0,collision:true);
            Place("f4_contract_lectern",new Vector3(-11.6f,0,12.7f),0,collision:true);
            S4(Floor4StationKind.LeakIntake,"LeakIntake",new Vector3(-14.4f,0,12.7f));
            S4(Floor4StationKind.EvidenceReplay,"EvidenceReplay",new Vector3(-11.6f,0,12.7f));
            AuditLabels(_props);
            var auditPositions=new[]{new Vector3(-22.8f,0,-5.3f),new Vector3(21.3f,0,6),new Vector3(15,0,-4)};
            for(int i=0;i<auditPositions.Length;i++)
            {
                var at=auditPositions[i];Place("audit_terminal_"+i,at,0,collision:true,folder:"Assets/Models/Upper_CAD/");
                S4(Floor4StationKind.AuditTerminal,"AuditTerminal_"+i,at+Vector3.forward*.5f,i);
            }
            PlaceSecurityReader(Floor4StationKind.BiometricKey, "Biometric_0", 0, new Vector3(-13, 0, 10), 90f);
            // Archive side of the arena glazing, clear of the glass corner at (13, -3.5).
            PlaceSecurityReader(Floor4StationKind.BiometricKey, "Biometric_1", 1, new Vector3(13.65f, 0, -2.5f), 0f);
            S4(Floor4StationKind.Polygraph,"Polygraph",new Vector3(-15,0,-7));
            // Both side doors run from z=8 to z=12 between wall cassettes. The lower
            // east gap is crossed by the arena glazing at z=-3.5; it is not a gate site.
            var finishes = new LaserGateFinishes();
            BuildLaserGate(0, new Vector3(-7, 0, 10), -90f, 2f, new Vector3(-4.6f, 0, 11.2f), 110f, finishes);
            BuildLaserGate(1, new Vector3(7, 0, 10), 90f, 2f, new Vector3(4.6f, 0, 11.2f), -110f, finishes);
            // Inside faces of the central portal rib, not its outer bounding box.
            BuildLaserGate(2, new Vector3(0, 0, -8), 0f, 2.051f, new Vector3(-2.4f, 0, -6.8f), 20f, finishes);
            Place("f4_contract_lectern",new Vector3(0,0,-6),180,collision:true);S4(Floor4StationKind.BossStart,"BossStart",new Vector3(0,0,-5.5f));
            foreach(int side in new[]{-1,1})
            {
                var p=new Vector3(side*4,0,-22);Place("f4_contract_lectern",p,180,collision:true);
                S4(side<0?Floor4StationKind.VerdictSeal:Floor4StationKind.VerdictPublish,"Verdict_"+side,p);
                DeskLabel("F4_VerdictLabel"+side,side<0?"ЗАПЕЧАТАТЬ ДЕЛО":"ОПУБЛИКОВАТЬ УЛИКИ",p+new Vector3(0,1.11f,.15f),180,.68f,.15f);
            }
            Place("f1_desk_empty",new Vector3(20,0,-3),collision:true,folder:"Assets/Models/Floor1_AAA/");
            S4(Floor4StationKind.Coffee,"Coffee",new Vector3(19.5f,0,-2.3f));S4(Floor4StationKind.ToolSupply,"ToolSupply",new Vector3(20.5f,0,-2.3f));
            DeskLabel("F4_SupplyCoffee","КОФЕ / ПЕРЕРЫВ",new Vector3(19.5f,.76f,-2.75f),180,.64f,.14f);
            DeskLabel("F4_SupplyToolSupply","ПАЯЛЬНИК / СЕРВИС",new Vector3(20.5f,.76f,-2.75f),180,.64f,.14f);
            var arsenal = Place("upgrade_terminal",new Vector3(22,0,-3),0,collision:true,folder:"Assets/Models/Upper_CAD/");
            S4(Floor4StationKind.UpgradeTerminal, "UpgradeTerminal", arsenal.transform.TransformPoint(Vector3.forward * .3f),
                size: new Vector3(.6f, 1.67f, .36f));
            var exitStation=S4(Floor4StationKind.Exit,"ExitStation",new Vector3(0,0,-22),size:new Vector3(1.8f,2,.7f));
            exitStation.ExitPresentation=_lunExit;
            var boss=Anchor("F4_NDAWarden",new Vector3(0,0,-15)).gameObject.AddComponent<NDAWardenBoss>();
            boss.GroundAnchor=Anchor("F4_WardenGround",new Vector3(0,0,-15));boss.UpperAnchor=Anchor("F4_WardenUpper",new Vector3(0,3.2f,-22));
            var visual=Anchor("WardenVisual",boss.transform.position,boss.transform);boss.VisualRoot=visual;Character("f4_boss_nda_warden",boss.transform.position,0,3.2f,visual);
            boss.DroneAnchors=new Transform[4];Vector3[] drones={new Vector3(-9,4.3f,-16),new Vector3(9,4.3f,-16),new Vector3(-5,4.3f,-22),new Vector3(5,4.3f,-22)};
            for(int i=0;i<4;i++)
            {
                var t=Anchor("F4_WardenDrone_"+i,drones[i]);Place("f4_camera_drone",drones[i],180,new Vector3(1.1f,1.1f,1.1f),parent:t);var c=t.gameObject.AddComponent<SphereCollider>();c.radius=.6f;boss.DroneAnchors[i]=t;
            }
            var d=new GameObject("F4_Gameplay").AddComponent<Floor4Director>();d.EntryAnchor=entry;d.Boss=boss;
            d.ExitPresentation=_lunExit;if(_lunExit)_lunExit.Director=d;
        }

        sealed class LaserGateFinishes
        {
            public readonly Material Casing = Load("Generated/FixGraphiteMetal.mat");
            public readonly Material Trim = Load("Generated/FixBrushedSteel.mat");
            public readonly Material Amber = Load("Generated/GroundHazardYellow.mat");
            public readonly Material Glass = Load("Generated/ElevatorAlarmLens.mat");
            public readonly Material Beam = Load("UpperFloors/SecurityLaser.asset");

            static Material Load(string relativePath)
            {
                string path = "Assets/Materials/" + relativePath;
                var material = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (!material) throw new FileNotFoundException(path);
                return material;
            }
        }

        static Renderer GatePart(Transform parent, string name, Vector3 center, Vector3 size,
            Material material, PrimitiveType shape = PrimitiveType.Cube, float roll = 0f, bool animatedFinish = false)
        {
            var part = GameObject.CreatePrimitive(shape);
            part.name = name;
            part.transform.SetParent(parent, false);
            part.transform.localPosition = center;
            part.transform.localRotation = Quaternion.Euler(0, 0, roll);
            // Unity's unit cylinder is two units high; size here denotes full dimensions.
            if (shape == PrimitiveType.Cylinder) size.y *= .5f;
            part.transform.localScale = size;
            UnityEngine.Object.DestroyImmediate(part.GetComponent<Collider>());
            var renderer = part.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            if (!animatedFinish) GameObjectUtility.SetStaticEditorFlags(part, StaticEditorFlags.BatchingStatic);
            return renderer;
        }

        static Renderer[] BuildLaserPost(Transform gate, float jamb, bool emitter, LaserGateFinishes finish)
        {
            var post = new GameObject(emitter ? "EmitterHousing" : "ReceiverHousing").transform;
            post.SetParent(gate, false);
            post.localPosition = Vector3.right * jamb;
            post.localRotation = Quaternion.Euler(0, emitter ? 0f : 180f, 0);
            // Local +X always points out of the jamb and into the opening.
            var casing = GatePart(post, "ArmouredCase", new Vector3(.11f, .90f, 0),
                new Vector3(.22f, 1.80f, .36f), finish.Casing);
            casing.gameObject.AddComponent<BoxCollider>();
            GatePart(post, "BaseShoe", new Vector3(.15f, .05f, 0), new Vector3(.30f, .10f, .40f), finish.Trim);
            GatePart(post, "TopLip", new Vector3(.12f, 1.80f, 0), new Vector3(.24f, .055f, .38f), finish.Trim);
            foreach (int side in new[] { -1, 1 })
            {
                for (int stripe = 0; stripe < 3; stripe++)
                    GatePart(post, "HazardStripe", new Vector3(.11f, .66f + stripe * .075f, side * .181f),
                        new Vector3(.19f, .034f, .006f), finish.Amber, roll: side * 32f);
            }

            // The folded tray bears against the jamb and feeds straight into the top lip.
            GatePart(post, "TrayBack", new Vector3(.012f, 2.35f, 0), new Vector3(.028f, 1.10f, .15f), finish.Casing);
            foreach (int side in new[] { -1, 1 })
                GatePart(post, "TrayFlange", new Vector3(.036f, 2.35f, side * .069f),
                    new Vector3(.072f, 1.10f, .012f), finish.Trim);
            GatePart(post, "ArmouredConduit", new Vector3(.048f, 2.35f, 0), new Vector3(.047f, 1.10f, .047f),
                finish.Trim, PrimitiveType.Cylinder);
            GatePart(post, "JunctionBox", new Vector3(.049f, 2.95f, 0), new Vector3(.10f, .16f, .18f), finish.Casing);

            var lenses = new Renderer[3];
            for (int row = 0; row < lenses.Length; row++)
            {
                float height = .40f + row * .55f;
                float depth = emitter ? .11f : .052f;
                float diameter = emitter ? .185f : .24f;
                GatePart(post, emitter ? "Muzzle" : "SensorBezel", new Vector3(.22f + depth * .5f, height, 0),
                    new Vector3(diameter, depth, diameter), finish.Trim, PrimitiveType.Cylinder, 90f);
                // A matte gasket separates the optic from the brushed barrel. The domed cap
                // projects past both so its live colour is visible along the approach aisle.
                float barrelTip = .22f + depth;
                GatePart(post, "OpticalGasket", new Vector3(barrelTip + .003f, height, 0),
                    new Vector3(diameter * .88f, .008f, diameter * .88f), finish.Casing, PrimitiveType.Cylinder, 90f);
                lenses[row] = GatePart(post, emitter ? "BeamStart" : "BeamEnd", new Vector3(barrelTip + .013f, height, 0),
                    new Vector3(emitter ? .082f : .062f, diameter * .68f, diameter * .68f),
                    finish.Glass, PrimitiveType.Sphere, animatedFinish: true);
            }
            return lenses;
        }

        static void BuildLaserGate(int index, Vector3 center, float yaw, float halfOpening,
            Vector3 readerPosition, float readerYaw, LaserGateFinishes finish)
        {
            var gate = Anchor("F4_LaserGate_" + index, center);
            gate.rotation = Quaternion.Euler(0, yaw, 0);
            var emitters = BuildLaserPost(gate, -halfOpening, true, finish);
            var receivers = BuildLaserPost(gate, halfOpening, false, finish);

            // Shallow, non-colliding floor insert. Both diffusers sit below the steel lips.
            float span = 2f * halfOpening;
            GatePart(gate, "ThresholdBed", Vector3.zero, new Vector3(span, .006f, .15f), finish.Casing);
            foreach (int side in new[] { -1, 1 })
            {
                GatePart(gate, "ThresholdLip", new Vector3(0, .003f, side * .067f),
                    new Vector3(span, .014f, .016f), finish.Trim);
                GatePart(gate, "AmberDiffuser", new Vector3(0, .004f, side * .044f),
                    new Vector3(span - .60f, .006f, .019f), finish.Amber);
            }

            PlaceSecurityReader(Floor4StationKind.LaserNode, "LaserNode_" + index, index, readerPosition, readerYaw);
            for (int row = 0; row < emitters.Length; row++)
            {
                var beam = Anchor("F4_LaserBeam_" + index + "_" + row, center, gate).gameObject;
                var hazard = beam.AddComponent<F4LaserHazard>();
                hazard.Index = index;
                hazard.EmitterLens = emitters[row];
                hazard.ReceiverLens = receivers[row];
                hazard.BeamStart = emitters[row].transform;
                hazard.BeamEnd = receivers[row].transform;
                var line = beam.AddComponent<LineRenderer>();
                line.useWorldSpace = true;
                line.positionCount = 2;
                line.SetPosition(0, hazard.BeamStart.position);
                line.SetPosition(1, hazard.BeamEnd.position);
                line.startWidth = line.endWidth = .025f;
                line.sharedMaterial = finish.Beam;
                line.enabled = false;
                hazard.Line = line;
            }
        }

        static void Systems()
        {
            var systems=new GameObject("GameSystems");systems.AddComponent<GameStateManager>();systems.AddComponent<StudioAudioSystem>();systems.AddComponent<CombatJuiceVFX>();systems.AddComponent<LanCoopSession>();systems.AddComponent<WorldSignLocalizer>();
            var ui=systems.AddComponent<GameUIManager>();ui.BodyFont=AssetDatabase.LoadAssetAtPath<Font>("Assets/Fonts/03_Golos_Text.ttf");ui.DisplayFont=AssetDatabase.LoadAssetAtPath<Font>("Assets/Fonts/01_Unbounded.ttf");
            var player=new GameObject("Player_FPS");player.tag="Player";player.transform.SetPositionAndRotation(new Vector3(0,.05f,20),Quaternion.Euler(0,180,0));
            var cc=player.AddComponent<CharacterController>();cc.height=1.82f;cc.radius=.4f;cc.center=Vector3.up*.91f;cc.stepOffset=.32f;
            var pivot=new GameObject("CameraPivot").transform;pivot.SetParent(player.transform,false);pivot.localPosition=Vector3.up*1.66f;
            var cam=new GameObject("MainCamera").AddComponent<Camera>();cam.tag="MainCamera";cam.transform.SetParent(pivot,false);cam.nearClipPlane=.08f;cam.farClipPlane=400;cam.fieldOfView=74;cam.gameObject.AddComponent<AudioListener>();
            var urp=cam.gameObject.AddComponent<UniversalAdditionalCameraData>();urp.renderPostProcessing=true;urp.antialiasing=AntialiasingMode.SubpixelMorphologicalAntiAliasing;
            var fps=player.AddComponent<PlayerFPSController>();fps.PlayerCamera=cam;fps.CameraPivot=pivot;player.AddComponent<WeaponSystem>().Player=fps;
        }
        static void Lighting()
        {
            // Interior diffuse return remains present at night; the city sky and moon retain their own values.
            bool night=_floor==3;RenderSettings.ambientMode=AmbientMode.Trilight;RenderSettings.ambientSkyColor=night?new Color(.74f,.76f,.78f):new Color(.76f,.78f,.80f);RenderSettings.ambientEquatorColor=night?new Color(.62f,.66f,.69f):new Color(.64f,.67f,.70f);RenderSettings.ambientGroundColor=new Color(.43f,.46f,.50f);RenderSettings.ambientIntensity=1;
            RenderSettings.skybox=AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/Generated/MoscowTwilightSky.mat");
            RenderSettings.fog=night;RenderSettings.fogMode=FogMode.ExponentialSquared;RenderSettings.fogColor=new Color(.025f,.055f,.07f);RenderSettings.fogDensity=.008f;
            var sun=new GameObject(night?"NightCityMoon":"SecurityAmbient").AddComponent<Light>();sun.type=LightType.Directional;sun.intensity=night?.28f:.65f;sun.color=night?new Color(.60f,.76f,1):new Color(.82f,.88f,.94f);sun.shadows=LightShadows.Soft;sun.transform.rotation=Quaternion.Euler(30,120,0);RenderSettings.sun=sun;
            for(int x=-20;x<=20;x+=10)for(int z=-20;z<=20;z+=10)
            {
                var light=new GameObject("CeilingLight").AddComponent<Light>();light.transform.position=new Vector3(x,night?4.1f:6.4f,z);light.type=LightType.Spot;light.transform.rotation=Quaternion.Euler(90,0,0);light.spotAngle=112;light.innerSpotAngle=78;light.color=night?new Color(.64f,.76f,.82f):new Color(.90f,.94f,1);light.intensity=night?3:6;light.range=13;light.shadows=LightShadows.None;
            }
            if(night)foreach(float x in new[]{11f,19f})foreach(float z in new[]{9f,-3f})
            {
                // GPU fans already provide the orange accent. This wider, warmer-white fill
                // separates the rack frames from the cage instead of tinting both orange.
                var l=new GameObject("RackAisleFill").AddComponent<Light>();
                l.transform.position=new Vector3(x,2.7f,z);
                l.type=LightType.Point;l.color=new Color(1,.85f,.68f);l.intensity=3.0f;l.range=6.2f;
            }
            var volume=new GameObject("Floor"+_floor+"_Grade").AddComponent<Volume>();volume.isGlobal=true;
            string path="Assets/Settings/Floor"+_floor+"_PostProcessProfile.asset";var profile=AssetDatabase.LoadAssetAtPath<VolumeProfile>(path);
            if(!profile)
            {
                profile=ScriptableObject.CreateInstance<VolumeProfile>();AssetDatabase.CreateAsset(profile,path);var tone=profile.Add<Tonemapping>(true);tone.mode.Override(TonemappingMode.ACES);AssetDatabase.AddObjectToAsset(tone,profile);
                var color=profile.Add<ColorAdjustments>(true);color.postExposure.Override(night?.38f:.28f);color.contrast.Override(night?-5:-3);AssetDatabase.AddObjectToAsset(color,profile);
                var bloom=profile.Add<Bloom>(true);bloom.intensity.Override(night?.12f:.08f);bloom.threshold.Override(1.25f);bloom.maxIterations.Override(4);AssetDatabase.AddObjectToAsset(bloom,profile);
            }
            volume.sharedProfile=profile;
            UpperFloorTaskLightingBuilder.Build(_floor);
            SceneShadowBudget.Apply(_floor);
            var probes=new GameObject("Floor"+_floor+"_LightProbes").AddComponent<LightProbeGroup>();var points=new List<Vector3>();for(int x=-20;x<=20;x+=8)for(int z=-20;z<=20;z+=8)foreach(float y in new[]{.5f,2,4.5f})points.Add(new Vector3(x,y,z));probes.probePositions=points.ToArray();
        }
        static void Save(string path)
        {
            var scene=EditorSceneManager.GetActiveScene();
            DepartmentArenaBuilder.BuildUpperFloor(_floor);
            foreach(var root in scene.GetRootGameObjects())foreach(var r in root.GetComponentsInChildren<Renderer>(true))foreach(var m in r.sharedMaterials)if(!m || !m.shader || !m.shader.isSupported)throw new InvalidOperationException("Missing shader on "+r.name);
            Directory.CreateDirectory("Assets/Scenes");EditorSceneManager.MarkSceneDirty(scene);if(!EditorSceneManager.SaveScene(scene,path))throw new IOException("Save failed: "+path);
            var scenes=EditorBuildSettings.scenes.ToList();if(!scenes.Any(s=>s.path==path))scenes.Add(new EditorBuildSettingsScene(path,true));EditorBuildSettings.scenes=scenes.ToArray();GameAssetRegistryBuilder.RebuildRegistry();AssetDatabase.SaveAssets();
            Debug.Log("[Floor"+_floor+"] Distinct scene architecture and runtime stations built. Unique character art and live traversal remain acceptance requirements.");
        }
    }
}
#endif
