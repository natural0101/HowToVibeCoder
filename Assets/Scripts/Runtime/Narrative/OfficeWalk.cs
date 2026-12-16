using System;
using UnityEngine;

namespace HowToVibeCoder.Narrative
{
    // One standing floor, in metres. Rasterize the actual support and furniture
    // once. Flood backwards only on an objective change, not as the player walks.
    // The map never moves the player, changes physics, or authorizes an action.
    internal sealed class OfficeWalk
    {
        private readonly int Scale, Side, Centre;
        private readonly float Step, Offset;
        private const byte Ground = 1, Furniture = 2, Barrier = 4, Occupied = 8, Solid = 16;
        private const int Reserves = Ground | Barrier | Occupied | Solid;
        private readonly float _body;
        private bool _extended;
        private readonly byte[] _floor;
        private readonly int[] _towards, _queue;
        private readonly float _clearance;
        private int _goal = -1;
        private Vector2 _lineStart, _pin;
        private bool _pointing;

        public OfficeWalk(float radius, bool largeOffice = false, bool footTraffic = false)
        {
            // F1 has two narrow aisles: beside the copier and behind the
            // counter. The centre of a 20 cm tile fits in each of them.
            // Around a colleague at the matcha counter, a 25 cm grid closes
            // the diagonal exit and suggests a 40 metre detour instead.
            Scale = largeOffice ? 5 : footTraffic ? 6 : 4;
            Step = 1f / Scale;
            _body = largeOffice ? radius + .018f : 0f;
            _clearance = radius + (largeOffice ? Step * .5f + .022f : footTraffic ? .12f : .18f);
            Centre = (largeOffice ? 39 : 28) * Scale;
            Offset = largeOffice ? .5f : 0f;
            Side = 2 * Centre + (largeOffice ? 0 : 1);
            _floor = new byte[Side * Side];
            _towards = new int[_floor.Length];
            _queue = new int[_floor.Length];
        }

        // Two independent goals on the same static office. A flood is
        // synchronous; only the finished directions persist between calls.
        internal OfficeWalk(OfficeWalk layout)
        {
            Scale = layout.Scale;
            Side = layout.Side;
            Centre = layout.Centre;
            Step = layout.Step;
            Offset = layout.Offset;
            _body = layout._body;
            _clearance = layout._clearance;
            _floor = layout._floor;
            _queue = layout._queue;
            _towards = new int[_floor.Length];
        }

        private int Cell(float v) => Centre + (int)Math.Round(v * Scale - Offset);
        private Vector2 Point(int id) => new((id % Side - Centre + Offset) * Step, (id / Side - Centre + Offset) * Step);
        private int At(Vector2 v)
        {
            int x = Cell(v.x), z = Cell(v.y);
            return (uint)x < Side && (uint)z < Side ? z * Side + x : -1;
        }

        public void Add(Vector3 low, Vector3 high)
        {
            if (low.y >= 1.87f || high.y < -.10f) return;
            bool surface = high.y <= .13f;
            float m = surface ? 0f : _clearance;
            Paint(low.x - m, low.z - m, high.x + m, high.z + m, surface ? Ground : Furniture);
            if (surface || _body == 0f) return;
            // Only F1 needs an escape lane between the bin and the PC or
            // along the landing. Keep the circular capsule corners in a bit
            // of the existing map, not a second, finer map of the whole office.
            int x0 = Math.Max(1, Cell(low.x - _body)), x1 = Math.Min(Side - 2, Cell(high.x + _body));
            int z0 = Math.Max(1, Cell(low.z - _body)), z1 = Math.Min(Side - 2, Cell(high.z + _body));
            for (int z = z0; z <= z1; ++z)
            for (int x = x0; x <= x1; ++x)
            {
                int id = z * Side + x;
                var p = Point(id);
                float dx = Math.Max(0f, Math.Max(low.x - p.x, p.x - high.x));
                float dz = Math.Max(0f, Math.Max(low.z - p.y, p.y - high.z));
                if (dx * dx + dz * dz <= _body * _body) _floor[id] |= Solid;
            }
        }

        public void Gate(float x, float z, float halfX, float halfZ, bool closed)
        {
            Paint(x - halfX, z - halfZ, x + halfX, z + halfZ, Barrier, !closed);
        }

