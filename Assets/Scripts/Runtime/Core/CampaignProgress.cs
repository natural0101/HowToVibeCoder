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
            get
            {
                if (_active is Object obj && !obj) _active = null;
                if (_active == null) return null;

                // Directors register in Awake, before Start sets the campaign floor.
                // A director from another scene must not supply this shift's checkpoint.
                var shift = GameStateManager.Instance;
                if (shift && _active is Component director && director.gameObject.scene != shift.gameObject.scene)
                    return null;
                if (shift && shift.HasStartedShift && _active.FloorIndex != shift.CurrentFloor)
                    return null;
                return _active;
            }
            set => _active = value;
        }
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Reset() => _active = null;
    }
}
