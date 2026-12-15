using UnityEngine;
using HowToVibeCoder.Core;
using Job = HowToVibeCoder.Narrative.TicketSeventeen;
using Leg = HowToVibeCoder.Narrative.TicketSeventeen.Leg;

namespace HowToVibeCoder.Entities
{
    public sealed partial class LobbyDirectory
    {
        private Transform _safe17, _lid17, _tray17, _dock17, _report17, _memo17, _socket17;
        private GameObject _key17, _blank17;
        private static LobbyDirectory _station17;
        private PressMotion _press17;
        private bool _restored17;

        // Update handles E before LateUpdate has moved the hardware. A newly
        // committed leg is never ready on the strength of the preceding leg.
        internal static bool DispatchMoving(Leg step) => _station17 && _station17.isActiveAndEnabled &&
            _station17._restored17 && _station17._press17.Moving(step);

        // Use the physical part itself, not the collider centre. A single
        // generous E target still covers the whole appliance.
        internal static Vector3 DispatchAim(Leg step)
        {
            var desk = _station17;
            if (!desk || !desk._lid17 || !desk._safe17) return default;
            return step switch
            {
                Leg.Sheet => desk._memo17.position,
                Leg.Unlocked => desk._key17.transform.position + Vector3.up * .075f,
                Leg.CarryBoth => desk._socket17.position + desk._socket17.up * .038f,
                Leg.Printed => desk._report17.position,
                _ => desk._blank17.transform.position
            };
        }

        private struct PressMotion
        {
            private Leg _shown;
            internal float drawer, key, report;

            internal bool Moving(Leg step) => step switch
            {
                Leg.Unlocked => _shown != step || drawer < 1f,
                Leg.Docked => _shown != step || key < 1f,
                Leg.Printed => _shown != step || report < 1f,
                _ => false
            };

            internal void Advance(Leg step, float dt)
            {
                _shown = step;
                drawer = Mathf.MoveTowards(drawer, step == Leg.Unlocked ? 1f : 0f, dt * 2.45f);
                key = Mathf.MoveTowards(key, step >= Leg.Docked ? 1f : 0f, dt * 3.2f);
                report = Mathf.MoveTowards(report, step == Leg.Printed ? 1f : 0f, dt * 1.68f);
            }
        }

