using HowToVibeCoder.Core;
using UnityEngine;

namespace HowToVibeCoder.Floor2
{
    // At the glass junction the existing door labels are edge-on to the visitor.
    public sealed partial class IntakeDirectory : OfficeDirectory<IntakeDirectory.Stop>
    {
        public enum Stop { None, Reception, Tray, Kitchen, Interview, Archive, Retro, Frog, Sign, Match, Blanket, Light, Printer }
        private Floor2Director _floor;
        private readonly GameObject[] _interview = new GameObject[3], _records = new GameObject[5];
        private int _screen = -1, _files = -1;
        private readonly GameObject[] _intake = new GameObject[4];
        private int _received = -1;
        private readonly GameObject[] _agenda = new GameObject[7];
        private int _session = -1;
        private Renderer _signal;
        private int _slot;
        private MaterialPropertyBlock _light;

        internal static void Install(Floor2Director floor)
        {
            if (!floor || !floor.EntryAnchor || floor.TryGetComponent<IntakeDirectory>(out _)) return;
            var signs = floor.gameObject.AddComponent<IntakeDirectory>();
            signs._floor = floor;
            signs.Build(floor.EntryAnchor.parent);
            signs.Refresh();
        }

        protected override Stop Destination()
        {
            if (!_floor) return Stop.None;
            ShowWitness();
            int nodes = _floor.CompletedNodes;
            int state = _floor.Boss && _floor.Boss.Defeated ? 5 : _floor.BossActive ? 4 :
                (nodes & 1) + ((nodes >> 1) & 1) + ((nodes >> 2) & 1);
            if (_rail)
            {
                bool local = RetroNotes.Local(_floor);
                if (state == 3 && local && !_floor.Agenda.Filed) state = 6;
                ShowRail(local);
            }
            int accepted = Mathf.Clamp(_floor.FrogsDelivered, 0, 3);
            if (_received != accepted)
            {
                Select(_intake, accepted);
                _received = accepted;
            }
            if (_session != state)
            {
                Select(_agenda, state);
                _session = state;
            }
            int screen = (_floor.CompletedNodes & 4) != 0 ? 2 : _floor.InterviewVerified ? 1 : 0;
            int records = (_floor.CompletedNodes & 2) != 0 ? 4 : _floor.RecordCount;
            if (_files != records)
            {
                Select(_records, records);
                _files = records;
            }
            if (_screen != screen)
            {
                Select(_interview, screen);
                _screen = screen;
                if (_signal)
                {
                    Color color = screen == 2 ? new Color(.07f, .8f, .4f)
                        : screen == 1 ? new Color(1f, .55f, .04f) : new Color(.28f, .41f, .52f);
                    _signal.GetPropertyBlock(_light, _slot);
                    _light.SetColor("_EmissionColor", color);
                    _light.SetColor("emissiveFactor", color);
                    _signal.SetPropertyBlock(_light, _slot);
                }
            }
            return _floor.Wayfinding;
        }

        private static void Select(GameObject[] labels, int active)
        {
            for (int i = 0; i < labels.Length; i++)
                if (labels[i]) labels[i].SetActive(i == active);
        }

        private void Personnel(Transform props)
        {
            var terminal = props.Find("F2_Station_interview");
            var model = props.Find("f2_interview_kiosk");
            if (terminal && model)
            {
                var glass = Node(terminal, "Interview LCD", new Vector3(0, .046f, -.0035f), 180);
                Letter(glass, 0, .378f, .07f, Stop.None, "Собеседование", "Interview", "面试");
                for (int i = 0; i < _interview.Length; i++)
                    _interview[i] = Node(glass, "Status", Vector3.down * .09f).gameObject;
                Letter(_interview[0].transform, 0, .378f, .082f, Stop.None, "Ждём подпись", "Not signed", "等待签名");
                Letter(_interview[1].transform, 0, .378f, .082f, Stop.Interview, "Подтвердить", "Confirm", "确认");
                Letter(_interview[2].transform, 0, .378f, .082f, Stop.None, "Принято", "Filed", "已归档");
                foreach (var renderer in model.GetComponentsInChildren<MeshRenderer>())
                {
                    int slot = System.Array.FindIndex(renderer.sharedMaterials,
                        m => m && m.name.StartsWith("Interview signal", System.StringComparison.Ordinal));
                    if (slot < 0) continue;
                    _signal = renderer;
                    _light = new MaterialPropertyBlock();
                    _slot = slot;
                    break;
                }
            }

            var cases = props.Find("f2_filing_case");
            if (!cases) return;
            var tab = Node(cases, "Index tab", new Vector3(0, 2.574f, .571f), 180);
            Letter(tab, -.49f, 2.44f, .306f, Stop.Archive, "АРХИВ", "ARCHIVE", "档案室");
            for (int i = 0; i < _records.Length; i++)
            {
                var counter = Node(tab, "Files", Vector3.right * 1.33f);
                _records[i] = counter.gameObject;
                if (i == 4) Letter(counter, 0, .84f, .306f, Stop.None, "Сдано", "Filed", "已归档");
                else Letter(counter, 0, .84f, .306f, Stop.Archive, i + "/3");
            }
        }

