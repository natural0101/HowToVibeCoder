using HowToVibeCoder.Coop;
using HowToVibeCoder.Core;
using HowToVibeCoder.Entities;
using HowToVibeCoder.Narrative;
using HowToVibeCoder.Player;
using UnityEngine;
using static HowToVibeCoder.Core.LocalizationDB;
using Stop = HowToVibeCoder.Floor4.SecurityDirectory.Stop;

namespace HowToVibeCoder.Floor4
{
    internal sealed class CaseWalk
    {
        private readonly OfficeWalk _map;
        private readonly PlayerFPSController _player;
        private readonly Transform _root;
        private readonly float _radius;
        private readonly Floor4Station[] _stations;
        private readonly RaycastHit[] _hits = new RaycastHit[12];
        private Floor4Station _station, _other;
        private Stop _stop;
        private int _mask = -1;
        private bool _canWalk;
        private float _retry;

        internal CaseWalk(PlayerFPSController player)
        {
            _player = player;
            _root = player.transform;
            _radius = player.GetComponent<CharacterController>().radius;
            _stations = Object.FindObjectsByType<Floor4Station>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            _map = new OfficeWalk(_radius);
            foreach (var c in Physics.OverlapBox(Vector3.up * .86f, new Vector3(27f, 1f, 25f),
                Quaternion.identity, ~0, QueryTriggerInteraction.Ignore))
            {
                if (c.gameObject.scene != player.gameObject.scene || c is CharacterController ||
                    c.transform.IsChildOf(_root) || c.GetComponentInParent<BugFrogNPC>() ||
                    c.GetComponentInParent<RemotePartnerAvatar>()) continue;
                var b = c.bounds;
                _map.Add(b.min, b.max);
            }
        }

        // Trigger positions are offset from the CAD furniture. The preferred
        // endpoints are standing spots, not a path and not a substitute for E.
        internal static (Floor4StationKind kind, int index, Vector2 approach, string label) Destination(Stop stop)
            => stop switch
            {
                Stop.Reception => (Floor4StationKind.Briefing, 0, new(-11.5f, 15.75f), T("ВИКТОРИЯ", "VIKTORIA", "维多利亚")),
                Stop.Key1 => (Floor4StationKind.BiometricKey, 0, new(-11.25f, 10), T("КЛЮЧ 1", "KEY 1", "密钥 1")),
                Stop.Key2 => (Floor4StationKind.BiometricKey, 1, new(13.75f, -.75f), T("КЛЮЧ 2", "KEY 2", "密钥 2")),
                Stop.Log1 => (Floor4StationKind.AuditTerminal, 0, new(-22.75f, -3.25f), T("ЛИСТ 1", "SHEET 1", "记录单 1")),
                Stop.Log2 => (Floor4StationKind.AuditTerminal, 1, new(21.25f, 8), T("ЛИСТ 2", "SHEET 2", "记录单 2")),
                Stop.Log3 => (Floor4StationKind.AuditTerminal, 2, new(15.25f, -2), T("ЛИСТ 3", "SHEET 3", "记录单 3")),
                Stop.Compare => (Floor4StationKind.LeakIntake, 0, new(-13, 14.5f), T("ДВЕ ВЕРСИИ", "FINDINGS", "两种结论")),
                Stop.Polygraph => (Floor4StationKind.Polygraph, 0, new(-15, -5.5f), T("ПОЛИГРАФ", "POLYGRAPH", "测谎仪")),
                Stop.Node1 => (Floor4StationKind.LaserNode, 0, new(-3, 10), T("УЗЕЛ 1", "NODE 1", "节点 1")),
                Stop.Node2 => (Floor4StationKind.LaserNode, 1, new(3, 10), T("УЗЕЛ 2", "NODE 2", "节点 2")),
                Stop.Node3 => (Floor4StationKind.LaserNode, 2, new(-2.75f, -5), T("УЗЕЛ 3", "NODE 3", "节点 3")),
                Stop.Archive => (Floor4StationKind.BossStart, 0, new(0, -4), T("АРХИВ", "ARCHIVE", "档案室")),
                _ => default
            };

        private Floor4Station Find(Floor4StationKind kind, int index)
        {
            foreach (var s in _stations)
            {
                if (!s || s.gameObject.scene != _player.gameObject.scene || s.Kind != kind) continue;
                if (kind is Floor4StationKind.AuditTerminal or Floor4StationKind.BiometricKey or Floor4StationKind.LaserNode
                    && s.Index != index) continue;
                return s;
            }
            return null;
        }

