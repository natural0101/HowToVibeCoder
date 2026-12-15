using UnityEngine;

namespace HowToVibeCoder.Floor2
{
    // Floor2_HR uses one level collider under the wood, rugs and tile.
    // These are the top surfaces, not offsets for the path or capsule.
    internal static class OfficeFinish
    {
        internal static float At(Vector3 point)
        {
            float x = point.x, z = point.z;
            if (x >= 14 && x <= 24 && z >= 9.5f && z <= 18) return .024f;
            if (x >= -12 && x <= -4 && z >= -14 && z <= -6) return .028f;
            if ((x >= 4.85f && x <= 9.35f && z >= 2.15f && z <= 7.35f) ||
                (x >= 6.2f && x <= 10.8f && z >= 11.6f && z <= 16)) return .023f;
            if (x >= 4.6f && x <= 9.2f && z >= -8.3f && z <= -.7f) return .022f;
            if (x >= -19.2f && x <= -12 && z >= -4.35f && z <= -1.15f) return .008f;
            if (z >= -10 && z <= 18)
            {
                float lane = Mathf.Abs(x);
                if (Mathf.Abs(lane - 3.26f) <= .0125f) return .0185f;
                if (lane <= 3.30f) return .016f;
                if (lane <= 3.38f) return .0175f;
            }
            if ((x >= -24 && x <= -4 && z >= 4 && z <= 18) ||
                (x >= 4 && x <= 24 && z >= 2 && z <= 18) ||
                (x >= -24 && x <= -4 && z >= -14 && z <= -6) ||
                (x >= -24 && x <= -8 && z >= -24 && z <= -14) ||
                (x >= 8 && x <= 24 && z >= -24 && z <= -10) ||
                x * x + (z + 15) * (z + 15) <= 6.1f * 6.1f) return .015f;
            return 0f;
        }
    }
}
