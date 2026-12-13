using System.Collections.Generic;
using HowToVibeCoder.Core;
using UnityEngine;

namespace HowToVibeCoder.Floor3
{
    // All directions are expressed from the arriving lift (-Z). The other faces
    // reverse the arrows, not the lettering. No screen-space beacons or colliders.
    public sealed class Floor3Wayfinding : OfficeDirectory<Floor3Wayfinding.Stop>
    {
        public enum Stop { None, Exchange, A, B, C, Power, Farm }
        private Floor3Director _floor;
        private Material _gold, _white;
        // Walk down the trading aisles first, then cross to the server room once.
        // Cabinet indices are save identifiers: A=0, B=2, C=1, not alphabetical.
        private static Stop NextCabinet(int mask) =>
            (mask & 1) == 0 ? Stop.A : (mask & 4) == 0 ? Stop.B : (mask & 2) == 0 ? Stop.C : Stop.Power;

        internal static string FuseObjective(int mask, int count)
        {
            string instruction = NextCabinet(mask) switch
            {
                Stop.A => LocalizationDB.T("Шкаф A между столами на бирже.",
                    "Cabinet A between the trading desks.", "交易区办公桌之间的 A 柜。"),
                Stop.B => LocalizationDB.T("Шкаф B за последним рядом столов, у кофейного автомата.",
                    "Cabinet B past the last trading desks, near the coffee machine.", "交易区最后一排桌子后方，咖啡机附近的 B 柜。"),
                Stop.C => LocalizationDB.T("Шкаф C в серверной. Вход напротив щита питания.",
                    "Cabinet C in the server room. Enter opposite the power panel.", "机房内的 C 柜。入口在配电箱对面。"),
                _ => LocalizationDB.T("Включи питание на щите у входа в серверную.",
                    "Turn on the power at the panel outside the server room.", "在机房门口的配电箱接通电源。")
            };
            return string.Format(LocalizationDB.T("Предохранители {0}/3. {1}", "Fuses {0}/3. {1}", "保险丝 {0}/3。{1}"), count, instruction);
        }

        public static void Install(Floor3Director director)
        {
            if (!director || director.TryGetComponent<Floor3Wayfinding>(out _)) return;
            var signs = director.gameObject.AddComponent<Floor3Wayfinding>();
            signs._floor = director;
            signs.Build();
            signs.Refresh();
        }

        protected override Stop Destination()
        {
            if (_floor.Finished || _floor.BossActive || (_floor.Boss && _floor.Boss.Defeated)) return Stop.None;
            if (!_floor.PowerOnline)
                return _floor.Briefed || _floor.FuseMask != 0 ? NextCabinet(_floor.FuseMask) : Stop.Exchange;
            return _floor.CoolingMask == 7 && !_floor.FeedOnline ? Stop.Exchange : Stop.Farm;
        }

        private void Build()
        {
            _latin = Typeface(RuntimeModelLoader.LoadFontOrBuiltin("01_Unbounded.ttf"));
            _shell = Finish(new Color32(62, 70, 77, 255), true);
            _trim = Finish(new Color32(196, 159, 103, 255), true);
            _ink = Finish(new Color32(25, 33, 38, 255), false);
            _gold = Finish(Amber, false);
            _white = Finish(Ivory, false);

            var junction = Pendant("Exchange directory", new Vector3(0, 3.04f, 14), 180, 5.86f, .58f, 4.65f);
            for (int face = 0; face < 2; face++)
            {
                var side = Face(junction, face, .079f);
                int right = face == 0 ? 1 : -1;
                Arrow(side, right, _gold);
                Arrow(side, -right, _white);
                Letter(side, -1.40f * right, 1.90f, .29f, Stop.C, "СЕРВЕРНАЯ", "SERVERS", "机房");
                Letter(side, 1.40f * right, 1.90f, .29f, Stop.Exchange, "БИРЖА", "EXCHANGE", "交易区");
                Letter(side, 0, .54f, .39f, Stop.None, "03");
                foreach (int dir in new[] { -1, 1 })
                    Plate(side, new Vector3(.35f * dir, 0, 0), .009f, .32f, .003f, _trim);
            }
            Inlay();
            LightTradingRows();

            // The staff-facing half and the quotation socket are separate interaction
            // volumes on opposite sides of this desk. Keep both names readable.
            var desk = Pendant("Exchange counter", new Vector3(-8, 2.67f, 15.32f), 231, 2.48f, .42f, 4.13f);
            Letter(Face(desk, 0, .079f), 0, 2.19f, .29f, Stop.Exchange, "КРИСТИНА", "KRISTINA", "克里斯蒂娜");
            Letter(Face(desk, 1, .079f), 0, 2.19f, .29f, Stop.Exchange, "КОТИРОВКИ", "QUOTES", "行情");
            Plate(desk, new Vector3(0, -.214f, 0), 2.28f, .016f, .085f, _gold);
            var light = Node(desk, "Counter wash", new Vector3(0, -.23f, 0)).gameObject.AddComponent<Light>();
            light.transform.LookAt(new Vector3(-8, 1.05f, 15.6f));
            light.type = LightType.Spot;
            light.color = new Color(1f, .88f, .72f);
            light.innerSpotAngle = 67f;
            light.spotAngle = 119f;
            light.range = 4;
            light.intensity = 5;

            // Stand clear of the gates and their motors. The farm doors are 3.60 m high.
            var farm = Pendant("Farm entrance", new Vector3(0, 3.94f, -3.32f), 180, 3.24f, .43f, 4.65f);
            Letter(Face(farm, 0, .079f), 0, 2.85f, .31f, Stop.Farm, "ФЕРМА", "FARM", "矿场");
            Letter(Face(farm, 1, .079f), 0, 2.85f, .31f, Stop.Exchange, "БИРЖА", "EXCHANGE", "交易区");

            foreach (var station in FindObjectsByType<Floor3Station>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (station.gameObject.scene != gameObject.scene) continue;
                if (station.Kind == Floor3StationKind.GpuFuse)
                {
                    var stop = station.Index switch { 0 => Stop.A, 2 => Stop.B, _ => Stop.C };
                    Cabinet(station.transform.position + Vector3.back * .3f, stop);
                }
                else if (station.Kind == Floor3StationKind.PowerPanel)
                    Cabinet(station.transform.position + Vector3.forward * .5f, Stop.Power);
            }
        }

