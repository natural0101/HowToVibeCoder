using System.Collections.Generic;
using HowToVibeCoder.Core;
using UnityEngine;

namespace HowToVibeCoder.Entities
{
    public sealed partial class LobbyDirectory
    {
        private void FitStairHall()
        {
            var hall = transform.Find("Floor1_GroundHallAndTechStairs");
            var deck = transform.Find("Floor1_SplitFloorWithStairwell");
            if (!hall || !deck || !hall.Find("Flight2_SmoothRampCollider")) return;
            var stair = new StairHall(hall);
            stair.Fit(deck);
            // Names and localised lettering are on the two actual faces of
            // the motor casing. Text faces local -Z.
            Vector3 at = new Vector3(StairHall.DoorX, 2.585f, StairHall.DoorZ);
            var arrival = Node(hall, "Office entry", at + Vector3.left * .165f, 90);
            var descent = Node(hall, "Return stair", at + Vector3.right * .165f, -90);
            Letter(arrival, 0, 1.034f, .144f, Stop.None, "01   ХОЛЛ", "01   LOBBY", "01   大厅");
            Letter(descent, 0, 1.034f, .144f, Stop.None, "ЛЕСТНИЦА", "STAIRS", "楼梯");
        }
    }

    // Reconstruction within the existing F1 structural opening. Coordinates
    // are in the architect's hall frame; the lift and the office stay put.
    internal sealed partial class StairHall
    {
        internal const float DoorX = -3.155f, DoorZ = 1.51f, Clear = 1.12f;
        private const float Near = DoorZ - Clear / 2, Far = DoorZ + Clear / 2;
        private const float Base = -3.80f, Turn = -1.52f;
        private const float First = .80f, Mid = 3.74f, Last = 2.115f;
        private const float Left = -5.90f, Right = -4.10f;
        private static readonly Quaternion Across = Quaternion.Euler(0, -90, 0);
        private static readonly Quaternion Flat = Quaternion.Euler(-90, 0, 0);
        private readonly Transform hall;
        private readonly ProfileResources resources;
        private readonly Material stone, plaster, tread, dark, rubber, satin, walnut, bronze, light, glass, enamel, trim;
        private readonly Dictionary<string, Material> sources = new();

        internal StairHall(Transform root)
        {
            hall = root;
            resources = root.gameObject.AddComponent<ProfileResources>();
            foreach (Transform child in root)
            {
                if (!child.TryGetComponent<Renderer>(out var renderer)) continue;
                var m = renderer.sharedMaterial;
                if (m && !sources.ContainsKey(m.name)) sources.Add(m.name, m);
            }
            var wall = root.parent.Find("Floor1_OfficeEntranceFacade/OfficeWall_West_SolidWall");
            if (wall && wall.TryGetComponent<Renderer>(out var stoneFace))
                sources["travertine_honed"] = stoneFace.sharedMaterial;

            Material Colour(byte r, byte g, byte b, float metal = .04f, float smooth = .36f, Color? glow = null) =>
                resources.Own(RuntimeModelLoader.CreateUrpLitMaterial(new Color32(r, g, b, 255), metal, smooth, glow));
            Material Texture(string name, Color color, float scale, float metal, float smooth)
            {
                if (!sources.TryGetValue(name, out var src))
                    return resources.Own(RuntimeModelLoader.CreateUrpLitMaterial(color, metal, smooth));
                var m = resources.Own(new Material(src) { name = "Portico " + name });
                m.SetTextureScale("_BaseMap", Vector2.one * scale);
                m.SetColor("_BaseColor", color);
                m.SetFloat("_Metallic", metal);
                m.SetFloat("_Smoothness", smooth);
                return m;
            }
            stone = Texture("travertine_honed", new Color32(239, 226, 205, 255), .66f, .015f, .33f);
            plaster = Texture("CeilingArchitecturalPlaster", new Color32(189, 189, 173, 255), 1f, 0f, .23f);
            tread = Texture("HallHonedTerrazzo", new Color(1.48f, 1.43f, 1.32f, 1f), .75f, .035f, .38f);
            dark = Colour(45, 37, 33, .38f, .48f);
            rubber = Colour(48, 44, 40, .01f, .21f);
            satin = Texture("brushed_steel", new Color32(232, 210, 170, 255), 1.1f, .54f, .53f);
            var veneer = Resources.Load<Material>("LiftVeneer");
            walnut = veneer ? resources.Own(new Material(veneer) { name = "Portico quartered walnut" })
                : Colour(117, 78, 57);
            walnut.SetTextureScale("_BaseMap", new Vector2(.42f, .79f));
            bronze = Colour(142, 94, 56, .57f, .46f);
            trim = Colour(210, 164, 99, .64f, .58f);
            enamel = Colour(31, 65, 61, .22f, .49f);
            light = Colour(255, 232, 193, .01f, .38f, new Color(1.38f, 1.02f, .68f));
            glass = sources.TryGetValue("LobbyEntranceClearGlass", out var glazing)
                ? resources.Own(new Material(glazing) { name = "Portico smoke glass" }) : enamel;
            if (glass != enamel) glass.SetColor("_BaseColor", new Color(.36f, .53f, .51f, .29f));
        }

