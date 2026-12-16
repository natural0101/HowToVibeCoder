using HowToVibeCoder.Coop;
using HowToVibeCoder.Core;
using HowToVibeCoder.Entities;
using HowToVibeCoder.Player;
using UnityEngine;
using static HowToVibeCoder.Core.LocalizationDB;

namespace HowToVibeCoder.Narrative
{
    // One live interaction target, including people and pocketable objects.
    // The marker is advisory. E is always the player's own ray, never a remote use.
    internal sealed class DeskWalk
    {
        internal const float LaneHeight = 1.16f;
        private readonly PlayerFPSController _player;
        private readonly OfficeWalk _map;
        private readonly float _radius;
        private readonly float _sweep;
        private readonly System.Func<Transform, bool> _moving;
        private readonly RaycastHit[] _hits = new RaycastHit[12];
        private IInteractable _target;
        private Vector3 _aim, _mapped;
        private bool _canWalk;
        private bool _hasStrips;
        private float _retry;
        private float _reach;
        private Vector2 _approach;
        private float _arrivalSquared;
        private readonly System.Func<Vector2, bool> _stand;

        private readonly System.Func<Vector2, bool> _rejoin;

        private sealed class Crossing
        {
            public Collider Body;
            public Vector2 Centre, Next;
            public float Radius, Size;
        }

        private readonly System.Collections.Generic.List<Crossing> _traffic;
        private float _observeAt;

        internal DeskWalk(PlayerFPSController player, System.Func<Transform, bool> moving, bool largeOffice = false,
            bool followTraffic = false)
        {
            _player = player;
            _radius = player.GetComponent<CharacterController>().radius;
            _sweep = largeOffice ? _radius : _radius + .02f;
            _moving = moving;
            _stand = CanSee;
            _rejoin = CanStep;
            if (followTraffic) _traffic = new System.Collections.Generic.List<Crossing>();
            _map = new OfficeWalk(_radius, largeOffice, followTraffic);
            var box = largeOffice ? new Vector3(39f, 1f, 39f) : new Vector3(27f, 1f, 25f);
            foreach (var c in Physics.OverlapBox(Vector3.up * .86f, box,
                Quaternion.identity, ~0, QueryTriggerInteraction.Ignore))
            {
                if (c.gameObject.scene != player.gameObject.scene || c is CharacterController) continue;
                if (Mobile(c.transform))
                {
                    if (_traffic != null && _moving(c.transform)) _traffic.Add(new Crossing { Body = c });
                    continue;
                }
                var b = c.bounds;
                _map.Add(b.min, b.max);
            }
        }

        // Used only by the two destinations on F1, with no foot traffic
        // layer. Sight lines, arrival radii and retry times are not shared.
        internal DeskWalk(DeskWalk office)
        {
            _player = office._player;
            _radius = office._radius;
            _sweep = office._sweep;
            _moving = office._moving;
            _stand = CanSee;
            _rejoin = CanStep;
            _map = new OfficeWalk(office._map);
            _hasStrips = office._hasStrips;
        }

        private bool Mobile(Transform t) =>
            t.IsChildOf(_player.transform) || t.GetComponentInParent<BugFrogNPC>() ||
            t.GetComponentInParent<RemotePartnerAvatar>() || _moving(t);

        // Do not chase every footstep with a new flood. Only near traffic
        // reaching a different lane matters, including a colleague who has
        // stopped for coffee and no longer moves at all.
        private bool RefreshTraffic(Vector2 here)
        {
            if (_traffic == null || Time.unscaledTime < _observeAt) return false;
            _observeAt = Time.unscaledTime + .22f;
            bool changed = false;
            foreach (var actor in _traffic)
            {
                actor.Size = 0f;
                if (actor.Body && actor.Body.enabled)
                {
                    var box = actor.Body.bounds;
                    var size = box.max - box.min;
                    var at = (box.min + box.max) * .5f;
                    actor.Next = new(at.x, at.z);
                    if (size.y > 0)
                        actor.Size = _radius + .09f + .5f * System.Math.Max(size.x, size.z);
                }
                // Keep the last known footprint while detouring away. If it
                // vanished at the sensing radius we'd immediately turn back.
                bool near = (actor.Next - here).sqrMagnitude < 36f || (actor.Centre - here).sqrMagnitude < 36f;
                changed |= System.Math.Abs(actor.Size - actor.Radius) > .02f ||
                    near && actor.Size > 0 && (actor.Next - actor.Centre).sqrMagnitude > .04f;
            }
            if (!changed) return false;
            foreach (var actor in _traffic) _map.Footprint(actor.Centre, actor.Radius, false);
            foreach (var actor in _traffic)
            {
                actor.Centre = actor.Next;
                actor.Radius = actor.Size;
                _map.Footprint(actor.Centre, actor.Radius, true);
            }
            return true;
        }