        // A low task rail over each pair of monitor banks gives the dealing
        // area a warmer, human scale. Keep the entrance, desk signs and cross
        // aisles unobstructed. Each section hangs from the acoustic canopy.
        private void LightTradingRows()
        {
            var lightStrip = Finish(new Color(1.65f, 1.35f, .93f), false);
            var rail = Finish(new Color32(126, 91, 65, 255), true);
            foreach (float z in new[] { 12.2f, 6.2f, .2f })
            {
                var beam = Node(transform, "Trading task rail", new Vector3(-15, 3.04f, z));
                Plate(beam, Vector3.zero, 13.48f, .155f, .58f, rail);
                Plate(beam, Vector3.down * .076f, 13.52f, .037f, .6f, _shell);
                foreach (float edge in new[] { -.24f, .24f })
                    Plate(beam, new Vector3(0, -.093f, edge), 13.41f, .028f, .064f, lightStrip);
                foreach (float x in new[] { -6.38f, -2.58f, 2.58f, 6.38f })
                {
                    Plate(beam, new Vector3(x, .605f, 0), .024f, 1.21f, .026f, _shell);
                    Plate(beam, new Vector3(x, .106f, 0), .056f, .069f, .059f, _trim);
                }
                // Rake light across the seated faces. The ceiling keys are
                // directly above the rail and don't illuminate their eyes.
                foreach (float x in new[] { 0f, 5f })
                {
                    var spot = Node(beam, "Seat light", new Vector3(x, -.115f, .24f)).gameObject.AddComponent<Light>();
                    spot.transform.LookAt(new Vector3(x - 15f, 1.05f, z + 1.45f));
                    spot.type = LightType.Spot;
                    spot.intensity = 6.5f;
                    spot.spotAngle = 96f;
                    spot.innerSpotAngle = 55f;
                    spot.color = new Color(1f, .86f, .68f);
                    spot.range = 4.7f;
                }
            }
        }

        // Raised, two-sided destination signs are fixed to the 2 m cabinets, not
        // parented to the pickups, which turn off as soon as a fuse is taken.
        private void Cabinet(Vector3 position, Stop stop)
        {
            var cap = Node(transform, stop + " header", position + Vector3.up * 2.17f);
            Plate(cap, new Vector3(0, -.15f, 0), .68f, .05f, .17f, _trim);
            Plate(cap, Vector3.zero, .82f, .27f, .14f, _shell);
            for (int i = 0; i < 2; i++)
            {
                var side = Face(cap, i, .071f);
                Plate(side, Vector3.zero, .795f, .245f, .005f, _ink);
                if (stop == Stop.Power) Letter(side, 0, .72f, .18f, stop, "ПИТАНИЕ", "POWER", "配电");
                else Letter(side, 0, .72f, .22f, stop, "GPU " + stop);
            }
        }

        // A flush insert sweeps off the centre runner BEFORE the copper pipe
        // ends. It stops on the employee side, not at the quotation terminal.
        private void Inlay()
        {
            var points = new List<Vector3>();
            var faces = new List<int>();
            void Pair(float x, float z, float dx, float dz)
            {
                int i = points.Count;
                points.Add(new Vector3(x - dx, .015f, z - dz));
                points.Add(new Vector3(x + dx, .015f, z + dz));
                if (i > 0) faces.AddRange(new[] { i - 2, i, i + 1, i - 2, i + 1, i - 1 });
            }
            const float half = .044f;
            Pair(-.82f, 19.98f, -half, 0);
            for (int i = 0; i <= 20; i++)
            {
                float a = i * Mathf.PI / 40;
                float c = Mathf.Cos(a), s = Mathf.Sin(a);
                Pair(-2.02f + 1.2f * c, 17.35f - 1.2f * s, -half * c, half * s);
            }
            Pair(-6.48f, 16.15f, 0, half);
            var inlay = new Mesh { name = "Exchange inlay" };
            inlay.SetVertices(points);
            inlay.SetTriangles(faces, 0);
            inlay.RecalculateNormals();
            _owned.Add(inlay);
            var root = Node(transform, "Exchange inlay", Vector3.zero);
            Render(root, inlay, _gold);
            for (int side = -1; side <= 1; side += 2)
            {
                var joint = Plate(root, new Vector3(-6.36f, .012f, 16.15f + side * .136f), .46f, .09f, .007f, _gold);
                joint.localRotation = Quaternion.Euler(0, -side * 45, 0) * Quaternion.Euler(90, 0, 0);
            }
        }

    }
}
