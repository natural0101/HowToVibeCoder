using System;
using System.Globalization;
using HowToVibeCoder.Core;
using HowToVibeCoder.Player;
using UnityEngine;
using UnityEngine.UI;

namespace HowToVibeCoder.Coop
{
    /// <summary>A display message resolved in the current language, without changing transport state.</summary>
    internal readonly struct CoopStatusMessage
    {
        private readonly string _ru;
        private readonly string _en;
        private readonly string _zh;
        private readonly object[] _args;

        public CoopStatusMessage(string ru, string en, string zh, params object[] args)
        {
            _ru = ru;
            _en = en;
            _zh = zh;
            _args = args;
        }

        public string Text
        {
            get
            {
                if (_ru == null) return string.Empty;
                string template = LocalizationDB.T(_ru, _en, _zh);
                return _args == null || _args.Length == 0 ? template
                    : string.Format(CultureInfo.InvariantCulture, template, _args);
            }
        }
    }

    internal static class CoopRescueBeaconRange
    {
        private static float _nextSample;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Register()
        {
            _nextSample = 0f;
            Canvas.preWillRenderCanvases -= UpdateRanges;
            Canvas.preWillRenderCanvases += UpdateRanges;
        }

        private static void UpdateRanges()
        {
            if (!Application.isPlaying || Time.unscaledTime < _nextSample) return;
            _nextSample = Time.unscaledTime + 0.2f;
            var session = LanCoopSession.Instance;
            var player = PlayerFPSController.Instance;
            if (!session || !session.IsCoopActive || !player) return;

            foreach (var partner in session.RemoteAvatars)
            {
                if (!partner || !partner.IsDowned || partner.IsCarriedByLocal || partner.IsCarriedByTeammate) continue;
                var beacon = partner.transform.Find("PartnerNameplate/ReviveBeacon") as RectTransform;
                if (!beacon || !beacon.gameObject.activeInHierarchy) continue;

                var label = beacon.GetComponentInChildren<Text>();
                if (!label) label = CreateRangeLabel(beacon);
                int metres = Mathf.RoundToInt(Vector3.Distance(player.transform.position, partner.transform.position));
                label.font = LocalizationDB.GetBodyFont();
                label.text = metres.ToString(CultureInfo.InvariantCulture) + LocalizationDB.T("\u00a0м", "\u00a0m", "米");
            }
        }

        private static Text CreateRangeLabel(RectTransform beacon)
        {
            // Share the existing rescue-only cross: carried and revived players lose both cues together.
            beacon.anchoredPosition = new Vector2(beacon.anchoredPosition.x, 12f);
            var label = new GameObject("RescueRange", typeof(RectTransform), typeof(Text)).GetComponent<Text>();
            label.rectTransform.SetParent(beacon, false);
            label.rectTransform.anchoredPosition = new Vector2(0f, -31f);
            label.rectTransform.sizeDelta = new Vector2(48f, 27f);
            label.alignment = TextAnchor.MiddleCenter;
            label.resizeTextForBestFit = true;
            label.resizeTextMinSize = 12;
            label.fontSize = 24;
            label.resizeTextMaxSize = 24;
            label.raycastTarget = false;
            label.color = new Color32(255, 241, 206, 255);
            return label;
        }
    }
}
