using HowToVibeCoder.Core;
using HowToVibeCoder.Entities;
using HowToVibeCoder.EnvironmentFX;
using HowToVibeCoder.Player;
using UnityEngine;
using static HowToVibeCoder.Core.LocalizationDB;
using Leg = HowToVibeCoder.Narrative.TicketSeventeen.Leg;

namespace HowToVibeCoder.Narrative
{
    // A detour can begin anywhere: the board, the other wing, even the back
    // of the filing cabinet. Follow the open corridors, never the PIN answer.
    internal sealed class DispatchWalk
    {
        private readonly PlayerFPSController _player;
        private readonly FloorOneShiftNote _locker;
        private readonly QuarantineGateController[] _gates;
        private DeskWalk _route, _other;
        private int _open = -1;

        internal DispatchWalk(PlayerFPSController player)
        {
            _player = player;
            _locker = FloorOneShiftNote.Station(true);
            _gates = Object.FindObjectsByType<QuarantineGateController>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        }

        internal bool Matches(PlayerFPSController player) =>
            _player == player && _locker == FloorOneShiftNote.Station(true);

        private static bool Mobile(Transform t) =>
            t.GetComponentInParent<VibeCoderNPC>() || t.GetComponentInParent<ElevatorBossController>() ||
            t.GetComponentInParent<Rigidbody>() || DestructibleOfficeProp.IsLooseDebris(t.gameObject);

        private void Map()
        {
            // Unlocking a zone and actually clearing its door are different
            // frames, particularly when loading a saved shift.
            int open = 0;
            for (int i = 0; i < _gates.Length; ++i)
                if (_gates[i] && _gates[i].gameObject.scene == _player.gameObject.scene && _gates[i].IsOpen)
                    open |= 1 << i;
            if (open == _open) return;
            _open = open;
            _other = null;
            _route = new DeskWalk(_player, Mobile, largeOffice: true);
            // The sloped stair collider touches Y=0 but is not a bridge.
            _route.Avoid(new Vector3(-6.8f, 0, .6f), new Vector3(-3.2f, 0, 4.8f));
        }

        internal DeskWalk OpenPath(bool second = false)
        {
            Map();
            if (!second) return _route;
            return _other ??= new DeskWalk(_route);
        }

        internal bool Sight(Leg step, out Vector3 point, out string label)
        {
            point = default;
            label = "";
            if (step is Leg.Idle or Leg.Paid || LobbyDirectory.DispatchMoving(step)) return false;
            bool filing = step is Leg.Sheet or Leg.Unlocked;
            var target = FloorOneShiftNote.Station(filing);
            if (!target || ReferenceEquals(target, _player.CurrentInteractable) && target.CanInteract()) return false;
            var aim = LobbyDirectory.DispatchAim(step);
            if (aim.y <= 0f) return false;
            Map();

            // The arrival discs are wholly on the working side of each
            // appliance. Testing CanInteract from a hypothetical standing
            // point would instead test the player's actual side of the door.
            var origin = target.transform.position;
            var stand = filing ? new Vector2(origin.x, origin.z - 1.36f)
                : new Vector2(origin.x, origin.z + 1.56f);
            string part = step switch
            {
                Leg.Sheet => T("ШКАФ 17", "LOCKER 17", "17 号柜"),
                Leg.Unlocked => T("КЛЮЧ", "STAMP KEY", "印章钥匙"),
                Leg.CarryBoth => T("ГНЕЗДО 17", "SLOT 17", "17 号槽口"),
                Leg.Docked => T("ЛОТОК", "TRAY", "纸盘"),
                Leg.Printed => T("АКТ", "REPORT", "核对单"),
                _ => T("КСЕРОКС 17", "COPIER 17", "复印机 17")
            };
            string station = filing ? T("ШКАФ 17", "LOCKER 17", "17 号柜")
                : T("КСЕРОКС 17", "COPIER 17", "复印机 17");
            if (!_route.Sight(target, aim, stand, station, out point, out label, out bool inReach,
                2.12f, .84f)) return false;
            if (inReach) label = part;
            return true;
        }
    }
}
