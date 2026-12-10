using UnityEngine;
using UnityEngine.UI;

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

        internal static void StyleObjectiveText(Transform hudRoot)
        {
            if (!hudRoot) return;
            var card = hudRoot.Find("ObjectiveCard");
            if (!card) return;

            // Use the existing cells and localized fonts. Long objectives keep their
            // original fit range; short instructions can use the space at 720p.
            var nextStep = card.Find("ObjNextStep");
            if (nextStep && nextStep.TryGetComponent<Text>(out var instruction))
            {
                instruction.fontSize = 20;
                instruction.resizeTextMaxSize = 20;
            }

            var equipment = card.Find("EquipmentRow");
            if (!equipment) return;
            foreach (var label in equipment.GetComponentsInChildren<Text>(true))
            {
                label.resizeTextForBestFit = true;
                // Allow the taller CJK line metrics to fit the 22-unit checklist cell.
                label.resizeTextMinSize = 12;
                label.fontSize = 18;
                label.resizeTextMaxSize = 18;
                label.horizontalOverflow = HorizontalWrapMode.Wrap;
                label.verticalOverflow = VerticalWrapMode.Truncate;
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Reset() => _source = null;
    }
}