        // Independent of the baked furniture. All old footprints are removed
        // before any new ones are applied so overlapping people stay solid.
        internal void Footprint(Vector2 centre, float radius, bool add)
        {
            if (radius <= 0f) return;
            int reach = (int)Math.Ceiling(radius * Scale);
            int x = Cell(centre.x), z = Cell(centre.y);
            for (int j = Math.Max(1, z - reach); j <= Math.Min(Side - 2, z + reach); j++)
            for (int i = Math.Max(1, x - reach); i <= Math.Min(Side - 2, x + reach); i++)
            {
                int id = j * Side + i;
                if ((Point(id) - centre).sqrMagnitude > radius * radius) continue;
                _floor[id] = add ? (byte)(_floor[id] | Occupied) : (byte)(_floor[id] & ~Occupied);
            }
        }

        // A save or an intentional detour can begin inside a warning strip.
        // Return the nearest walkable edge, never change the normal clearance
        // around office furniture. The caller verifies the real capsule cast.
        internal bool ExitStrip(Vector2 origin, out Vector2 edge)
        {
            edge = default;
            int id = At(origin);
            if (id < 0 || (_floor[id] & Barrier) == 0) return false;
            float best = 2.45f * 2.45f;
            bool found = false;
            for (int dz = -10; dz <= 10; ++dz)
            for (int dx = -10; dx <= 10; ++dx)
            {
                int next = id + dz * Side + dx;
                if ((uint)next >= _floor.Length || _floor[next] != Ground) continue;
                var cell = Point(next);
                float dist = (cell - origin).sqrMagnitude;
                if (dist >= best) continue;
                best = dist;
                edge = cell;
                found = true;
            }
            return found;
        }

        private void Paint(float left, float bottom, float right, float top, byte ink, bool clear = false)
        {
            // Keep a sealed one-cell border for the flood.
            int x0 = Math.Max(1, Centre + (int)Math.Ceiling(left * Scale - Offset));
            int x1 = Math.Min(Side - 2, Centre + (int)Math.Floor(right * Scale - Offset));
            int z0 = Math.Max(1, Centre + (int)Math.Ceiling(bottom * Scale - Offset));
            int z1 = Math.Min(Side - 2, Centre + (int)Math.Floor(top * Scale - Offset));
            for (int z = z0; z <= z1; ++z)
            for (int x = x0; x <= x1; ++x)
            {
                int k = z * Side + x;
                _floor[k] = clear ? (byte)(_floor[k] & ~ink) : (byte)(_floor[k] | ink);
            }
        }

        // End at a standing position with an actual interaction ray, not at
        // the centre of a solid prop. Prefer the side where its controls are.
        public bool Aim(Vector2 approach, Func<Vector2, bool> sees)
        {
            _goal = -1;
            _pointing = false;
            _extended = false;
            Array.Clear(_towards, 0, _towards.Length);
            int cx = Cell(approach.x), cz = Cell(approach.y);
            for (int r = 0; r <= 10; ++r)
            {
                float best = float.MaxValue;
                for (int dz = -r; dz <= r; ++dz)
                for (int dx = -r; dx <= r; ++dx)
                {
                    if (Math.Abs(dx) != r && Math.Abs(dz) != r) continue;
                    if ((uint)(cx + dx) >= Side || (uint)(cz + dz) >= Side) continue;
                    int id = (cz + dz) * Side + cx + dx;
                    if (_floor[id] != Ground) continue;
                    var point = Point(id);
                    float d = (point - approach).sqrMagnitude;
                    if (d >= best || !sees(point)) continue;
                    best = d;
                    _goal = id;
                }
                if (_goal >= 0) break;
            }
            if (_goal < 0) return false;
            _queue[0] = _towards[_goal] = _goal;
            Flood(1);
            return true;
        }

        private void Flood(int last)
        {
            for (int head = 0; head < last; ++head)
            {
                int id = _queue[head];
                Append(id - 1, id, ref last);
                Append(id + 1, id, ref last);
                Append(id - Side, id, ref last);
                Append(id + Side, id, ref last);
            }
        }

        private void Append(int id, int previous, ref int last)
        {
            if (_towards[id] != 0 || (_extended ? _floor[id] & Reserves : _floor[id]) != Ground) return;
            _towards[id] = _extended ? -previous : previous;
            _queue[last++] = id;
        }

        private bool EscapePocket()
        {
            if (_body == 0f || _extended || _goal < 0) return false;
            _extended = true;
            // Start from all the established paths. No normal lane is
            // replaced with a tighter shortcut, even when it would be shorter.
            int last = 0;
            for (int i = 0; i < _towards.Length; ++i)
                if (_towards[i] != 0) _queue[last++] = i;
            Flood(last);
            return true;
        }