        private void FitDispatch()
        {
            var cabinet = transform.Find("OfficeProps_347/Prop_81_FilingCabinet");
            var copier = transform.Find("OfficeProps_347/Prop_182_XeroxPhotocopier");
            if (!cabinet || !copier) return;

            _station17 = this;
            var planter = transform.Find("OfficeProps_347/Prop_64_PottedFicus");
            if (planter && !planter.GetComponentInChildren<Collider>())
                planter.position = new Vector3(-14.1f, planter.position.y, 3.28f);
            var mint = Finish(new Color32(86, 223, 172, 255), false);
            var apricot = Finish(new Color32(240, 156, 48, 255), false);
            var binding = Finish(new Color32(7, 62, 70, 255), false);
            var paper = Finish(new Color32(240, 224, 180, 255), false);
            var red = Finish(new Color32(144, 44, 32, 255), false);
            var mark = Finish(new Color32(27, 38, 42, 255), false);
            var nickel = Finish(new Color32(164, 151, 129, 255), true);

            // Local +X on the installed filing cabinet faces the corridor to the south.
            // Seat the lock rail over the second pair of pulls, not across the whole bay.
            _safe17 = Node(cabinet, "Dispatch17", new Vector3(.507f, 1.14f, 0), -90);
            var body = new ArchitecturalProfiles();
            void Faceplate(Material m, float x, float y, float z, float w, float h, float d, float r) =>
                body.Panel(m, new Vector3(x, y, z), new Vector3(w, h, d), r, Mathf.Min(.005f, d * .3f));
            Faceplate(_shell, 0, 0, -.006f, .866f, .344f, .104f, .045f);
            Faceplate(nickel, 0, 0, -.059f, .85f, .332f, .013f, .04f);
            Faceplate(binding, 0, 0, -.065f, .836f, .316f, .012f, .034f);
            Faceplate(mark, -.23f, -.024f, -.077f, .319f, .182f, .019f, .021f);
            Faceplate(apricot, -.23f, .108f, -.075f, .318f, .019f, .013f, .008f);
            Faceplate(_ink, .273f, 0, -.074f, .21f, .278f, .02f, .022f);
            for (int i = 0; i < 12; ++i)
                Faceplate(i == 11 ? mint : i == 9 ? apricot : nickel,
                    .273f + (i % 3 - 1) * .063f, .093f - i / 3 * .062f, -.089f,
                    .052f, .05f, .022f, .012f);

            var label = Node(_safe17, "Job number", new Vector3(.05f, .027f, -.078f));
            Letter(label, 0, .173f, .101f, Stop.None, "17");
            var slip = Node(_safe17, "Folded memo", new Vector3(.045f, -.071f, -.087f));
            _memo17 = slip;
            slip.localRotation = Quaternion.Euler(-9, 0, -6);
            Plate(slip, Vector3.zero, .153f, .095f, .006f, paper);
            Plate(slip, new Vector3(.015f, .042f, -.004f), .077f, .014f, .005f, apricot);
            Plate(slip, new Vector3(-.011f, .012f, -.004f), .101f, .005f, .004f, red);
            Plate(slip, new Vector3(-.019f, -.01f, -.004f), .085f, .005f, .004f, mark);
            body.Install(_safe17, "Enamel lock");

            _tray17 = Node(_safe17, "Seal drawer", new Vector3(-.23f, -.023f, -.089f));
            var rail = new ArchitecturalProfiles();
            rail.Panel(_shell, new Vector3(0, -.066f, .098f), new Vector3(.285f, .21f, .018f),
                .015f, .004f, Quaternion.Euler(90, 0, 0));
            rail.Panel(_trim, Vector3.zero, new Vector3(.3f, .148f, .02f), .018f, .005f);
            rail.Panel(binding, new Vector3(0, 0, -.011f), new Vector3(.284f, .133f, .007f), .014f, .002f);
            rail.Panel(nickel, new Vector3(0, .015f, -.024f), new Vector3(.176f, .031f, .03f), .011f, .004f);
            rail.Panel(mint, new Vector3(0, -.036f, -.015f), new Vector3(.151f, .013f, .005f), .005f, .001f);
            rail.Install(_tray17, "Travel box");

            Transform Die(Transform parent, Vector3 at)
            {
                var stamp = Node(parent, "Stamp key", at);
                var spindle = new ArchitecturalProfiles();
                void Turn(Material m, float low, float high, float radius) =>
                    spindle.Rod(m, Vector3.up * low, Vector3.up * high, radius, .003f, 32);
                Turn(mark, 0, .02f, .064f);
                Turn(apricot, .018f, .05f, .061f);
                Turn(nickel, .049f, .075f, .038f);
                Turn(binding, .07f, .121f, .032f);
                Turn(apricot, .112f, .147f, .066f);
                Turn(mark, .145f, .151f, .053f);
                Turn(mint, .15f, .155f, .045f);
                spindle.Install(stamp, "Stamp spindle");
                return stamp;
            }
            _key17 = Die(_tray17, new Vector3(0, -.056f, .1f)).gameObject;

            // Stand clear of the tilted touchscreen, warning lens, paper and rack.
            _lid17 = Node(copier, "Sheet reader", Vector3.zero);
            var volume = _lid17.gameObject.AddComponent<BoxCollider>();
            volume.isTrigger = true;
            volume.center = new Vector3(-.02f, 1.192f, -.058f);
            volume.size = new Vector3(.94f, .218f, .62f);

            var reader = Node(_lid17, "Stamp socket", new Vector3(.23f, 1.153f, -.018f));
            _socket17 = reader;
            reader.localRotation = Quaternion.Euler(-11.5f, 0, 0);
            var unit = new ArchitecturalProfiles();
            var flat = Quaternion.Euler(90, 0, 0);
            unit.Panel(nickel, Vector3.zero, new Vector3(.253f, .331f, .043f), .036f, .01f, flat);
            unit.Panel(binding, Vector3.up * .016f, new Vector3(.242f, .321f, .022f), .032f, .008f, flat);
            unit.Rod(apricot, Vector3.up * .025f, Vector3.up * .036f, .09f, .003f, 40);
            unit.Rod(mark, Vector3.up * .034f, Vector3.up * .038f, .079f, .002f, 40);
            unit.Install(reader, "Inlay");
            var serial = Node(reader, "Station", new Vector3(0, .029f, -.126f));
            serial.localRotation = flat;
            Letter(serial, 0, .12f, .037f, Stop.None, "17");
            _dock17 = Die(reader, Vector3.up * .024f);

            // A level guide over the tilted paper stack. The roller hides the
            // trailing edge as the blank slides in and the stamped copy returns.
            var rails = new ArchitecturalProfiles();
            rails.Panel(mark, new Vector3(-.222f, 1.158f, -.031f), new Vector3(.366f, .432f, .044f),
                .022f, .007f, flat);
            foreach (float x in new[] { -.384f, -.06f })
                rails.Panel(nickel, new Vector3(x, 1.184f, -.031f), new Vector3(.021f, .404f, .024f),
                    .007f, .003f, flat);
            rails.Panel(binding, new Vector3(-.222f, 1.199f, .153f), new Vector3(.351f, .079f, .022f),
                .017f, .004f, flat);
            rails.Panel(apricot, new Vector3(-.222f, 1.209f, .137f), new Vector3(.271f, .006f, .003f),
                .002f, .0006f, flat);
            rails.Install(_lid17, "Paper guides");

            Transform Sheet(string id, Vector3 pos, bool stamped)
            {
                var page = Node(_lid17, id, pos);
                var pad = new ArchitecturalProfiles();
                pad.Panel(paper, Vector3.zero, new Vector3(.293f, .351f, .006f), .008f, .0015f, flat);
                pad.Panel(stamped ? mint : apricot, new Vector3(0, .004f, .103f), new Vector3(.292f, .081f, .002f), .003f, .0005f, flat);
                pad.Panel(binding, new Vector3(-.06f, .005f, .106f), new Vector3(.12f, .014f, .002f), .002f, .0006f, flat);
                pad.Panel(binding, new Vector3(-.006f, .004f, .033f), new Vector3(.228f, .009f, .002f), .003f, .0006f, flat);
                pad.Panel(binding, new Vector3(-.031f, .004f, .002f), new Vector3(.178f, .009f, .002f), .003f, .0006f, flat);
                if (stamped)
                {
                    var foot = new Vector3(.064f, 0, -.09f);
                    pad.Rod(red, foot, foot + Vector3.up * .005f, .057f, .001f, 32);
                    pad.Rod(paper, foot + Vector3.up * .004f, foot + Vector3.up * .006f, .051f, .0005f, 32);
                    // A tiny three-toed clerk's stamp instead of a prohibition sign.
                    void Pad(float x, float z, float r)
                    {
                        var center = foot + new Vector3(x, .006f, z);
                        pad.Rod(red, center, center + Vector3.up * .002f, r, .0005f, 16);
                    }
                    Pad(0, -.012f, .02f);
                    Pad(-.027f, .012f, .009f);
                    Pad(0, .025f, .009f);
                    Pad(.027f, .012f, .009f);
                }
                pad.Install(page, "Control copy");
                return page;
            }
            _blank17 = Sheet("Form", new Vector3(-.222f, 1.184f, -.044f), false).gameObject;
            _report17 = Sheet("Report", new Vector3(-.222f, 1.184f, -.044f), true);
            _safe17.gameObject.SetActive(false);
            _lid17.gameObject.SetActive(false);
        }