        private void Retro(Transform props)
        {
            var monitor = props.Find("f2_retro_terminal");
            if (!monitor) return;
            // Replace the baked "waiting for host" footer, leaving the localized agenda intact.
            var strip = Node(monitor, "Session status", new Vector3(0, .173f, .0225f), 180);
            Plate(strip, Vector3.zero, .562f, .056f, .001f, _ink);
            for (int i = 0; i < _agenda.Length; i++)
                _agenda[i] = Node(strip, "State", Vector3.forward * .0035f).gameObject;
            for (int i = 0; i < 3; i++)
                Letter(_agenda[i].transform, 0, .514f, .05f, Stop.None,
                    $"Кадровые узлы   {i}/3", $"HR systems   {i}/3", $"人事系统   {i}/3");
            Letter(_agenda[3].transform, 0, .514f, .05f, Stop.Retro, "Начать ретро", "Start retro", "开始复盘会");
            Letter(_agenda[4].transform, 0, .514f, .05f, Stop.None, "Идёт созвон", "In a call", "会议进行中");
            Letter(_agenda[5].transform, 0, .514f, .05f, Stop.None, "Созвон окончен", "Call ended", "会议已结束");
            Letter(_agenda[6].transform, 0, .514f, .05f, Stop.Retro, "Собери повестку", "Set agenda", "安排议程");
            if (RetroNotes.Enabled && props.Find("F2_RetroPrompt")) BuildRail(props);
        }

        // The GLB's +Z faces the customer. The inset lettering faces -Z.
        public static readonly Vector3 BadgeOffset = new(.498f, -.269f, .365f);
        public static readonly Vector3 BadgeSize = new(1.028f, .219f, .035f);

        private void Build(Transform props)
        {
            _latin = Typeface(RuntimeModelLoader.LoadFontOrBuiltin("01_Unbounded.ttf"));
            _shell = Finish(new Color32(32, 54, 43, 255), true);
            _trim = Finish(new Color32(194, 154, 95, 255), true);
            _ink = Finish(new Color32(18, 46, 37, 255), false);
            var ivory = Finish(Ivory, false);
            var board = Pendant("Intake junction", new Vector3(0, 3.09f, 11.6f), 180, 4.22f, .51f, 4.40f);
            for (int face = 0; face < 2; face++)
            {
                var side = Face(board, face, .079f);
                int dir = face == 0 ? 1 : -1;
                Arrow(side, dir, ivory, 1.80f);
                Arrow(side, -dir, ivory, 1.80f);
                Plate(side, Vector3.zero, .012f, .306f, .004f, _trim);
                Letter(side, .843f * dir, 1.40f, .316f, Stop.Reception, "АЛИСА", "ALICE", "爱丽丝");
                Letter(side, -.843f * dir, 1.40f, .316f, Stop.Kitchen, "КУХНЯ", "KITCHEN", "茶水间");
            }

            if (!props) return;
            StudioFitout.Install(props);
            Personnel(props);
            Witness();
            Retro(props);
            var tray = props.Find("f2_intake_tray");
            if (!tray) return;
            var lip = Node(tray, "Tray legend", new Vector3(0,.078f,.200f), 180f);
            Letter(lip, 0, .352f, .074f, Stop.Tray, "ЖАБЫЧИ  $1", "BUG-FROGS  $1", "漏洞蛙  $1");
            // Mounted directly to the flat mineral front, not to the curved end cap.
            // The station owns a matching physical trigger, fitted in the editor.
            var badge = Node(tray, "Onboarding", BadgeOffset, 180f);
            Plate(badge, Vector3.zero, 1.028f, .219f, .024f, _trim);
            Plate(badge, Vector3.back*.012f, 1.012f, .203f, .006f, _ink);
            var front = Face(badge, 0, .016f);
            Letter(front, -.045f, .597f, .14f, Stop.Tray, "ОНБОРДИНГ", "ONBOARDING", "入职办理");
            var point = Node(front, "Tray above", new Vector3(-.413f, 0, -.002f));
            point.localScale = Vector3.one * .262f;
            point.localRotation = Quaternion.Euler(0, 0, 90);
            Arrow(point, 1, RouteInk(Stop.Tray, Ivory), -.016f);

            // The pay prompt sits low over the counter. Clip the progress
            // readout to the far lip so it stays legible during payment.
            var dial = Node(tray, "Intake register", new Vector3(0, .190f, -.182f), 180f);
            dial.localRotation *= Quaternion.Euler(14, 0, 0);
            Plate(dial, Vector3.zero, .257f, .145f, .025f, _trim);
            Plate(dial, Vector3.back * .009f, .244f, .132f, .013f, _ink);
            for (int i = 0; i < _intake.Length; ++i)
            {
                var value = Node(dial, "Tally", Vector3.back * .0155f);
                _intake[i] = value.gameObject;
                Letter(value, 0, .213f, .115f, Stop.None, i + "/3");
            }
        }
    }
}
