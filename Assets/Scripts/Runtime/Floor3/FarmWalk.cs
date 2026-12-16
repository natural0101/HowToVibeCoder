using HowToVibeCoder.Narrative;
using HowToVibeCoder.Player;
using UnityEngine;
using static HowToVibeCoder.Core.LocalizationDB;
using Stop = HowToVibeCoder.Floor3.Floor3Wayfinding.Stop;
using Kind = HowToVibeCoder.Floor3.Floor3StationKind;

namespace HowToVibeCoder.Floor3
{
    internal sealed class FarmWalk
    {
        private readonly PlayerFPSController _player;
        private readonly DeskWalk _route;
        private readonly Floor3Station[] _stations;
        private readonly BatchControl[] _controls = new BatchControl[4];
        private Floor3Station _station;
        private Stop _stop;

        internal FarmWalk(PlayerFPSController player)
        {
            _player = player;
            _stations = Object.FindObjectsByType<Floor3Station>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            foreach (var key in Object.FindObjectsByType<BatchControl>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (key && key.gameObject.scene == player.gameObject.scene && (uint)key.Index < _controls.Length)
                    _controls[key.Index] = key;
            _route = new DeskWalk(player, Mobile);
            // Don't lead a player through live wires or have them open a
            // valve while standing on its own exhaust, even before the puff.
            foreach (var h in Object.FindObjectsByType<Floor3Hazard>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (!h || h.gameObject.scene != player.gameObject.scene || !h.Area || !h.Area.enabled) continue;
                var area = h.Area.bounds;
                _route.Avoid(area.min, area.max);
            }
        }

        private static bool Mobile(Transform t) => t.GetComponentInParent<MinerLeviathanBoss>();

        internal static (Kind kind, int id, Vector3 aim, Vector2 foot, string label) Destination(Stop stop) => stop switch
        {
            Stop.Exchange => (Kind.Briefing, 0, new(-8, 1.43f, 15.75f), new(-6.5f, 17), T("КРИСТИНА", "KRISTINA", "克里斯蒂娜")),
            Stop.A => (Kind.GpuFuse, 0, new(-17, .92f, 9.18f), new(-17, 10.5f), T("ШКАФ A", "CABINET A", "A 柜")),
            Stop.B => (Kind.GpuFuse, 2, new(-18, .92f, -6.82f), new(-18, -5.5f), T("ШКАФ B", "CABINET B", "B 柜")),
            Stop.C => (Kind.GpuFuse, 1, new(13, .92f, 3.88f), new(13, 5.25f), T("ШКАФ C", "CABINET C", "C 柜")),
            Stop.Power => (Kind.PowerPanel, 0, new(5, 1.04f, 7.49f), new(5, 6), T("ПИТАНИЕ", "POWER", "配电")),
            Stop.ValveII => (Kind.CryoValve, 1, new(5, .92f, -11.88f), new(3, -12.50f), T("КЛАПАН II", "VALVE II", "阀门 II")),
            Stop.ValveIII => (Kind.CryoValve, 2, new(0, .92f, -19.88f), new(2, -20.5f), T("КЛАПАН III", "VALVE III", "阀门 III")),
            Stop.ValveI => (Kind.CryoValve, 0, new(-5, .92f, -11.88f), new(-3, -12.5f), T("КЛАПАН I", "VALVE I", "阀门 I")),
            Stop.Quotes => (Kind.ExchangeFeed, 0, new(-8, 1.26f, 13.42f), new(-8, 11.5f), T("КОТИРОВКИ", "QUOTES", "行情")),
            Stop.Start => (Kind.BossStart, 0, new(0, 1.32f, -6.44f), new(0, -5), T("ПУСК", "START", "启动")),
            _ => default
        };

        // Approach from the face, not the identical sign above the rear of
        // the cabinet. Once a player is looking at the dials, leave them clear.
        private bool Panel(NightBatch batch, out Vector3 point, out string label)
        {
            point = default;
            label = "";
            // After the third fuse, point a returning player at CHECK (3),
            // never a dial. E must not change the PIN they just entered.
            // Same target for every guess: no hint about whether it is right.
            int socket = batch.Seated;
            if (_player.CurrentInteractable is BatchControl focused && focused && focused.CanInteract() &&
                (batch.Ready || focused.Index == socket)) return false;
            var key = _controls[socket];
            if (!key || !key.CanInteract()) return false;
            var aim = key.transform.position;
            if (!batch.Ready) aim.y = .905f;
            aim.z = 7.49f;
            label = batch.Ready ? T("ПИН", "PIN", "密码") : socket switch
            {
                0 => T("ГНЕЗДО A", "SLOT A", "槽口 A"),
                1 => T("ГНЕЗДО B", "SLOT B", "槽口 B"),
                _ => T("ГНЕЗДО C", "SLOT C", "槽口 C")
            };
            // The centre of the approach lane projects over column B. Never
            // label that point A/C: only name a socket after its own ray hits.
            if (!_route.Sight(key, aim, new(5, 6.32f), Destination(Stop.Power).label,
                out point, out var way, out bool inReach, 2.23f, .79f)) return false;
            if (!inReach) label = way;
            if (inReach && batch.Ready)
            {
                var view = _player.PlayerCamera.WorldToViewportPoint(point);
                if (view.z > 0 && view.x > .23f && view.x < .77f && view.y > .14f && view.y < .86f) return false;
            }
            return true;
        }

        internal bool Sight(Floor3Director floor, out Vector3 point, out string label)
        {
            point = default;
            label = "";
            var stop = Floor3Wayfinding.NextStop(floor);
            if (stop == Stop.None) return false;
            if (stop == Stop.Power && !floor.LegacyPanel) return Panel(floor.Batch, out point, out label);
            var target = Destination(stop);
            if (stop != _stop)
            {
                _stop = stop;
                _station = null;
                foreach (var s in _stations)
                {
                    if (!s || s.gameObject.scene != _player.gameObject.scene || s.Kind != target.kind) continue;
                    if ((s.Kind == Kind.GpuFuse || s.Kind == Kind.CryoValve) && s.Index != target.id) continue;
                    _station = s;
                    break;
                }
            }
            if (!_station || !_station.CanInteract()) return false;
            if (stop == Stop.Power)
                return _route.Sight(_station, target.aim, target.foot, target.label, out point, out label, out _,
                    2.23f, .79f);
            // Keep the entire player inside the room before the gate closes.
            return _route.Sight(_station, target.aim, target.foot, target.label, out point, out label, out _,
                stop == Stop.Start ? 1.62f : 3.14f,
                target.kind == Kind.GpuFuse ? 1.18f : float.PositiveInfinity);
        }
    }
}
