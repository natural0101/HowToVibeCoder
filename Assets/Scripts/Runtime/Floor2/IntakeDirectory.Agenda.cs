using UnityEngine;

namespace HowToVibeCoder.Floor2
{
    public sealed partial class IntakeDirectory
    {
        private Transform _rail;
        private readonly RetroMagnet[] _pieces = new RetroMagnet[3];
        private readonly GameObject[] _nextSlot = new GameObject[3];
        private readonly GameObject[] _timeTabs = new GameObject[7];
        private static readonly int[] StartMinutes = { 0, 3, 5, 7, 8, 10, 12 };
        private int _railKey = -1;
        private static float Column(int index) => (index - 1) * .301f;

        // The printed tent card still owns a separate interaction. This frame stands
        // behind it, to the visitor's left; the original screen stays on the right.
        private void BuildRail(Transform props)
        {
            _rail = Node(props, "Retro agenda", new Vector3(.482f, 1.451f, -11.258f), 180f);
            var basePlate = Node(_rail, "Foot", new Vector3(0, -.420f, 0));
            Plate(basePlate, Vector3.zero, .78f, .022f, .214f, _trim);
            foreach (int side in new[] { -1, 1 })
                Plate(basePlate, new(side * .31f, .112f, .01f), .052f, .226f, .042f, _shell);
            var panel = Node(_rail, "Schedule", Vector3.zero);
            panel.localRotation = Quaternion.Euler(9f, 0, 0);
            Plate(panel, Vector3.zero, .956f, .476f, .045f, _shell);
            Plate(panel, Vector3.back * .022f, .945f, .46f, .008f, _trim);
            Plate(panel, Vector3.back * .026f, .932f, .448f, .008f, _ink);
            var blue = Finish(new Color32(23, 55, 62, 255), false);
            var recess = Finish(new Color32(8, 21, 28, 255), false);
            var rim = Finish(Amber, false);
            var soft = Finish(new Color32(92, 113, 103, 255), true);
            var enamel = new[] {
                Finish(new Color32(29, 100, 79, 255), false),
                Finish(new Color32(142, 60, 33, 255), false),
                Finish(new Color32(51, 74, 129, 255), false)
            };
            for (int i = 0; i < 3; ++i)
            {
                float x = Column(i);
                var edge = Plate(panel, new(x, .064f, -.032f), .291f, .162f, .006f, rim);
                _nextSlot[i] = edge.gameObject;
                var groove = Plate(panel, new(x, .064f, -.036f), .281f, .151f, .006f, recess);
                Letter(groove, 0, .20f, .073f, Stop.None, "0" + (i + 1));
                Plate(panel, new(x, -.115f, -.033f), .279f, .15f, .006f, blue);
                Plate(panel, new(x, -.115f, -.038f), .084f, .009f, .004f, soft);
                var piece = Node(panel, "Topic " + i, Vector3.zero);
                _pieces[i] = piece.gameObject.AddComponent<RetroMagnet>();
                _pieces[i].Topic = i;
                Plate(piece, Vector3.zero, .269f, .138f, .024f, _trim);
                Plate(piece, Vector3.back * .012f, .261f, .131f, .006f, enamel[i]);
                var heading = Node(piece, "Matter", new(0, .023f, -.016f));
                if (i == 0) Letter(heading, 0, .244f, .057f, Stop.None, "ЖАБЫЧИ", "FROGS", "漏洞蛙");
                if (i == 1) Letter(heading, 0, .244f, .057f, Stop.None, "АРХИВ", "FILES", "档案");
                if (i == 2) Letter(heading, 0, .244f, .057f, Stop.None, "СОБЕС", "INTERVIEW", "面试");
                int minutes = RetroPlan.Duration(i);
                Letter(Node(piece, "Time", new(0, -.032f, -.016f)), 0, .215f, .045f, Stop.None,
                    minutes + " МИН", minutes + " MIN", minutes + " 分钟");
            }
            for (int i = 0; i < StartMinutes.Length; ++i)
            {
                int slot = i == 0 ? 0 : i < 4 ? 1 : 2;
                var tab = Node(panel, "Start", new(Column(slot), .181f, -.033f));
                Letter(tab, 0, .235f, .057f, Stop.None, RetroNotes.Clock(StartMinutes[i]));
                _timeTabs[i] = tab.gameObject;
            }
            _floor.HasAgendaBoard = true;
        }

        private void ShowRail(bool local)
        {
            if (_rail.gameObject.activeSelf != local) _rail.gameObject.SetActive(local);
            if (!local) { _railKey = -1; return; }
            var plan = _floor.Agenda;
            int mask = _floor.CompletedNodes & 7;
            int key = plan.Code * 8 + mask;
            if (_railKey == key) return;
            for (int i = 0; i < 3; ++i)
            {
                int slot = plan.Slot(i);
                var at = new Vector3(Column(slot < 0 ? i : slot), slot < 0 ? -.115f : .064f, -.056f);
                _pieces[i].Place((mask & (1 << i)) != 0, slot, at, _railKey >= 0);
                _nextSlot[i].SetActive(mask == 7 && plan.Count == i);
            }
            for (int i = 0; i < _timeTabs.Length; ++i)
            {
                int slot = i == 0 ? 0 : i < 4 ? 1 : 2;
                _timeTabs[i].SetActive(plan.Count >= slot && plan.Start(slot) == StartMinutes[i]);
            }
            _railKey = key;
        }
    }
}
