using UnityEngine;

namespace HowToVibeCoder.Entities
{
    internal sealed partial class StairHall
    {
        // The idle trolley has a conventional camera-relative follow offset.
        // On the return flight that offset points into the opposite stair void.
        // Pose its artwork against the actual nosings while on the flights.
        // This is a visual constraint, never a path for input, AI or cargo.
        internal sealed class CarriageRig
        {
            private const float Bend = 4.24f, Second = Bend + Right - Left;
            private const float Apron = Second + Bend - DoorZ;
            private const float Start = -1.12f, End = Apron + 2.16f;
            private float cursor;
            private bool onFlight, descending, posed;
            private Vector3 previous;
            private Quaternion orientation;

            public void Reset() => posed = onFlight = false;

            public Pose Fit(Vector3 rider, Vector3 anchor, Quaternion yaw, float dt)
            {
                bool lower = rider.y < Base + .33f;
                bool approaching = lower && Mathf.Abs(rider.x - Left) < .89f && rider.z > .06f;
                bool stair = rider.x > -6.79f && rider.x < DoorX + .16f && rider.z < 4.79f && rider.z > .60f &&
                    (rider.y < -.24f || rider.x > -4.95f);
                bool leaving = rider.x > DoorX && rider.x < -1f && Mathf.Abs(rider.z - DoorZ) < .92f && rider.y > -.27f;
                bool track = approaching || stair || leaving;
                if (track && !onFlight)
                {
                    descending = leaving || rider.y > -.47f;
                    cursor = descending ? End : Start;
                }

                Vector3 target = anchor;
                Quaternion face = yaw;
                if (track || onFlight)
                {
                    float station;
                    if (rider.z > Mid) station = Bend + Mathf.Clamp(rider.x - Left, 0, Right - Left);
                    else if (rider.x < -5f) station = rider.z;
                    else if (rider.z > Last && rider.x < DoorX) station = Second + (Bend - rider.z);
                    else station = Apron + rider.x - Right;
                    float wanted = track ? station + (descending ? 1.75f : -1.75f) : lower ? Start : End;
                    wanted = Mathf.Clamp(wanted, Start, End);
                    if (!posed || (previous - rider).sqrMagnitude > 81f) cursor = wanted;
                    else cursor = Mathf.MoveTowards(cursor, wanted, 7.3f * dt);
                    onFlight = track || cursor != wanted;
                    if (onFlight)
                    {
                        Vector3 rear = Foot(cursor - .30f), front = Foot(cursor + .30f);
                        target = (front + rear) * .5f;
                        Vector3 direction = front - rear;
                        // Follow the tread fronts, not the invisible collider.
                        // A track tips up on its rear roller before the first
                        // step and rocks over the last brass nosing.
                        if (cursor < Mid + .19f)
                        {
                            target.y = Track(cursor, First, Mid, Base, Turn, 11, out float pitch);
                            direction = new Vector3(0, pitch, 1);
                        }
                        else if (cursor > Second && cursor < Apron - .31f)
                        {
                            target.y = Track(cursor - Second, Bend - Mid, Bend - Last, Turn, 0, 7, out float pitch);
                            direction.y = 0;
                            direction = direction.normalized + Vector3.up * pitch;
                        }
                        face = Quaternion.LookRotation(descending ? -direction : direction);
                    }
                }
                if (!onFlight)
                {
                    if (lower)
                    {
                        // Give the glazed shopfront, badge reader and the
                        // inside corner of the core their real depth.
                        target.x = Mathf.Clamp(target.x, -9.32f, 1.26f);
                        if (target.x < -8.51f && target.z < -2.72f && target.z > -4.02f)
                            target.z = -2.72f;
                        if (target.x > -7.52f && target.x < -2.36f) target.z = Mathf.Min(target.z, -.42f);
                        else if (target.x < -7.52f) target.z = Mathf.Min(target.z, 1f);
                        target.z = Mathf.Clamp(target.z, -4.61f, 4.61f);
                        target.y = Base;
                    }
                    else if (rider.y > -.25f && rider.x > DoorX && rider.z < 5f && rider.z > .49f &&
                        target.x < 4.6f && target.x > -5.75f)
                    {
                        target.x = Mathf.Max(target.x, DoorX + .87f);
                        target.z = Mathf.Max(target.z, 1.47f);
                        target.y = 0;
                    }
                    else
                    {
                        Reset();
                        return new Pose(anchor, yaw);
                    }
                }
                if (!posed || (previous - target).sqrMagnitude > 64f)
                {
                    previous = target;
                    orientation = face;
                }
                else
                {
                    previous = Vector3.MoveTowards(previous, target, 8.3f * dt);
                    // Pitch at the track contact is exact. Damp steering
                    // only on the two level turns to keep the belt planted.
                    orientation = onFlight && Mathf.Abs((face * Vector3.forward).y) > .001f
                        ? face : Quaternion.Slerp(orientation, face, 1f - Mathf.Exp(-18f * dt));
                }
                posed = true;
                return new Pose(previous, orientation);
            }

            private static float Track(float s, float first, float last, float bottom, float top,
                int goings, out float slope)
            {
                const float rise = .19f;
                s += .005f; // bullnose overhang
                float full = rise * goings / (last - first);
                float lift = Mathf.InverseLerp(Mathf.Max(0, first - .63f), first, s);
                float tip = Mathf.SmoothStep(1, 0, Mathf.InverseLerp(last - .175f, last + .175f, s));
                float a = Mathf.Atan(full) * lift * tip;
                slope = Mathf.Tan(a);
                float roller = bottom + .30f * Mathf.Sin(a) + .075f * (1 - Mathf.Cos(a));
                if (s < first - .38f) return roller;
                float support = s < first ? bottom + rise + slope * (s - first) : top + slope * (s - last);
                return Mathf.Max(roller, support);
            }

            // Distance along the developed centre line, including level turns.
            private static Vector3 Foot(float s)
            {
                if (s < Bend)
                {
                    float t = Mathf.InverseLerp(First - (Mid - First) / 11f, Mid, s);
                    return new Vector3(Left, Mathf.Lerp(Base, Turn, t), s);
                }
                if (s < Second) return new Vector3(Left + s - Bend, Turn, Bend);
                if (s < Apron)
                {
                    float z = Bend + Second - s;
                    float t = Mathf.InverseLerp(Mid + (Mid - Last) / 7f, Last, z);
                    return new Vector3(Right, Mathf.Lerp(Turn, 0, t), z);
                }
                return new Vector3(Right + s - Apron, 0, DoorZ);
            }
        }
    }
}