        internal void Fit(Transform deck)
        {
            foreach (Transform t in hall)
            {
                // Keep all original gameplay references and collision owners.
                if (t.name.StartsWith("Flight", System.StringComparison.Ordinal) ||
                    t.name.StartsWith("Floor1_StairGuard_", System.StringComparison.Ordinal))
                {
                    if (t.TryGetComponent<Renderer>(out var shape)) shape.enabled = false;
                    continue;
                }
                switch (t.name)
                {
                    case "GroundHall_WallNorth": case "GroundHall_WallSouth":
                    case "StairwellDown_WallEast": case "StairwellDown_WallWest":
                    case "StairwellDown_WallSouth": case "StairwellDown_DoorDivider":
                    case "StairwellDown_DoorHeader":
                        t.GetComponent<Renderer>().sharedMaterial = plaster;
                        break;
                    case "Stair_MidLanding": case "Floor1_FireDoorLeaf":
                    case "GuardRail": case "GuardPost": case "PostFlange":
                    case "WallHandrail": case "WallBracket": case "BracketNeck":
                    case "ExitRailSupport": case "LandingReturn": case "LandingSkirt":
                    case "FoldedEdgeStringer": case "CastConcreteWaist":
                    case "TrayRail": case "TrayRung": case "StairConduit":
                        if (t.TryGetComponent<Renderer>(out var old)) old.enabled = false;
                        break;
                    case "floor1_stair_exit":
                        t.gameObject.SetActive(false);
                        break;
                }
            }
            Vestibule();
            FitFlights();
            Enclose();
            FitDoor();
            Foyer();
            Reception();
            WingPortals();
            SetOutMarble(deck);
        }

        private void Solid(string name, Vector3 min, Vector3 max)
        {
            var solid = new GameObject(name).AddComponent<BoxCollider>();
            solid.transform.SetParent(hall, false);
            solid.transform.localPosition = (min + max) * .5f;
            solid.size = max - min;
        }

        private static void SetOutMarble(Transform deck)
        {
            // One setting-out line for all four pieces of the structural slab.
            // Two tiles on the stone map. Offset and scale only the albedo/
            // normal UV; the separate, baked lightmap UV and mesh stay intact.
            foreach (Transform t in deck)
            {
                if (!t.name.StartsWith("FloorSlab_", System.StringComparison.Ordinal)
                    || !t.TryGetComponent<Renderer>(out var rr) || !rr.sharedMaterial) continue;
                var m = rr.sharedMaterial;
                if (!m.HasProperty("_BaseMap")) continue;
                var block = new MaterialPropertyBlock();
                rr.GetPropertyBlock(block);
                const float repeat = 1.8f;
                // The built-in cube top runs from UV (1,1) at (-X,-Z)
                // to (0,0) at (+X,+Z); phase against the maximum corner.
                Vector3 start = -(t.localPosition + t.localScale * .5f);
                block.SetVector("_BaseMap_ST", new Vector4(t.localScale.x / repeat, t.localScale.z / repeat,
                    Mathf.Repeat(start.x / repeat, 1f), Mathf.Repeat(start.z / repeat, 1f)));
                rr.SetPropertyBlock(block);
            }
        }
    }
}
