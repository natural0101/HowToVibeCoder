using HowToVibeCoder.Core;
using UnityEngine;

namespace HowToVibeCoder.Floor4
{
    public sealed partial class SecurityDirectory
    {
        private readonly Transform[] _logsOnDesk = new Transform[3];
        private readonly Transform[] _keyAtReader = new Transform[2], _keyInSlot = new Transform[2];
        private Transform _recorded, _pressureBar;
        private int _caseBits = -1;
        private const float LockTime = .50f;
        private float _lockAge;

        // Only the terminals with working station triggers carry evidence.
        // In particular, the second polygraph across the partition is scenery.
        private void FitCaseProps(Transform stations, Floor4Station[] controls)
        {
            Material metal = Finish(new Color32(155, 164, 164, 255), true);
            Material paper = Finish(new Color32(255, 242, 205, 255), false);
            Material seam = Finish(new Color32(78, 70, 57, 255), false);
            Material teal = Finish(new Color32(18, 83, 87, 255), false);
            Material mint = Finish(new Color32(91, 230, 177, 255), false);
            Material amber = Finish(new Color32(255, 177, 55, 255), false);
            Material brick = Finish(new Color32(153, 55, 42, 255), false);
            Material ColorKey(int i) => i == 0 ? amber : mint;
            var flat = Quaternion.Euler(90, 0, 0);

            Transform KeyTab(Transform root, int index, Vector3 bottom)
            {
                var tab = Node(root, "Pass " + (index + 1), bottom);
                var part = new ArchitecturalProfiles();
                part.Panel(metal, new(0, .087f, 0), new(.139f, .174f, .015f), .016f, .004f);
                part.Panel(ColorKey(index), new(0, .125f, 0), new(.146f, .112f, .026f), .018f, .004f);
                for (int face = 0; face < 2; ++face)
                {
                    var sign = Face(tab, face, .014f);
                    Plate(sign, new(0, .129f, 0), .086f, .076f, .003f, teal);
                    var center = Node(sign, "Number", Vector3.up * .129f);
                    Letter(center, 0, .068f, .059f, Stop.None, (index + 1).ToString());
                }
                part.Install(tab, "Enamel key");
                return tab;
            }

            foreach (Transform item in stations)
            {
                if (item.name.StartsWith("audit_terminal_", System.StringComparison.Ordinal))
                {
                    int n = item.name[^1] - '0';
                    if ((uint)n >= 3 || _logsOnDesk[n]) continue;
                    var sheet = Node(item, "Log slip", new Vector3(.10f, 1.203f, .117f));
                    sheet.localRotation = Quaternion.Euler(90, 180, n == 1 ? 3f : -2f);
                    var copy = new ArchitecturalProfiles();
                    copy.Panel(paper, Vector3.zero, new(.236f, .155f, .008f), .006f, .001f);
                    copy.Panel(teal, new(0, .051f, -.005f), new(.225f, .04f, .002f), .004f, .0005f);
                    copy.Panel(seam, new(-.019f, .009f, -.005f), new(.17f, .008f, .002f), .002f, .0005f);
                    copy.Panel(seam, new(-.039f, -.017f, -.005f), new(.13f, .008f, .002f), .002f, .0005f);
                    copy.Panel(brick, new(.071f, -.041f, -.005f), new(.065f, .018f, .003f), .004f, .0005f);
                    copy.Install(sheet, "Carbon copy");
                    var line = Node(sheet, "Time", new(0, .051f, -.003f));
                    Letter(line, 0, .207f, .026f, Stop.None, AuditFile.Stamp(n));
                    _logsOnDesk[n] = sheet;
                }
                else if (item.name == "f4_biometric_reader")
                {
                    var sensor = System.Array.Find(controls, s => s.Kind == Floor4StationKind.BiometricKey &&
                        (s.transform.position - item.position).sqrMagnitude < .13f);
                    if (!sensor || (uint)sensor.Index >= 2) continue;
                    int i = sensor.Index;
                    var holder = Node(item, "Pass tray", new(0, .837f, .173f));
                    var clip = new ArchitecturalProfiles();
                    clip.Panel(_shell, new(0, 0, .006f), new(.19f, .047f, .098f), .014f, .005f);
                    clip.Panel(metal, new(0, .017f, .009f), new(.161f, .04f, .059f), .008f, .003f);
                    clip.Panel(_ink, new(0, .037f, .012f), new(.147f, .003f, .027f), .001f, .0005f);
                    clip.Install(holder, "Pickup slot");
                    _keyAtReader[i] = KeyTab(holder, i, new Vector3(0, -.024f, .012f));
                }
                else if (item.name == "f4_polygraph" && System.Array.Exists(controls,
                    s => s.Kind == Floor4StationKind.Polygraph && (s.transform.position - item.position).sqrMagnitude < 1.21f))
                {
                    // This is the side of the table under the existing E prompt.
                    // A saddle wraps the lip; the cables and the screen stay clear.
                    var dock = Node(item, "Twin key receiver", new(.907f, .795f, 0));
                    var body = new ArchitecturalProfiles();
                    body.Panel(_shell, new(-.038f, -.084f, 0), new(.448f, .333f, .036f), .032f, .008f, flat);
                    body.Panel(metal, new(0, .022f, 0), new(.387f, .286f, .048f), .032f, .009f, flat);
                    body.Panel(_shell, new(.045f, -.03f, 0), new(.219f, .28f, .073f), .013f, .004f, flat);
                    body.Panel(teal, new(0, .067f, 0), new(.373f, .27f, .063f), .028f, .007f, flat);
                    for (int side = 0; side < 2; ++side)
                    {
                        var display = Face(dock, side, .148f);
                        Plate(display, new(0, .044f, 0), .35f, .08f, .016f, _ink);
                        var name = Node(display, "Label", new(0, .044f, -.009f));
                        Letter(name, 0, .32f, .049f, Stop.Polygraph, "ПОЛИГРАФ", "POLYGRAPH", "测谎仪");
                    }
                    for (int i = 0; i < 2; ++i)
                    {
                        float x = i == 0 ? .086f : -.086f;
                        body.Panel(ColorKey(i), new(x, .099f, 0), new(.161f, .074f, .011f), .009f, .002f, flat);
                        body.Panel(_ink, new(x, .105f, 0), new(.15f, .032f, .004f), .005f, .001f, flat);
                        _keyInSlot[i] = KeyTab(dock, i, new Vector3(x, .027f, 0));
                        for (int side = 0; side < 2; ++side)
                        {
                            var number = Node(dock, "Channel", new(x, .101f, side == 0 ? -.082f : .082f));
                            number.localRotation = Quaternion.Euler(90, side * 180, 0);
                            Letter(number, 0, .095f, .049f, Stop.None, (i + 1).ToString());
                        }
                    }
                    body.Install(dock, "Two inputs");
                    _pressureBar = Node(dock, "Retention latch", Vector3.zero);
                    Plate(_pressureBar, Vector3.zero, .328f, .018f, .017f, mint);
                }
                else if (item.name == "f4_contract_lectern" && Mathf.Abs(item.position.z - 12.7f) < .001f)
                {
                    var tab = Node(item, "Evidence rail", new(0, 1.09f, .277f), 180);
                    Plate(tab, Vector3.zero, .393f, .054f, .006f, teal);
                    bool service = item.position.x > -13;
                    var line = Node(tab, "Reference", new(0, 0, -.002f));
                    Letter(line, 0, .32f, .038f, Stop.Compare, service ? "04 / B" : "04 / A");
                    if (!service) continue;
                    _recorded = Node(item, "Audit approved", new(-.028f, 1.154f, -.071f));
                    _recorded.localRotation = Quaternion.Euler(90, 180, -5f);
                    Plate(_recorded, Vector3.zero, .212f, .048f, .005f, teal);
                    Letter(_recorded, 0, .189f, .032f, Stop.None, "СВЕРЕНО", "CHECKED", "已核对");
                }
            }
        }

