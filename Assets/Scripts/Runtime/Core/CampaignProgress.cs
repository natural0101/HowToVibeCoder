using UnityEngine;

namespace HowToVibeCoder.Core
{
    public interface ICampaignProgress
    {
        int FloorIndex { get; }
        bool FloorFinished { get; }
        Vector3 RespawnPosition { get; }
        void HandleKnockout();
        string CaptureProgressJson();
        void RestoreProgressJson(string json);
    }
    public static class CampaignProgress
    {
        private static ICampaignProgress _active;
        public static ICampaignProgress Active
        {
            get => _active is Object obj && !obj ? null : _active;
            set => _active = value;
        }
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Reset() => _active = null;
    }
}
