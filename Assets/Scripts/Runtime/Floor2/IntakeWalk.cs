using HowToVibeCoder.Core;
using HowToVibeCoder.Entities;
using HowToVibeCoder.Narrative;
using HowToVibeCoder.Player;
using UnityEngine;
using static HowToVibeCoder.Core.LocalizationDB;
using Stop = HowToVibeCoder.Floor2.IntakeDirectory.Stop;
using Kind = HowToVibeCoder.Floor2.Floor2StationKind;

namespace HowToVibeCoder.Floor2
{
    internal sealed class IntakeWalk
    {
        private readonly PlayerFPSController _player;
        private readonly DeskWalk _route;
        private readonly Floor2InteractableStation[] _stations;
        private readonly RetroMagnet[] _magnets;
        private BugFrogNPC _frog;
        private Collider _frogBody;
        private float _lostAt = -1;
        private Stop _stop;
        private Floor2InteractableStation _station;

        internal IntakeWalk(PlayerFPSController player)
        {
            _player = player;
            _stations = Object.FindObjectsByType<Floor2InteractableStation>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            _magnets = Object.FindObjectsByType<RetroMagnet>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            _route = new DeskWalk(player, Mobile, followTraffic: true);
        }

        private static bool Mobile(Transform t) =>
            t.GetComponentInParent<Floor2Employee>() || t.GetComponentInParent<Floor2RobotVacuum>();

        // The small archival triggers and the interview monitor are not at their
        // stations' root positions. Final aim is confirmed against the real collider.
        internal static (Kind kind, Vector3 aim, Vector2 foot, string label) Destination(Stop stop) => stop switch
        {
            Stop.Reception => (Kind.Briefing, new(-12.15f, 1.48f, 10), new(-10, 10), T("АЛИСА", "ALICE", "爱丽丝")),
            Stop.Tray => (Kind.Intake, new(-11.72f, 1.23f, 11.16f), new(-10, 11.25f), T("ЛОТОК", "TRAY", "托盘")),
            Stop.Kitchen => (Kind.Microwave, new(17, 1.23f, 11.02f), new(14.75f, 10), T("КУХНЯ", "KITCHEN", "茶水间")),
            Stop.Match => (Kind.Foosball, new(13, .99f, 6), new(12.25f, 4), T("ФУТБОЛ", "FOOSBALL", "桌上足球")),
            Stop.Blanket => (Kind.Blanket, new(19.65f, .97f, 2.46f), new(17.25f, 3.5f), T("ПЛЕД", "BLANKET", "毯子")),
            Stop.Archive => (Kind.Archive, new(-13.20f, 1.25f, -3.70f), new(-13.25f, -2), T("АРХИВ", "FILES", "档案室")),
            Stop.Light => (Kind.RingLight, new(10.65f, 1.40f, -5.85f), new(12.5f, -3.75f), T("ЛАМПА", "LIGHT", "环形灯")),
            Stop.Interview => (Kind.Interview, new(14.14f, 1.34f, -4.09f), new(13, -3.25f), T("ЭКРАН", "KIOSK", "终端")),
            Stop.Retro => (Kind.BossStart, new(-.48f, 1.33f, -11.32f), new(-.25f, -10.25f), T("РЕТРО", "RETRO", "复盘会")),
            _ => default
        };

        private Floor2InteractableStation Find(Kind kind)
        {
            foreach (var s in _stations)
            {
                if (!s || s.Kind != kind || s.gameObject.scene != _player.gameObject.scene) continue;
                if (kind == Kind.RingLight && s.StationId != "interview_light") continue;
                return s;
            }
            return null;
        }

        private bool Frog(Floor2Director d, out Vector3 point, out string label)
        {
            point = default;
            label = T("ЖАБЫЧ", "FROG", "漏洞蛙");
            if (_player.CurrentInteractable is BugFrogNPC) return false;
            if (!_frog || !_frogBody || !_frog.CanInteract() || !_frog.isActiveAndEnabled ||
                (_lostAt >= 0 && Time.unscaledTime - _lostAt > 1.2f))
            {
                var old = _frog;
                _frog = null;
                _lostAt = -1;
                float best = float.MaxValue;
                var list = d.OfficeFrogs;
                for (int i = 0; i < list.Count; i++)
                {
                    var f = list[i];
                    if (!f || !f.isActiveAndEnabled || !f.CanInteract()) continue;
                    float dist = (f.transform.position - _player.transform.position).sqrMagnitude;
                    if (f == old) dist += 10000;
                    if (dist >= best) continue;
                    var body = f.GetComponent<Collider>();
                    if (!body || !body.enabled) continue;
                    _frog = f;
                    _frogBody = body;
                    best = dist;
                }
            }
            if (!_frog) return false;
            var at = _frogBody.bounds.center;
            bool shown = _route.Sight(_frog, at, new(at.x, at.z), label, out point, out label, out _);
            if (shown) _lostAt = -1;
            else if (_lostAt < 0) _lostAt = Time.unscaledTime;
            return shown;
        }

        private bool Board(out Vector3 point, out string label)
        {
            point = default;
            label = T("МАГНИТЫ", "MAGNETS", "磁贴");
            // CanInteract tests the live camera's 2.5 m range. It cannot be used to
            // locate a distant piece, or the route disappears at the third hand-in.
            if (_player.CurrentInteractable is RetroMagnet) return false;
            RetroMagnet piece = null;
            foreach (var candidate in _magnets)
                if (candidate && candidate.isActiveAndEnabled && candidate.gameObject.scene == _player.gameObject.scene)
                { piece = candidate; break; }
            if (!piece) return false;
            if (!_route.Sight(piece, piece.transform.position, new(.50f, -10.25f), label,
                out point, out label, out bool inReach, 1.34f)) return false;
            if (inReach)
            {
                // Point to the board, never to the answer or across the notes.
                point = new(.482f, 1.52f, -11.19f);
                var view = _player.PlayerCamera.WorldToViewportPoint(point);
                if (view.z > 0 && view.x > .23f && view.x < .77f && view.y > .18f && view.y < .82f) return false;
            }
            return true;
        }

        internal bool Sight(Floor2Director d, out Vector3 point, out string label)
        {
            point = default;
            label = "";
            var stop = d.Wayfinding;
            if (stop != _stop)
            {
                _frog = null;
                _stop = stop;
                _station = Find(Destination(stop).kind);
            }
            if (stop == Stop.None) return false;
            if (stop == Stop.Frog) return Frog(d, out point, out label);
            if (stop == Stop.Sign)
            {
                var actor = d.CurrentContact;
                if (!actor) return false;
                Vector3 aim = actor.transform.position + Vector3.up * 1.39f;
                label = actor.CanSign ? T("ПОДПИСЬ", "SIGN", "签名") : T("ОФОРМИТЬ", "FILE", "办理");
                return _route.Sight(actor, aim, new(aim.x, aim.z), label, out point, out label, out _);
            }
            if (stop == Stop.Retro && d.NeedsAgenda) return d.BoardSettled && Board(out point, out label);
            if (!_station || !_station.CanInteract()) return false;
            var target = Destination(stop);
            // The console is visible through the open gate. Finish the approach
            // inside the room, well past the threshold at z = -9.2.
            return _route.Sight(_station, target.aim, target.foot, target.label, out point, out label, out _,
                stop == Stop.Retro ? 1.40f : 3.14f);
        }
    }
}
