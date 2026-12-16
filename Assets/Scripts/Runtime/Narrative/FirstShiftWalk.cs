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
                    case StationKind.ServerRack when s.transform.position is { x: > -13f and < -11f, z: > .5f and < 2f }:
                        _westRack = s;
                        break;
                }
            }
        }

        internal bool Sight(Stop next, out Vector3 point, out string label)
        {
            point = default;
            label = "";
            if (_player.IsDowned || _player.CarriedPartner || GameSaveSystem.IsLoadPending ||
                GameSaveSystem.DetachedGuest || CampaignLiftTransition.IsActive) return false;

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
