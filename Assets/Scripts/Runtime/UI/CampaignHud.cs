using System;
using System.Text.RegularExpressions;
using HowToVibeCoder.Player;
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
            get => _source is UnityEngine.Object unityObject && !unityObject ? null : _source;
            set => _source = value;
        }

        internal static void StyleReadouts(Transform hudRoot)
        {
            if (!hudRoot) return;
            StyleObjectiveText(hudRoot);
            StyleMetricRow(hudRoot, "MetricsPill/Metrics", 436f, .52f);
            StyleMetricRow(hudRoot, "StyleRankPill/StyleText", 320f, .60f);

            var pager = hudRoot.Find("PagerCooldownPill/PagerText");
            if (pager && pager.TryGetComponent<Text>(out var label))
            {
                var pill = (RectTransform)pager.parent;
                pill.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, 44f);
                var rect = label.rectTransform;
                rect.sizeDelta = new Vector2(pill.rect.width - 24f, 26f);
                rect.anchoredPosition = new Vector2(0f, 5f);
                CampaignReadout.Bind(label, .16f, pagerKey: true);
                if (!pill.TryGetComponent<PagerCooldownBar>(out _))
                    pill.gameObject.AddComponent<PagerCooldownBar>().Build(pill, label);
            }
        }

        private static void StyleMetricRow(Transform root, string path, float width, float split)
        {
            var cell = root.Find(path);
            if (!cell || !cell.TryGetComponent<Text>(out var label)) return;
            var pill = (RectTransform)cell.parent;
            pill.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, width);
            var rect = label.rectTransform;
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = new Vector2(16f, 2f);
            rect.offsetMax = new Vector2(-16f, -2f);
            CampaignReadout.Bind(label, split);
        }

        private static void StyleObjectiveText(Transform hudRoot)
        {
            var card = hudRoot.Find("ObjectiveCard");
            if (!card) return;

            // Use the existing cells and localized fonts. Long objectives keep their
            // original fit range; short instructions can use the space at 720p.
            var nextStep = card.Find("ObjNextStep");
            if (nextStep && nextStep.TryGetComponent<Text>(out var instruction))
            {
                instruction.fontSize = 20;
                instruction.resizeTextMaxSize = 20;
                CampaignReadout.Bind(instruction, objective: true);
            }

            var equipment = card.Find("EquipmentRow");
            if (!equipment) return;
            foreach (var label in equipment.GetComponentsInChildren<Text>(true))
            {
                label.text = CampaignReadout.WithoutMarkers(label.text);
                if (label.name == "CheckIronLbl")
                    label.rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, 180f);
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

    // The HUD writer keeps its localized Text and geometry. Render separate cells so
    // changing a percentage doesn't move the next metric or force an alert into half a row.
    internal sealed class CampaignReadout : MonoBehaviour
    {
        private static readonly Regex OpeningMarkers = new Regex(@"[ \t]*(?:[\[(（【［·•∙‧][ \t]*)+");
        private static readonly Regex ClosingMarkers = new Regex(@"[\])）】］]+");
        private Text _source;
        private Text _first;
        private Text _second;
        private float _split;
        private bool _pagerKey;
        private bool _objective;
        private string _lastText;

        internal static void Bind(Text source, float split = 0f, bool pagerKey = false, bool objective = false)
        {
            if (source.TryGetComponent<CampaignReadout>(out _)) return;
            var row = source.gameObject.AddComponent<CampaignReadout>();
            row._source = source;
            row._split = split;
            row._pagerKey = pagerKey;
            row._objective = objective;
            row._first = row.CreateCell("Primary", split > 0f ? TextAnchor.MiddleLeft : source.alignment);
            if (split > 0f) row._second = row.CreateCell("Secondary", TextAnchor.MiddleRight);
            source.enabled = false;
            row.Refresh();
        }

        private Text CreateCell(string name, TextAnchor alignment)
        {
            var label = new GameObject(name, typeof(RectTransform)).AddComponent<Text>();
            var rect = label.rectTransform;
            rect.SetParent(transform, false);
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            label.raycastTarget = false;
            label.fontStyle = _source.fontStyle;
            label.fontSize = _split > 0f ? 16 : _source.fontSize;
            label.resizeTextForBestFit = true;
            label.resizeTextMinSize = _source.resizeTextForBestFit ? _source.resizeTextMinSize : 12;
            label.resizeTextMaxSize = label.fontSize;
            label.lineSpacing = _source.lineSpacing;
            label.horizontalOverflow = HorizontalWrapMode.Wrap;
            label.verticalOverflow = VerticalWrapMode.Truncate;
            label.alignment = alignment;
            return label;
        }

        // Only explicit controls are keys. In particular, "key 1", "3/3" and "(1)" are ordinary copy.
        private const string Control = @"(?<key>[0-9EGHQ]|ЛКМ|LMB|左键)";
        private static readonly Regex ObjectiveKey = new Regex(
            @"\[" + Control + @"\]|【" + Control + "】|［" + Control + @"］|\((?<key>[EGHQ])\)|（(?<key>[EGHQ])）");
        private static readonly Regex ObjectiveSeparator = new Regex(@"[ \t]*[·•∙‧][ \t·•∙‧]*");
        private static readonly string KeyTint = "<color=#" +
            ColorUtility.ToHtmlStringRGB(HowToVibeCoder.UI.ShellTheme.Amber) + ">[${key}]</color>";

        internal static string FormatObjective(string value, out bool richText)
        {
            richText = false;
            if (string.IsNullOrEmpty(value)) return string.Empty;
            string plain = ObjectiveSeparator.Replace(value, " ").Trim();
            // Legacy UI.Text is not HTML: do not escape comparisons such as "SEC <45" as &lt;.
            // If the source might contain markup, render it literally, including its key brackets.
            if (plain.IndexOf('<') >= 0) return plain;
            string marked = ObjectiveKey.Replace(plain, KeyTint);
            richText = marked != plain;
            return marked;
        }

        internal static string WithoutMarkers(string value)
        {
            // Keep the words, prices and key names; only the printed wrappers disappear.
            return OpeningMarkers.Replace(ClosingMarkers.Replace(value, ""), " ").Trim();
        }

        private void LateUpdate() => Refresh();

        private void Refresh()
        {
            _first.font = _source.font;
            _first.color = _source.color;
            if (_second)
            {
                _second.font = _source.font;
                _second.color = _source.color;
            }
            string raw = _source.text;
            if (raw == _lastText) return;
            _lastText = raw;
            if (_objective)
            {
                string display = FormatObjective(raw, out bool richText);
                _first.supportRichText = richText;
                _first.text = display;
                return;
            }
            int gap = _second ? raw.IndexOf("   ", StringComparison.Ordinal) : -1;
            bool paired = _pagerKey || gap >= 0;
            _first.text = _pagerKey ? "P" : WithoutMarkers(gap < 0 ? raw : raw.Substring(0, gap));
            if (!_second) return;
            _second.enabled = paired;
            var primary = _first.rectTransform;
            primary.anchorMax = new Vector2(paired ? _split : 1f, 1f);
            primary.offsetMax = new Vector2(paired ? -4f : 0f, 0f);
            if (!paired) return;
            var secondary = _second.rectTransform;
            secondary.anchorMin = new Vector2(_split, 0f);
            secondary.offsetMin = new Vector2(4f, 0f);
            _second.text = WithoutMarkers(_pagerKey ? raw.Replace(" (P)", "") : raw.Substring(gap + 3));
        }
    }

    internal sealed class PagerCooldownBar : MonoBehaviour
    {
        private Text _status;
        private Image _fill;
        private float _previousRemaining = -1f;
        private float _cycleDuration;

        internal void Build(RectTransform pill, Text status)
        {
            _status = status;
            var track = new GameObject("CooldownTrack", typeof(RectTransform)).AddComponent<Image>();
            track.raycastTarget = false;
            track.color = new Color32(92, 83, 72, 255);
            var rect = track.rectTransform;
            rect.SetParent(pill, false);
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.right;
            rect.offsetMin = new Vector2(12f, 5f);
            rect.offsetMax = new Vector2(-12f, 10f);
            _fill = new GameObject("Charge", typeof(RectTransform)).AddComponent<Image>();
            _fill.raycastTarget = false;
            var fill = _fill.rectTransform;
            fill.SetParent(rect, false);
            fill.pivot = new Vector2(0f, .5f);
            fill.anchorMin = Vector2.zero;
            fill.anchorMax = Vector2.one;
            fill.offsetMin = fill.offsetMax = Vector2.zero;
        }

        private void LateUpdate()
        {
            var player = PlayerFPSController.Instance;
            if (!player) return;
            float remaining = player.PagerCooldownRemaining;
            if (remaining > 0f && remaining > _previousRemaining)
            {
                // If the HUD first appears mid-cycle, include the equipped badge modifier.
                var game = GameStateManager.Instance;
                float modifier = game ? game.GetActivePassiveStats().PagerCooldownMultiplier : 1f;
                _cycleDuration = Mathf.Max(remaining, EconomyProgressionConfig.PagerCooldownSeconds * modifier);
            }
            _fill.color = _status.color;
            if (remaining == _previousRemaining) return;
            _previousRemaining = remaining;
            float charge = remaining <= .1f ? 1f : 1f - Mathf.Clamp01(remaining / _cycleDuration);
            _fill.rectTransform.localScale = new Vector3(charge, 1f, 1f);
        }
    }
}
