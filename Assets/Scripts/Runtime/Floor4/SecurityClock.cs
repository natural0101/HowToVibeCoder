using UnityEngine;

namespace HowToVibeCoder.Floor4
{
    // A wall clock, independent of the campaign timers and save state.
    internal sealed class SecurityClock : MonoBehaviour
    {
        internal Transform Hour, Minute, Second;
        private long previous = -1;

        private void Update() => SetHands();

        internal void SetHands()
        {
            long now = System.DateTime.Now.TimeOfDay.Ticks / System.TimeSpan.TicksPerSecond;
            if (previous == now) return;
            previous = now;
            Hour.localRotation = Quaternion.Euler(0, 0, -(now % 43200) / 120f);
            Minute.localRotation = Quaternion.Euler(0, 0, -(now % 3600) * .1f);
            Second.localRotation = Quaternion.Euler(0, 0, -(now % 60) * 6f);
        }
    }
}
