using HowToVibeCoder.Player;
using UnityEngine;

namespace HowToVibeCoder.Core
{
    // One shift, one local HUD. Previewing a desk from a script never locks it.
    // Only the prompt actually presented during continuous aim can be accepted.
    internal sealed class DeskOffers
    {
        internal enum Action { None, Cancel, Record, Clip, Fixed, Market }
        internal readonly struct Offer
        {
            internal readonly Action Kind;
            internal readonly string Label;
            internal readonly int Amount;
            internal readonly bool FromNotebook;
            internal readonly GameStateManager.StyleStamp Rate;

            internal Offer(Action kind, string label, int amount, bool fromNotebook)
            {
                Kind = kind;
                Label = label;
                Amount = amount;
                FromNotebook = fromNotebook;
                // The price is locked to the previous visible frame. Style
                // can cross a grade boundary between that frame and E.
                Rate = GameStateManager.Instance ? GameStateManager.Instance.CurrentRate : default;
            }
        }

        private Offer _draft, _shown;
        private IInteractable _counter;
        private int _frame;

        internal string Describe(Action kind, string label, int amount, bool fromNotebook = false)
        {
            _draft = new Offer(kind, label, amount, fromNotebook);
            return label;
        }

        internal void Presented(IInteractable counter, string prompt)
        {
            if (counter == null || string.IsNullOrEmpty(prompt)) { Clear(); return; }
            if (ReferenceEquals(_draft.Label, prompt)) _shown = _draft;
            else if (!ReferenceEquals(_shown.Label, prompt) || counter != _counter) { Clear(); return; }
            _counter = counter;
            _frame = Time.frameCount;
        }

        // Scripted interactions have no on-screen price. A keyboard press,
        // however, must match the previous render, even across a long frame.
        internal bool TryAccept(Action action, out Offer? posted)
        {
            posted = null;
            if (!GameInput.GetKeyDown(KeyCode.E)) return true;
            var player = PlayerFPSController.Instance;
            if (_shown.Kind != action || !player || _counter == null || player.CurrentInteractable != _counter ||
                Time.frameCount - _frame != 1)
            {
                // A partner can confirm the feed just before our E. This is
                // still a request to check prices, never to spend a recording.
                GameStateManager.Instance?.RequestBanner(action == Action.Clip
                    ? LocalizationDB.T("Котировки открыты. Жабыч пока ничего не записал.",
                        "Quotes are live. Your frog hasn’t written anything yet.", "行情已开启，漏洞蛙还没有记录。")
                    : LocalizationDB.T("Проверь сумму и нажми [E] для подписи.",
                        "Check the amount, then press [E] to sign.", "核对金额后按 [E] 签字。"), 3f);
                return false;
            }
            posted = _shown;
            Clear();
            return true;
        }

        internal void Clear()
        {
            _counter = null;
            _draft = _shown = default;
        }
    }
}