        private bool Focus(Vector3 eye, Floor4Station station, out Vector3 target)
        {
            var centre = station.transform.position;
            centre.y = station.Kind == Floor4StationKind.Briefing ? 1.48f : 1.12f;
            for (int i = 0; i < 3; ++i)
            {
                target = centre;
                if (i == 1) target.y = 1.48f;
                if (i == 2) target.y = .82f;
                var ray = new Ray(eye, target - eye);
                if ((target - eye).sqrMagnitude <= 2.8f * 2.8f && _player.TryInteractionHit(ray, out var hit) &&
                    hit.collider.GetComponentInParent<Floor4Station>() == station) return true;
            }
            target = default;
            return false;
        }

        private bool CanSee(Vector2 foot)
        {
            var eye = new Vector3(foot.x, _player.StandEyeY, foot.y);
            return Focus(eye, _station, out _) && (!_other || Focus(eye, _other, out _));
        }

        private bool Reachable(Vector3 here, Vector3 point)
        {
            // Validate the actual next segment. Ignore the walker's own capsule,
            // not desks or glass. Ground contact is also built into the map.
            here.y = .05f;
            point.y = .05f;
            var delta = point - here;
            if (delta.sqrMagnitude < .003f) return false;
            float radius = _radius + .02f;
            var a = here + Vector3.up * (radius + .025f);
            var b = here + Vector3.up * (_player.StandHeight - radius);
            int count = Physics.CapsuleCastNonAlloc(a, b, radius, delta.normalized, _hits, delta.magnitude,
                ~0, QueryTriggerInteraction.Ignore);
            if (count == _hits.Length) return false;
            for (int i = 0; i < count; ++i)
            {
                Transform obstruction = _hits[i].collider.transform;
                if (obstruction.IsChildOf(_root) || obstruction.GetComponentInParent<BugFrogNPC>() ||
                    obstruction.GetComponentInParent<RemotePartnerAvatar>()) continue;
                return false;
            }
            return true;
        }

        // A single centre arrow at the desk looked like a third answer.
        // Mark both lecterns at equal weight when both can be used.
        internal bool ChoicePins(out Vector3 keys, out Vector3 pass)
        {
            keys = pass = default;
            if (!_other) return false;
            var eye = _player.PlayerCamera.transform.position;
            if (!Focus(eye, _station, out _) || !Focus(eye, _other, out _)) return false;
            keys = _station.transform.position + Vector3.up * 1.32f;
            pass = _other.transform.position + Vector3.up * 1.32f;
            return true;
        }

        internal bool Sight(Stop next, int mask, out Vector3 point, out string label)
        {
            var here = _root.position;
            point = default;
            label = "";
            if (next == Stop.None || here.y < -.35f || here.y > .55f) return false;
            var goal = Destination(next);
            if (_stop != next || _mask != mask || (!_canWalk && Time.unscaledTime >= _retry))
            {
                _stop = next;
                _mask = mask;
                _station = Find(goal.kind, goal.index);
                _other = next == Stop.Compare ? Find(Floor4StationKind.EvidenceReplay, 0) : null;
                _map.Gate(-7, 10, .45f, 2, (mask & 1) == 0);
                _map.Gate(7, 10, .45f, 2, (mask & 2) == 0);
                _map.Gate(0, -8, 6.9f, .45f, (mask & 4) == 0);
                _canWalk = _station && (next != Stop.Compare || _other) && _map.Aim(goal.approach, CanSee);
                _retry = Time.unscaledTime + 1.5f;
            }
            if (!_station || !_station.CanInteract() || ReferenceEquals(_station, _player.CurrentInteractable) ||
                (_other && ReferenceEquals(_other, _player.CurrentInteractable))) return false;

            var eye = _player.PlayerCamera.transform.position;
            if (Focus(eye, _station, out var aim) && (!_other || Focus(eye, _other, out _)))
            {
                point = aim;
                if (_other) point = new Vector3(-13, 1.2f, 12.7f);
                label = goal.label;
                return true;
            }
            if (!_canWalk || !_map.Next(new Vector2(here.x, here.z), out var bend, out bool last)) return false;
            point = new Vector3(bend.x, 1.16f, bend.y);
            label = last ? goal.label : T("ПРОХОД", "AISLE", "过道");
            return Reachable(here, point);
        }
    }
}
