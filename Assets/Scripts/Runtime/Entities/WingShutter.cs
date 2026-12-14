using UnityEngine;

namespace HowToVibeCoder.Entities
{
    // Presentation only. The existing security leaf, including its box,
    // remains the sole solid and the master for position and visibility.
    internal sealed class WingShutter : MonoBehaviour
    {
        internal readonly Transform[] Sashes = new Transform[4];
        private float _previous = -1;

        private void OnEnable() => _previous = -1;

        private void LateUpdate()
        {
            float rise = transform.localPosition.y - 1.6f;
            if (rise == _previous) return;
            _previous = rise;
            // Each successive panel is lifted by the one below. Their
            // staggered channels nest the complete stack inside the header.
            float stack = Mathf.Min(rise, 3.232f);
            for (int i = 0; i < Sashes.Length; i++)
            {
                var t = Sashes[i];
                var p = t.localPosition;
                float bottom = Mathf.Max(.8f * i, stack);
                p.y = (bottom - rise - 1.6f) / transform.localScale.y;
                t.localPosition = p;
            }
        }
    }
}