        // A player can stand closer to a desk than our safety margin. Rejoin
        // the closest lane on this side; the caller checks capsule clearance.
        private int Lane(Vector2 from)
        {
            int id = At(from);
            if (id < 0 || _towards[id] != 0) return id;
            float best = .91f * .91f;
            int found = -1;
            for (int z = -4; z <= 4; z++)
            for (int x = -4; x <= 4; x++)
            {
                int near = id + z * Side + x;
                if ((uint)near >= _floor.Length || _towards[near] == 0) continue;
                float d = (Point(near) - from).sqrMagnitude;
                if (d >= best) continue;
                best = d;
                found = near;
            }
            return found;
        }

        // A straight line from the nearest lane can still clip the corner of
        // the rack when the player starts flush against it. Check the first
        // short step itself, not just the straightened part beyond that step.
        public bool Rejoin(Vector2 from, Func<Vector2, bool> clear, out Vector2 bend)
        {
            bend = default;
            int id = At(from);
            if (id < 0 || _goal < 0) return false;
            _pointing = false;
            float best = 2.8f * 2.8f;
            int found = -1;
            for (int r = 0; r <= 14; r++)
            {
                for (int z = -r; z <= r; z++)
                for (int x = -r; x <= r; x++)
                {
                    if (Math.Abs(x) != r && Math.Abs(z) != r) continue;
                    int next = id + z * Side + x;
                    if ((uint)next >= _floor.Length || _towards[next] == 0) continue;
                    var p = Point(next);
                    float d = (p - from).sqrMagnitude;
                    if (d >= best || d < .003f || !Clear(from, p, Ground | Barrier) || !clear(p)) continue;
                    best = d;
                    found = next;
                }
                if (found >= 0) break;
            }
            if (found < 0) return EscapePocket() && Rejoin(from, clear, out bend);
            bend = Point(found);
            return true;
        }

        // Visit every crossed cell, including the short span at a desk corner.
        // Fixed-distance samples used to alternate between missing that corner
        // and reporting it on the next step along the same straight line.
        private bool Clear(Vector2 start, Vector2 end, int mask = Ground | Barrier | Furniture | Occupied)
        {
            int x = Cell(start.x), z = Cell(start.y);
            int tx = Cell(end.x), tz = Cell(end.y);
            int sx = Math.Sign(tx - x), sz = Math.Sign(tz - z);
            float dx = Math.Abs(end.x - start.x), dz = Math.Abs(end.y - start.y);
            float toX = ((x - Centre + Offset + sx * .5f) * Step - start.x) * sx * dz;
            float toZ = ((z - Centre + Offset + sz * .5f) * Step - start.y) * sz * dx;
            while (x != tx || z != tz)
            {
                if (z == tz || (x != tx && toX < toZ)) { x += sx; toX += Step * dz; }
                else { z += sz; toZ += Step * dx; }
                if ((_floor[z * Side + x] & mask) != Ground) return false;
            }
            return true;
        }

        private bool OnApproach(Vector2 here)
        {
            var line = _pin - _lineStart;
            var at = here - _lineStart;
            float along = line.x * at.x + line.y * at.y;
            float side = line.x * at.y - line.y * at.x;
            return along >= 0f && along <= line.sqrMagnitude && side * side < .36f * line.sqrMagnitude;
        }

        public bool Next(Vector2 from, out Vector2 bend, out bool last)
        {
            bend = default;
            last = false;
            if (_goal < 0) return false;
            int node = Lane(from);
            if (node < 0) return false;
            // Keep a turn fixed in the world while approaching it. Otherwise
            // adjacent grid cells can make the sign skate along a wall.
            if (_pointing && (_pin - from).sqrMagnitude > 1f && OnApproach(from) && Clear(from, _pin))
            {
                bend = _pin;
                return true;
            }
            _pointing = false;
            int n = 0;
            // A negative link only exists on the route BACK to a wide lane.
            bool escaping = _towards[node] < 0;
            while (n < _queue.Length)
            {
                _queue[n++] = node;
                if (node == _goal || escaping && _towards[node] > 0) break;
                node = Math.Abs(_towards[node]);
            }
            Vector2 start = _towards[At(from)] == 0 ? Point(_queue[0]) : from;
            for (int i = n - 1; i >= 0; --i)
            {
                int id = _queue[i];
                Vector2 p = Point(id);
                if (!(escaping ? Clear(start, p, Reserves) : Clear(start, p))) continue;
                bend = p;
                last = id == _goal;
                if (!last)
                {
                    _lineStart = from;
                    _pin = bend;
                    _pointing = true;
                }
                return true;
            }
            return false;
        }
    }
}
