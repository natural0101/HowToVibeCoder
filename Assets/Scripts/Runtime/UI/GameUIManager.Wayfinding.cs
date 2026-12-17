using System.Collections.Generic;
using HowToVibeCoder.Core;
using UnityEngine;

namespace HowToVibeCoder.UI
{
    public sealed partial class GameUIManager
    {
        private readonly Vector3[] _signCorners = new Vector3[4];
        private readonly List<Rect> _signs = new(64);
        private readonly List<Vector2> _blocked = new(16);

        // Keep a correction, not the marker itself: aiming and walking must
        // still move the pointer with the target on the very next frame.
        private struct Lane
        {
            public int frame;
            public float correction;
            public bool lateral;
        }

        private Lane _singleLane, _leftLane, _rightLane;

        // Only called when the player has a bearing. Project once per group of
        // markers into the same centred, expanded canvas used by PathSignY.
        private void ReadSigns(Camera camera, Rect field)
        {
            _signs.Clear();
            if (ReceptionPortrait(camera, field, out var face))
                _signs.Add(new Rect(face.x - face.z, face.y - face.z, 2 * face.z, 2 * face.z));
            foreach (var label in SignPlates.Active)
            {
                if (!label || !label.isActiveAndEnabled) continue;
                var plate = label.rectTransform;
                // Protect both sides of projecting signs, including the blank back of a plaque.
                plate.GetWorldCorners(_signCorners);
                Vector2 lo = Vector2.positiveInfinity, hi = Vector2.negativeInfinity;
                for (int i = 0; i < 4; ++i)
                {
                    Vector3 p = camera.WorldToViewportPoint(_signCorners[i]);
                    if (p.z < camera.nearClipPlane) { hi = Vector2.negativeInfinity; break; }
                    _signCorners[i] = p;
                    lo = Vector2.Min(lo, p);
                    hi = Vector2.Max(hi, p);
                }
                if (lo.x > 1 || hi.x < 0 || lo.y > 1 || hi.y < 0) continue;
                // Clip extreme foreshortening. A corner far beyond the side of
                // the screen cannot block a whole lane when a sign first enters.
                if (lo.x < -.125f || hi.x > 1.125f)
                {
                    lo.y = float.PositiveInfinity;
                    hi.y = float.NegativeInfinity;
                    for (int i = 0; i < 4; ++i)
                    {
                        Vector3 a = _signCorners[i], b = _signCorners[(i + 1) % 4];
                        if (a.x > b.x) (a, b) = (b, a);
                        if (b.x < -.125f || a.x > 1.125f) continue;
                        float left = a.x < -.125f ? Mathf.Lerp(a.y, b.y, (-.125f - a.x) / (b.x - a.x)) : a.y;
                        float right = b.x > 1.125f ? Mathf.Lerp(a.y, b.y, (1.125f - a.x) / (b.x - a.x)) : b.y;
                        lo.y = Mathf.Min(lo.y, Mathf.Min(left, right));
                        hi.y = Mathf.Max(hi.y, Mathf.Max(left, right));
                    }
                }
                lo = Vector2.Scale(lo - Vector2.one * .5f, field.size);
                hi = Vector2.Scale(hi - Vector2.one * .5f, field.size);
                // Receipts at the far end of another room are not legible signs.
                if (hi.y - lo.y < 5f || hi.x - lo.x < 7f) continue;
                _signs.Add(Rect.MinMaxRect(lo.x, lo.y, hi.x, hi.y));
            }
        }

        // Move only in the marker's own column. Travel points, azimuth and
        // distance remain physical. Include the arrowhead and the sign surround.
        private Vector2 ClearBearing(ref Lane lane, Vector2 pin, RectTransform marker, bool lateral, Vector2? adjacent = null)
        {
            _blocked.Clear();
            var previous = marker.anchoredPosition;
            bool following = marker.gameObject.activeInHierarchy && Mathf.Abs(pin.x - previous.x) < 180f &&
                lane.frame == Time.frameCount - 1;
            // The outer pointers have no vertical bearing. Reserve an upper
            // lane for them, away from eye-level signs and dialogue.
            if (lateral && !adjacent.HasValue) pin.y = 182f;
            float width = marker.rect.width * .5f + (lateral ? 45f : 20f);
            float below = lateral ? 53f : 78f;
            foreach (var sign in _signs)
            {
                float gap = Mathf.Max(sign.xMin - pin.x, pin.x - sign.xMax) - width;
                if (gap >= 100f) continue;
                var band = new Vector2(sign.yMin - 53f, sign.yMax + below);
                // Ease in before contact, including while yawing along a wall.
                if (gap > 0f)
                {
                    if (pin.y <= band.x || pin.y >= band.y) continue;
                    band = Vector2.Lerp(band, new Vector2(pin.y, pin.y), gap * .01f);
                }
                _blocked.Add(band);
            }
            if (Mathf.Abs(pin.x) < width)
                _blocked.Add(new Vector2(-36f, 64f));
            if (adjacent.HasValue && Mathf.Abs(adjacent.Value.x - pin.x) < 190f)
                _blocked.Add(new Vector2(adjacent.Value.y - 84, adjacent.Value.y + 84));

            // Jump to the end of the intersecting interval, not through every
            // lane. Overlapping boards can form one continuous obstruction.
            float Clear(float y, bool up)
            {
                for (int i = 0; i < _blocked.Count; ++i)
                {
                    Vector2 span = _blocked[i];
                    if (y <= span.x || y >= span.y) continue;
                    y = up ? span.y : span.x;
                    i = -1;
                }
                return y;
            }

            const float top = 295f, bottom = -238f;
            float drift = following ? Mathf.MoveTowards(lane.lateral == lateral ? lane.correction : previous.y - pin.y,
                0, 540f * Time.unscaledDeltaTime) : 0f;
            float preferred = Mathf.Clamp(pin.y + drift, bottom, top);
            float above = Clear(preferred, true), under = Clear(preferred, false);
            float bias = lateral ? 32f : 142f;
            bool higher = above <= top && (under < bottom || above - preferred <= preferred - under + bias);
            float result = higher ? above : under;
            if (result < bottom || result > top)
                result = Mathf.Clamp(above - top < bottom - under ? above : under, bottom, top);
            lane = new Lane { frame = Time.frameCount, lateral = lateral, correction = result - pin.y };
            return new Vector2(pin.x, result);
        }
    }
}
