using HowToVibeCoder.Core;
using HowToVibeCoder.Entities;
using HowToVibeCoder.Player;
using UnityEngine;
using static HowToVibeCoder.Core.LocalizationDB;
using Stop = HowToVibeCoder.Core.GameStateManager.ObjectiveStop;

namespace HowToVibeCoder.Narrative
{
    // One map for the dispatch and its hand-off. A pinned ticket, the
    // displayed objective and the real E target must never compete.
    internal sealed class FirstShiftWalk
    {
        private readonly PlayerFPSController _player;
        private readonly InteractableStation _board, _tracker, _beacon, _panel, _westRack;
        private readonly DispatchWalk _office;
        private readonly System.Collections.Generic.List<InteractableStation> _desks = new();
        private InteractableStation _seat;
        private VibeCoderNPC _hire;

        internal FirstShiftWalk(PlayerFPSController player, DispatchWalk office)
        {
            _player = player;
            _office = office;
            foreach (var s in Object.FindObjectsByType<InteractableStation>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            {
                if (!s || s.gameObject.scene != player.gameObject.scene) continue;
                switch (s.Kind)
                {
                    case StationKind.BugTerminal: _tracker = s; break;
                    case StationKind.ContractBoard: _board = s; break;
                    case StationKind.MacBookBaitDesk: _beacon = s; break;
                    case StationKind.NorthElevatorPanel: _panel = s; break;
                    case StationKind.GalleyWorkstation: _desks.Add(s); break;
                    case StationKind.ServerRack when s.transform.position is { x: > -13f and < -11f, z: > .5f and < 2f }:
                        _westRack = s;
                        break;
                }
            }
        }

        // Keep the destination stable around the partitions. Hand off
        // immediately if another free desk is already under the E prompt.
        private bool GuideSeat(bool choice, out Vector3 point, out string label)
        {
            point = default;
            label = "";
            var game = GameStateManager.Instance;
            if (game.CarriedCoder is not VibeCoderNPC hire || !game.WestUnlocked || HireRelay.Guest(game) ||
                !choice && (game.ActiveContractIndex != 0 || game.SeatedCodersCount >= 2)) return false;
            if (_player.CurrentInteractable is InteractableStation desk &&
                desk.Kind == StationKind.GalleyWorkstation && desk.CanInteract()) return false;
            if (_hire != hire || !_seat || !_seat.CanInteract())
            {
                _hire = hire;
                _seat = null;
                var here = _player.transform.position;
                float nearest = float.PositiveInfinity;
                foreach (var candidate in _desks)
                {
                    if (!candidate || !candidate.CanInteract()) continue;
                    float distance = (candidate.SeatPosition - here).sqrMagnitude;
                    if (distance >= nearest) continue;
                    nearest = distance;
                    _seat = candidate;
                }
                if (!_seat) return false;
            }
            // The interaction ray must hit the desk AND the carrier must
            // be within 2.2 m of the chair, not the monitor across the aisle.
            var chair = _seat.SeatPosition;
            var aim = _seat.transform.position + Vector3.up * .83f;
            return _office.OpenPath(choice).Sight(_seat, aim, new(chair.x, chair.z),
                T("СТОЛ MVP", "MVP DESK", "MVP 工位"), out point, out label, out _, 3.06f, 1.8f);
        }

        internal bool HiringFork(out Vector3 hr, out Vector3 seat)
        {
            seat = default;
            if (!Sight(Stop.Reception, out hr, out _) || !GuideSeat(true, out seat, out _)) return false;
            if (hr.y != DeskWalk.LaneHeight || seat.y != DeskWalk.LaneHeight) return true;
            // Both choices can start in a common lane but turn at
            // different distances. Keep the nearer real turn, not a midpoint.
            var a = hr - _player.transform.position;
            var b = seat - _player.transform.position;
            float cross = a.x * b.z - a.z * b.x;
            float dot = a.x * b.x + a.z * b.z;
            if (dot > 0f && cross * cross < .0012f * dot * dot)
            {
                if (a.sqrMagnitude < b.sqrMagnitude) seat = hr;
                else hr = seat;
            }
            return true;
        }

        internal bool Sight(Stop next, out Vector3 point, out string label)
        {
            point = default;
            label = "";
            if (_player.IsDowned || _player.CarriedPartner || GameSaveSystem.IsLoadPending ||
                GameSaveSystem.DetachedGuest || CampaignLiftTransition.IsActive) return false;
            if (next == Stop.Seat) return GuideSeat(false, out point, out label);

            // Stand in front of the counter. The sign above the tracker also
            // catches E, but the marker belongs on its actual screen.
            IInteractable target;
            Vector3 aim;
            Vector2 foot;
            float radius = 1.26f;
            switch (next)
            {
                case Stop.Reception:
                    var hr = VeronikaBoothController.Instance;
                    if (!hr) return false;
                    target = hr;
                    aim = new(0, 1.46f, 14.11f);
                    foot = new(0, 11.74f);
                    label = T("ВЕРОНИКА", "VERONIKA", "维罗妮卡");
                    break;
                case Stop.DeskFrog:
                    var frogs = BugFrogManager.Instance;
                    if (!frogs || !frogs.HasDeskFrog) return false;
                    target = frogs.DeskFrog;
                    aim = frogs.DeskFrog.transform.position + Vector3.up * .22f;
                    foot = new(aim.x, 11.88f);
                    label = T("ЖАБЫЧ", "FROG", "漏洞蛙");
                    break;
                case Stop.Tracker:
                    if (!_tracker) return false;
                    target = _tracker;
                    aim = new(-4.78f, 1.15f, 13.23f);
                    foot = new(-4.78f, 11.27f);
                    label = T("БАГ-ТРЕКЕР", "TRACKER", "漏洞追踪器");
                    break;
                case Stop.WestRack:
                    if (!_westRack) return false;
                    target = _westRack;
                    // Above the copier lid, on the face visible from its tray.
                    aim = new(-12.2f, 1.47f, 1.82f);
                    foot = new(-11.55f, 3.75f);
                    label = T("СЕРВЕР P1", "P1 RACK", "P1 机柜");
                    break;
                case Stop.Jobs:
                    if (!_board) return false;
                    target = _board;
                    aim = new(-3.16f, 1.38f, 14.3f);
                    foot = new(-3.16f, 11.86f);
                    label = T("ЗАКАЗЫ", "JOBS", "任务");
                    break;
                case Stop.Beacon:
                    if (!_beacon || GameStateManager.Instance.FreeWifiBaitActive) return false;
                    target = _beacon;
                    aim = new(-12.4f, 1.048f, 7.7f);
                    foot = new(-12.4f, 5.96f);
                    radius = float.PositiveInfinity;
                    label = T("МАЯЧОК", "BEACON", "信标");
                    break;
                case Stop.Panel:
                    if (!_panel) return false;
                    target = _panel;
                    aim = new(-1.82f, 1.38f, -8.93f);
                    foot = new(-1.82f, -10.82f);
                    label = T("ЩИТОК", "PANEL", "控制箱");
                    break;
                default:
                    return false;
            }
            if (!target.CanInteract() || ReferenceEquals(target, _player.CurrentInteractable)) return false;
            return _office.OpenPath().Sight(target, aim, foot, label, out point, out label, out _, 3.06f, radius);
        }
    }
}