        // A trigger can be hazardous even when it does not block the camera.
        // Keep a quarter metre for a normal walking step past the warning strip.
        internal void Avoid(Vector3 low, Vector3 high)
        {
            _hasStrips = true;
            _map.Gate((low.x + high.x) * .5f, (low.z + high.z) * .5f,
                (high.x - low.x) * .5f + .25f, (high.z - low.z) * .5f + .25f, true);
        }

        private bool CanSee(Vector2 foot) =>
            Focus(new Vector3(foot.x, _player.StandEyeY, foot.y), out _);

        private bool Focus(Vector3 eye, out Vector3 point)
        {
            if ((new Vector2(eye.x, eye.z) - _approach).sqrMagnitude > _arrivalSquared)
            {
                point = default;
                return false;
            }
            for (int i = 0; i < 3; ++i)
            {
                point = _aim;
                if (i == 1) point.y += .10f;
                if (i == 2) point.y -= .09f;
                var delta = point - eye;
                if (delta.sqrMagnitude > _reach * _reach) continue;
                if (_player.TryInteractionHit(new Ray(eye, delta), out var hit) &&
                    ReferenceEquals(hit.collider.GetComponentInParent<IInteractable>(), _target)) return true;
            }
            point = default;
            return false;
        }

        // A short recovery starts at the real capsule, not inside a desk
        // overlapped by the safety margin of the normal long sweep.
        private bool CanStep(Vector2 p) =>
            Clear(_player.transform.position, new Vector3(p.x, 0, p.y), _radius);

        private bool Clear(Vector3 here, Vector3 point, float radius)
        {
            here.y = point.y = .05f;
            Vector3 delta = point - here;
            if (delta.sqrMagnitude < .003f) return false;
            int n = Physics.CapsuleCastNonAlloc(here + Vector3.up * (radius + .025f),
                here + Vector3.up * (_player.StandHeight - radius), radius, delta.normalized, _hits,
                delta.magnitude, ~0, QueryTriggerInteraction.Ignore);
            if (n == _hits.Length) return false;
            for (int i = 0; i < n; ++i)
            {
                var other = _hits[i].collider.transform;
                if (!Mobile(other)) return false;
                if (_traffic != null && _hits[i].distance < 3f && _moving(other)) return false;
            }
            return true;
        }

        internal bool Sight(IInteractable target, Vector3 aim, Vector2 approach, string title,
            out Vector3 point, out string label, out bool inReach, float reach = 3.14f,
            float arrivalRadius = float.PositiveInfinity)
        {
            point = default;
            label = title;
            inReach = false;
            var here = _player.transform.position;
            if (here.y < -.35f || here.y > .55f) return false;
            if (_hasStrips && _map.ExitStrip(new(here.x, here.z), out var edge))
            {
                var safe = new Vector3(edge.x, LaneHeight, edge.y);
                if (Clear(here, safe, _sweep))
                {
                    point = safe;
                    label = T("В СТОРОНУ", "STEP CLEAR", "避开");
                    return true;
                }
            }
            bool aimed = ReferenceEquals(target, _player.CurrentInteractable);
            if (aimed && reach >= 3f && float.IsPositiveInfinity(arrivalRadius)) return false;
            float arrivalSquared = arrivalRadius * arrivalRadius;
            bool changed = !ReferenceEquals(target, _target) || reach != _reach || arrivalSquared != _arrivalSquared;
            _target = target;
            _approach = approach;
            _arrivalSquared = arrivalSquared;
            _aim = aim;
            _reach = reach;
            if (changed) { _canWalk = false; _retry = 0f; }
            if (Focus(_player.PlayerCamera.transform.position, out point))
            {
                inReach = true;
                return !aimed;
            }
            Vector2 start = new(here.x, here.z);
            if (RefreshTraffic(start)) { _canWalk = false; _retry = 0f; }
            if (Time.unscaledTime >= _retry && (!_canWalk || (_mapped - _aim).sqrMagnitude > .45f))
            {
                _canWalk = _map.Aim(approach, _stand);
                _mapped = _aim;
                _retry = Time.unscaledTime + (_canWalk ? .48f : .8f);
            }
            if (!_canWalk) return false;
            if (_map.Next(start, out var bend, out bool last))
            {
                point = new Vector3(bend.x, LaneHeight, bend.y);
                if (!last) label = T("ПРОХОД", "AISLE", "过道");
                if (Clear(here, point, _sweep)) return true;
            }
            if (_map.Rejoin(start, _rejoin, out bend))
            {
                point = new Vector3(bend.x, LaneHeight, bend.y);
                label = T("ПРОХОД", "AISLE", "过道");
                return true;
            }
            // A moving target may have left the end of the lane.
            _canWalk = false;
            return false;
        }
    }
}
