using System.Collections.Generic;
using HowToVibeCoder.Core;
using UnityEngine;

namespace HowToVibeCoder.Floor3
{
    // All directions are expressed from the arriving lift (-Z). The other faces
    // reverse the arrows, not the lettering. No screen-space beacons or colliders.
    public sealed partial class Floor3Wayfinding : OfficeDirectory<Floor3Wayfinding.Stop>
    {
        public enum Stop { None, Exchange, A, B, C, Power, Farm, TradingWing, ServerWing, Quotes, Start, ValveI, ValveII, ValveIII }
        private Floor3Director _floor;
        protected override bool PointsTo(Stop sign, Stop next) => sign switch
        {
            Stop.TradingWing => next is Stop.Exchange or Stop.A or Stop.B or Stop.Quotes,
            Stop.Farm => next is Stop.Start or Stop.ValveI or Stop.ValveII or Stop.ValveIII,
            Stop.ServerWing => next is Stop.C or Stop.Power,
            _ => base.PointsTo(sign, next)
        };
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

        protected override Stop Destination() => NextStop(_floor);
        internal static Stop NextStop(Floor3Director floor)
        {
            if (floor.Finished || floor.BossActive || (floor.Boss && floor.Boss.Defeated)) return Stop.None;
            if (!floor.PowerOnline)
                return floor.Briefed || floor.FuseMask != 0 ? NextCabinet(floor.FuseMask) : Stop.Exchange;
            if (!floor.PlantOnline) return ValveStop(floor.NextCoolingValve);
            return floor.ReadyForBoss ? Stop.Start : Stop.Quotes;
        }