        private void RefreshDispatch(GameStateManager game)
        {
            if (!_safe17 || !_lid17) return;
            bool live = Job.InOffice(game);
            if (_safe17.gameObject.activeSelf != live)
            {
                _safe17.gameObject.SetActive(live);
                _lid17.gameObject.SetActive(live);
                _restored17 = false;
            }
            if (!live) return;

            var step = Job.Step(game);
            float motion = !_restored17 ? 1f : game.CurrentScreen == GameScreen.Playing ? Time.deltaTime : 0f;
            _restored17 = true;
            _press17.Advance(step, motion);
            _tray17.localPosition = new Vector3(-.23f, -.023f, -.09f - .201f * Mathf.SmoothStep(0, 1, _press17.drawer));
            _key17.SetActive(step == Leg.Unlocked);
            _dock17.gameObject.SetActive(step >= Leg.Docked);
            _dock17.localPosition = Vector3.up * Mathf.Lerp(.179f, .024f, Mathf.SmoothStep(0, 1, _press17.key));
            bool feeding = step == Leg.Printed && _press17.report < .43f;
            _blank17.SetActive(step < Leg.Sheet || feeding);
            _report17.gameObject.SetActive(step == Leg.Printed && !feeding);
            if (step < Leg.Sheet || step == Leg.Printed)
            {
                // Both pieces travel on the same pair of runners.
                float slide = step < Leg.Sheet ? 0f : feeding ? _press17.report / .43f : (1f - _press17.report) / .57f;
                var sheet = feeding || step < Leg.Sheet ? _blank17.transform : _report17;
                sheet.localPosition = new Vector3(-.222f, 1.184f, -.044f + .137f * Mathf.SmoothStep(0, 1, slide));
            }
        }
    }
}
