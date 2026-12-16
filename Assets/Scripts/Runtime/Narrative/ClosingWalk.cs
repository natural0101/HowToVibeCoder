using HowToVibeCoder.Core;
using HowToVibeCoder.Floor2;
using HowToVibeCoder.Floor3;
using HowToVibeCoder.Floor4;
using HowToVibeCoder.Player;
using UnityEngine;
using static HowToVibeCoder.Core.LocalizationDB;

namespace HowToVibeCoder.Narrative
{
    // A report isn't a collectible. The two desks are alternatives, not
    // sequential objectives. Navigation never requests a quote or presses E.
    internal sealed class ClosingWalk
    {
        internal readonly PlayerFPSController Player;
        internal readonly int Floor;
        private readonly IInteractable _first, _second, _exit;
        private readonly DeskWalk _main;
        private DeskWalk _other;

        internal ClosingWalk(PlayerFPSController player, int floor)
        {
            Player = player;
            Floor = floor;
            if (floor == 2)
            {
                foreach (var s in Stations<Floor2InteractableStation>())
                {
                    if (!Here(s)) continue;
                    if (s.Kind == Floor2StationKind.VerdictContain) _first = s;
                    if (s.Kind == Floor2StationKind.VerdictRelease) _second = s;
                    if (s.Kind == Floor2StationKind.Exit) _exit = s;
                }
            }
            else if (floor == 3)
            {
                foreach (var s in Stations<Floor3Station>())
                {
                    if (!Here(s)) continue;
                    if (s.Kind == Floor3StationKind.SettlementFixed) _first = s;
                    if (s.Kind == Floor3StationKind.SettlementMarket) _second = s;
                    if (s.Kind == Floor3StationKind.Exit) _exit = s;
                }
            }
            else
            {
                foreach (var s in Stations<Floor4Station>())
                {
                    if (!Here(s)) continue;
                    if (s.Kind == Floor4StationKind.VerdictSeal) _first = s;
                    if (s.Kind == Floor4StationKind.VerdictPublish) _second = s;
                    if (s.Kind == Floor4StationKind.Exit) _exit = s;
                }
            }
            _main = Path();
        }

        private bool Here(Component c) => c && c.gameObject.scene == Player.gameObject.scene;
        private static TStation[] Stations<TStation>() where TStation : Component =>
            Object.FindObjectsByType<TStation>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);

        private bool Mobile(Transform t) => Floor switch
        {
            2 => t.GetComponentInParent<Floor2Employee>() || t.GetComponentInParent<Floor2RobotVacuum>() ||
                 t.GetComponentInParent<HRDirectorBoss>(),
            3 => t.GetComponentInParent<MinerLeviathanBoss>(),
            _ => t.GetComponentInParent<NDAWardenBoss>()
        };

        // Take a fresh map after the arena reopens. In particular, a straight
        // line to the lift from the start console crosses the third exhaust.
        private DeskWalk Path()
        {
            var path = new DeskWalk(Player, Mobile, followTraffic: Floor == 2);
            if (Floor == 3)
                foreach (var h in Stations<Floor3Hazard>())
                {
                    if (!Here(h) || !h.Area || !h.Area.enabled || h.Kind != Floor3HazardKind.CryoMist) continue;
                    var box = h.Area.bounds;
                    path.Avoid(box.min, box.max);
                }
            return path;
        }

        internal static (string first, string second) Captions(int floor) => floor switch
        {
            2 => (T("ОТМЕНА", "CANCEL", "取消会议"), T("ЗАПИСЬ", "RECORD", "保存录音")),
            3 => (T("ФИКС", "FIXED", "固定金额"), T("ПО КУРСУ", "MARKET", "市价")),
            _ => (T("ОПЕЧАТАТЬ", "SEAL", "封存"), T("АУДИТ", "AUDIT", "审计"))
        };

        internal static string Both => T("К АКТАМ", "REPORTS", "报告台");

        internal bool ToDesk(bool second, out Vector3 point)
        {
            point = default;
            if (_first == null || _second == null ||
                ReferenceEquals(Player.CurrentInteractable, _first) || ReferenceEquals(Player.CurrentInteractable, _second))
                return false;
            // Width of the authored pair at the pitch, farm and archive.
            float halfSpan = Floor switch { 2 => 2f, 3 => 3f, _ => 4f };
            float x = second ? halfSpan : -halfSpan;
            var target = second ? _second : _first;
            var approach = new Vector2(x, Floor == 2 ? -17.75f : -20.5f);
            var pin = Floor == 2 ? new Vector3(x, .8093f, -19.8f) : new Vector3(x, 1.1884f, -21.85f);
            var path = second ? _other ??= Path() : _main;
            return path.Sight(target, pin, approach, Both, out point, out _, out _);
        }

        internal bool Leave(out Vector3 point, out string label)
        {
            _other = null;
            point = default;
            label = Floor == 4 ? T("ВЫХОД", "EXIT", "出口") : T("ЛИФТ", "LIFT", "电梯");
            return _exit != null && _main.Sight(_exit, new(0, 1.43f, -21.89f), new(0, -21), label,
                out point, out label, out _);
        }
    }
}