        private void Build()
        {
            _latin = Typeface(RuntimeModelLoader.LoadFontOrBuiltin("01_Unbounded.ttf"));
            _shell = Finish(new Color32(62, 70, 77, 255), true);
            _trim = Finish(new Color32(196, 159, 103, 255), true);
            _ink = Finish(new Color32(25, 33, 38, 255), false);
            SettlementForms();
            var toTrading = RouteInk(Stop.TradingWing, Ivory);
            var toServers = RouteInk(Stop.ServerWing, Ivory);

            var junction = Pendant("Exchange directory", new Vector3(0, 3.04f, 14), 180, 5.86f, .58f, 4.65f);
            for (int face = 0; face < 2; face++)
            {
                var side = Face(junction, face, .079f);
                int right = face == 0 ? 1 : -1;
                Arrow(side, right, toTrading);
                Arrow(side, -right, toServers);
                Letter(side, -1.40f * right, 1.90f, .29f, Stop.ServerWing, "СЕРВЕРНАЯ", "SERVERS", "机房");
                Letter(side, 1.40f * right, 1.90f, .29f, Stop.TradingWing, "БИРЖА", "EXCHANGE", "交易区");
                Letter(side, 0, .54f, .39f, Stop.None, "03");
                foreach (int dir in new[] { -1, 1 })
                    Plate(side, new Vector3(.35f * dir, 0, 0), .009f, .32f, .003f, _trim);
            }
            Inlay(false);
            Inlay(true);
            LightTradingRows();
            CoolingGallery();

            // The staff-facing half and the quotation socket are separate interaction
            // volumes on opposite sides of this desk. Keep both names readable.
            var desk = Pendant("Exchange counter", new Vector3(-8, 2.67f, 15.32f), 231, 2.48f, .42f, 4.13f);
            Letter(Face(desk, 0, .079f), 0, 2.19f, .29f, Stop.Exchange, "КРИСТИНА", "KRISTINA", "克里斯蒂娜");
            Letter(Face(desk, 1, .079f), 0, 2.19f, .29f, Stop.Exchange, "КРИСТИНА", "KRISTINA", "克里斯蒂娜");
            var quotes = Pendant("Exchange feed", new Vector3(-7.74f, 2.31f, 13.42f), -24, 2.13f, .37f, 4.13f);
            Letter(Face(quotes, 0, .079f), 0, 1.94f, .24f, Stop.Quotes, "КОТИРОВКИ", "QUOTES", "行情");
            Plate(desk, new Vector3(0, -.214f, 0), 2.28f, .016f, .085f, Finish(Amber, false));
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
            Letter(Face(farm, 1, .079f), 0, 2.85f, .31f, Stop.Quotes, "БИРЖА", "EXCHANGE", "交易区");

            foreach (var station in FindObjectsByType<Floor3Station>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (station.gameObject.scene != gameObject.scene) continue;
                if (station.Kind == Floor3StationKind.CryoValve) ValvePlate(station);
                else if (station.Kind == Floor3StationKind.BossStart)
                {
                    // Fixed to the centre monitor, not a second overhead navigation board.
                    var tag = Node(transform, "Start console", station.transform.position + new Vector3(0, 1.62f, -.662f), 180);
                    Plate(tag, Vector3.down * .112f, .54f, .05f, .056f, _trim);
                    Plate(tag, Vector3.zero, .82f, .196f, .081f, _shell);
                    Plate(tag, Vector3.back * .041f, .80f, .176f, .006f, _ink);
                    Letter(Face(tag, 0, .045f), 0, .71f, .14f, Stop.Start, "ПУСК", "START", "启动");
                }
                else if (station.Kind == Floor3StationKind.GpuFuse)
                {
                    var stop = station.Index switch { 0 => Stop.A, 2 => Stop.B, _ => Stop.C };
                    Cabinet(station.transform.position + Vector3.back * .3f, stop);
                }
                else if (station.Kind == Floor3StationKind.PowerPanel)
                {
                    var centre = station.transform.position + Vector3.forward * .5f;
                    Cabinet(centre, Stop.Power);
                    PowerReadout(centre);
                    if (BatchNotes.Enabled) BuildBatchMeter(station, centre);
                }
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
            if (stop == Stop.Power) return;
            // End-on approach along the desks. Mount the letter below the
            // cap on the side of the cabinet, clear of the ceiling rail.
            foreach (int dir in new[] { -1, 1 })
            {
                var cheek = Node(cap, "Aisle tag", new Vector3(.43f * dir, -.43f, 0), -90f * dir);
                Plate(cheek, Vector3.zero, .30f, .31f, .016f, _trim);
                Plate(cheek, Vector3.back * .009f, .28f, .29f, .005f, _ink);
                Letter(Face(cheek, 0, .013f), 0, .21f, .23f, stop, stop.ToString());
            }
        }

        private static Stop ValveStop(int index) => index switch
        {
            0 => Stop.ValveI, 1 => Stop.ValveII, 2 => Stop.ValveIII, _ => Stop.None
        };

        // A two-sided identification plate on the cross-tie between the risers.
        // Stay inside the solid pipe assembly, below the rotating wheel. The return
        // from the rear lift to valve I sees the opposite face of the same numeral.
        private void ValvePlate(Floor3Station station)
        {
            int index = station.Index;
            var stop = ValveStop(index);
            if (stop == Stop.None) return;
            var tag = Node(transform, "Coolant " + Floor3Director.ValveMark(index),
                station.transform.position + new Vector3(0, .426f, .045f));
            Plate(tag, Vector3.back * .026f, .914f, .092f, .050f, _trim);
            Plate(tag, Vector3.zero, .716f, .430f, .110f, _shell);
            Plate(tag, Vector3.zero, .690f, .406f, .118f, RouteInk(stop, new Color32(56, 73, 78, 255)));
            Plate(tag, Vector3.zero, .626f, .342f, .126f, _ink);

            // Stencil numerals have no font fallback, perspective flip or translation.
            // The broad border lights with the figure only on the next station.
            // During combat the wheel alone signals heat and the vent cooldown.
            var numeral = RouteInk(stop, new Color32(203, 213, 211, 255));
            const float pitch = .156f;
            for (int i = 0; i <= index; i++)
                Plate(tag, Vector3.right * ((i - index * .5f) * pitch), .069f, .259f, .134f, numeral);
            for (int end = -1; end <= 1; end += 2)
                Plate(tag, Vector3.up * (.123f * end), .192f + index * pitch, .037f, .138f, numeral);
        }

        private readonly Transform[] _latches = new Transform[3];
        private readonly float[] _latchAngles = new float[3];
        private bool _moving;
        private readonly Material[] _lenses = new Material[3];
        private MaterialPropertyBlock _interlockBlock;
        private Renderer _interlock;
        private int _interlockSlot, _lastBus = -1;
        private static readonly int[] CabinetOrder = { 0, 2, 1 };

        private void PowerReadout(Vector3 centre)
        {
            var bank = Node(transform, "Power panel readout", centre);
            for (int i = 0; i < CabinetOrder.Length; i++)
            {
                int circuit = CabinetOrder[i];
                float x = (i - 1) * .22f;
                var mark = Node(bank, "Circuit", new Vector3(x, 1.481f, -.24f));
                Letter(mark, 0, .115f, .053f, Stop.None, ((char)('A' + i)).ToString());
                var latch = _latches[circuit] = Node(bank, "Rocker", new Vector3(x, 1.387f, -.277f));
                Plate(latch, Vector3.zero, .104f, .069f, .042f, _shell);
                _lenses[circuit] = Finish(Ivory, false);
                Plate(latch, new Vector3(0, .008f, -.022f), .076f, .021f, .005f, _lenses[circuit]);
            }
            // Bind the unique master insert, not the identical red isolators
            // on the pickup cabinets and the background service row.
            var props = _floor.EntryAnchor ? _floor.EntryAnchor.parent : null;
            if (props) BindInterlock(props);
            UpdatePowerReadout(true);
        }

        private void BindInterlock(Transform props)
        {
            foreach (Transform prop in props)
            {
                if (prop.name != "f3_power_cabinet" || !prop.Find("f3_switch_bank") ||
                    !prop.TryGetComponent<MeshRenderer>(out var shell)) continue;
                var finishes = shell.sharedMaterials;
                for (int i = 0; i < finishes.Length; i++)
                {
                    if (!finishes[i] || !finishes[i].name.StartsWith("Security interlock", System.StringComparison.Ordinal)) continue;
                    _interlock = shell;
                    _interlockBlock = new MaterialPropertyBlock();
                    _interlockSlot = i;
                    break;
                }
                break;
            }
        }

        private void Update()
        {
            if (_floor && _latches[0]) UpdatePowerReadout(false);
            if (_floor && _meter) ShowBatchMeter(false);
            if (_floor && _bands[0]) RefreshGallery();
        }

        private void UpdatePowerReadout(bool snap)
        {
            int mask = BatchNotes.Local(_floor) && !_floor.PowerOnline ? _floor.Batch.Connected : _floor.FuseMask;
            int state = (mask & 7) | (_floor.PowerOnline ? 8 : 0);
            bool changed = state != _lastBus;
            if (!changed && !_moving && !snap) return;
            _moving = false;
            if (changed && _interlock)
            {
                var signal = _floor.PowerOnline ? new Color(.05f, 1.3f, 1.55f)
                    : state == 7 ? new Color(1.7f, .72f, .065f) : new Color(1.1f, .06f, .022f);
                Floor3Director.WriteCircuitSignal(_interlockBlock, _interlock, _interlockSlot, signal);
            }
            for (int i = 0; i < _latches.Length; i++)
            {
                bool seated = (state & (1 << i)) != 0;
                if (changed)
                    _lenses[i].SetColor("_BaseColor", !seated ? new Color(.16f, .19f, .21f) :
                        _floor.PowerOnline ? new Color(.07f, 1.2f, 1.48f) : (Color)Amber);
                float target = seated ? -23f : 23f;
                if (_latchAngles[i] == target) continue;
                float angle = snap ? target : Mathf.MoveTowards(_latchAngles[i], target, 300f * Time.deltaTime);
                _latchAngles[i] = angle;
                _latches[i].localRotation = Quaternion.Euler(angle, 0, 0);
                _moving |= angle != target;
            }
            _lastBus = state;
        }

        // Separate approaches from lift and farm. The return route crosses the
        // aisle beyond the coolant bend and stops at the keyboard, not the NPC.
        private void Inlay(bool quotes)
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
            float flow = quotes ? 1 : -1;
            float turnZ = quotes ? 9.52f : 17.35f;
            Pair(-.82f, quotes ? -2.2f : 19.98f, half * flow, 0);
            for (int i = 0; i <= 20; i++)
            {
                float a = i * Mathf.PI / 40;
                float c = Mathf.Cos(a), s = Mathf.Sin(a);
                Pair(-2.02f + 1.2f * c, turnZ + flow * 1.2f * s, half * flow * c, half * s);
            }
            if (quotes)
            {
                for (int i = 0; i <= 20; i++)
                {
                    float a = i * Mathf.PI / 40;
                    float c = Mathf.Cos(a), s = Mathf.Sin(a);
                    Pair(-6.74f - 1.14f * s, 11.86f - 1.14f * c, half * s, half * c);
                }
                Pair(-7.88f, 12.35f, half, 0);
            }
            else Pair(-6.48f, 16.15f, 0, half);
            var inlay = new Mesh { name = quotes ? "Quote inlay" : "Exchange inlay" };
            inlay.SetVertices(points);
            inlay.SetTriangles(faces, 0);
            inlay.RecalculateNormals();
            _owned.Add(inlay);
            var root = Node(transform, inlay.name, Vector3.zero);
            var guide = RouteInk(quotes ? Stop.Quotes : Stop.Exchange, new Color32(99, 103, 106, 255));
            Render(root, inlay, guide);
            var head = Node(root, "Pointer", quotes ? new Vector3(-7.88f, .012f, 12.23f)
                : new Vector3(-6.36f, .012f, 16.15f), quotes ? 90 : 0);
            for (int side = -1; side <= 1; side += 2)
            {
                var joint = Plate(head, new Vector3(0, 0, side * .136f), .46f, .09f, .007f, guide);
                joint.localRotation = Quaternion.Euler(0, -side * 45, 0) * Quaternion.Euler(90, 0, 0);
            }
        }

    }
}
