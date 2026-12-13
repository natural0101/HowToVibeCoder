using System.Collections.Generic;
using HowToVibeCoder.Core;
using TMPro;
using UnityEngine;

namespace HowToVibeCoder.Floor3
{
    // WorldSignLocalizer still owns the authored caption, plate font and ink bounds.
    // Only the rendered line of this one physical display is a live readout.
    [DisallowMultipleComponent]
    public sealed class Floor3QuoteTape : MonoBehaviour, ITextPreprocessor
    {
        private const string Face = "F3_Trading/F3_QuoteTape/F3_QuoteTapeInscription";
        private Floor3Director _floor;
        private TextMeshPro _plate;
        private string _language, _caption;
        private (State state, int value) _last;
        private Dictionary<int, string> _rates;

        private enum State { NoPower, Cooling, Sync, Live, FixedPaid, MarketPaid }

        internal static void Install(Floor3Director floor)
        {
            if (!floor || !floor.EntryAnchor || !floor.EntryAnchor.parent) return;
            var face = floor.EntryAnchor.parent.Find(Face);
            if (!face || !face.TryGetComponent<TextMeshPro>(out var plate) ||
                plate.textPreprocessor != null || face.TryGetComponent<Floor3QuoteTape>(out _)) return;

            var tape = face.gameObject.AddComponent<Floor3QuoteTape>();
            tape._floor = floor;
            tape._plate = plate;
            plate.textPreprocessor = tape;
            tape.Refresh();
        }

        private void LateUpdate()
        {
            if (_floor && _plate && ReferenceEquals(_plate.textPreprocessor, this)) Refresh();
        }

        private void OnDestroy()
        {
            if (!_plate || !ReferenceEquals(_plate.textPreprocessor, this)) return;
            _plate.textPreprocessor = null;
            _plate.havePropertiesChanged = true;
        }

        public string PreprocessText(string text) => _caption ?? text;

        private void Refresh()
        {
            var next = Read(_floor);
            string language = LocalizationDB.CurrentLanguage;
            if (_language == language && _last == next && _caption != null) return;
            if (_language != language) _rates?.Clear();
            _language = language;
            _last = next;
            _caption = next.state switch
            {
                State.NoPower => LocalizationDB.T("ТОРГИ ПРИОСТАНОВЛЕНЫ     НЕТ ПИТАНИЯ",
                    "TRADING HALTED     POWER OFFLINE", "交易暂停     电源中断"),
                State.Cooling => string.Format(LocalizationDB.T("ТОРГИ ПРИОСТАНОВЛЕНЫ     ОХЛАЖДЕНИЕ {0}/3",
                    "TRADING HALTED     COOLING {0}/3", "交易暂停     冷却回路 {0}/3"), next.value),
                State.Sync => LocalizationDB.T("КОТИРОВКИ     ОЖИДАНИЕ СВЕРКИ",
                    "QUOTES     AWAITING CONFIRMATION", "行情等待确认"),
                State.FixedPaid => LocalizationDB.T("РАСЧЁТ ЗАВЕРШЁН     ФИКСИРОВАННАЯ ВЫПЛАТА",
                    "SETTLED     FIXED PAYOUT", "结算完成     固定金额"),
                State.MarketPaid => LocalizationDB.T("РАСЧЁТ ЗАВЕРШЁН     ПО КУРСУ",
                    "SETTLED     MARKET PAYOUT", "结算完成     按市价结算"),
                _ => MarketQuote(next.value)
            };
            _plate.havePropertiesChanged = true;
        }

        private static (State state, int value) Read(Floor3Director floor)
        {
            if (floor.Verdict == 1) return (State.FixedPaid, 0);
            if (floor.Verdict == 2) return (State.MarketPaid, 0);
            if (!floor.PowerOnline) return (State.NoPower, 0);
            int mask = floor.CoolingMask;
            if ((mask & 7) != 7)
                return (State.Cooling, (mask & 1) + ((mask >> 1) & 1) + ((mask >> 2) & 1));
            if (!floor.FeedOnline) return (State.Sync, 0);
            return (State.Live, Mathf.RoundToInt(floor.TokenRate * 100f));
        }

        private string MarketQuote(int hundredths)
        {
            // TokenRate multiplies the base award, before individual payout modifiers.
            // Cache the small set of displayed prices for this language, not every tick.
            _rates ??= new Dictionary<int, string>();
            if (_rates.TryGetValue(hundredths, out string cached)) return cached;
            string basis = LocalizationDB.T("ВЫПЛАТА ПО КУРСУ     БАЗА", "MARKET PAYOUT     BASE", "市价结算     基数");
            // Unbounded's zero is .925 em wide; Noto's digits are about .56 em.
            // Keep each column still, with a half-width decimal separator.
            string cells = LocalizationDB.IsZh ? "<mspace=0.60em duospace=1>" : "<mspace=0.93em duospace=1>";
            string value = (hundredths / 100m).ToString("0.00", System.Globalization.CultureInfo.InvariantCulture);
            string line = basis + " ×" + cells + (LocalizationDB.IsRu ? value.Replace('.', ',') : value) + "</mspace>";
            _rates.Add(hundredths, line);
            return line;
        }
    }
}
