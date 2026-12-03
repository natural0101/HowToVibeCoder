using UnityEngine;

namespace HowToVibeCoder.Core
{
    public interface ICampaignHudSource
    {
        string ObjectiveText { get; }
        bool BossActive { get; }
        string BossTitle { get; }
        float BossHp { get; }
        float BossMaxHp { get; }
        float BossShield { get; }
        float BossMaxShield { get; }
        string BossPhaseText { get; }
        string BossHint { get; }
    }

    /// <summary>Presentation bridge for floor controllers; Floor 1 retains its existing HUD.</summary>
    public static class CampaignHud
    {
        private static ICampaignHudSource _source;
        public static ICampaignHudSource Source
        {
            get => _source is Object unityObject && !unityObject ? null : _source;
            set => _source = value;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Reset() => _source = null;
    }
}