        // One E commits both keys. Guide the two metal ends into their
        // numbered slots in sequence before moving the latch across them.
        // This is presentation only: a reload never replays the operation.
        private void SetReceiverPose(float age)
        {
            for (int i = 0; i < _keyInSlot.Length; ++i)
            {
                var key = _keyInSlot[i];
                if (!key) continue;
                float side = i == 0 ? 1f : -1f;
                float approach = 1f - Mathf.SmoothStep(0f, 1f, age / (.13f + i * .12f));
                float feed = 1f - Mathf.SmoothStep(0f, 1f, (age - .13f - i * .12f) / .105f);
                key.localPosition = new Vector3(side * (.086f + .035f * approach),
                    .027f + .085f * feed + (.114f + .035f * i) * approach, .15f * approach);
                key.localRotation = Quaternion.Euler(-22f * approach, 0f, -side * 9f * approach);
            }
            if (_pressureBar)
            {
                float shut = Mathf.SmoothStep(0, 1, (age - .355f) / (LockTime - .355f));
                _pressureBar.localPosition = new Vector3(0, .111f, Mathf.Lerp(.117f, .028f, shut));
            }
        }

        internal void RestoreCasePose()
        {
            // A restored identity has already crossed the latch. Only a fresh
            // verification in play should insert the two keys in sequence.
            _caseBits = -1;
            RefreshCaseProps();
        }

        private void RefreshCaseProps()
        {
            int bits = (_floor.AuditMask & 7) | ((_floor.KeyMask & 3) << 3) |
                (_floor.IdentityVerified ? 32 : 0) | (_floor.LeaksSealed ? 64 : 0);
            if (bits != _caseBits)
            {
                if (!_floor.IdentityVerified) _lockAge = 0f;
                else if (_caseBits < 0 || GameSaveSystem.IsLoadPending) _lockAge = LockTime;
                if (_floor.IdentityVerified) SetReceiverPose(_lockAge);
                _caseBits = bits;
                for (int i = 0; i < _logsOnDesk.Length; ++i)
                    if (_logsOnDesk[i]) _logsOnDesk[i].gameObject.SetActive((_floor.AuditMask & (1 << i)) == 0);
                for (int i = 0; i < _keyAtReader.Length; ++i)
                {
                    if (_keyAtReader[i]) _keyAtReader[i].gameObject.SetActive((_floor.KeyMask & (1 << i)) == 0);
                    if (_keyInSlot[i]) _keyInSlot[i].gameObject.SetActive(_floor.IdentityVerified);
                }
                if (_recorded) _recorded.gameObject.SetActive(_floor.LeaksSealed);
                if (_pressureBar) _pressureBar.gameObject.SetActive(_floor.IdentityVerified);
            }
            if (_floor.IdentityVerified && _lockAge < LockTime)
            {
                var game = GameStateManager.Instance;
                if (!game || game.CurrentScreen != GameScreen.Playing) return;
                _lockAge = Mathf.MoveTowards(_lockAge, LockTime, Time.deltaTime);
                SetReceiverPose(_lockAge);
            }
        }
    }
}
