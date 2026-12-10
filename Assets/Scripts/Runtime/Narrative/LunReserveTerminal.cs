using HowToVibeCoder.Core;
using HowToVibeCoder.Floor2;
using UnityEngine;

namespace HowToVibeCoder.Narrative
{
    public sealed class LunReserveTerminal : MonoBehaviour, IInteractable
    {
        // The introduction has three banners; later check-ins have just one.
        private const float IntroductionCooldown = 12f;
        private float nextTalk;
        public string GetPromptText() => "[E] " + LunNarrative.TerminalPrompt;
        public bool CanInteract() => GameStateManager.Instance
            && GameStateManager.Instance.CurrentScreen == GameScreen.Playing
            && (!Floor2Director.Instance || !Floor2Director.Instance.BossActive)
            && Time.unscaledTime >= nextTalk;
        public void Interact(GameObject interactor)
        {
            if (!CanInteract()) return;
            float cooldown = LunNarrative.HasMet ? LunNarrative.CheckInDuration : IntroductionCooldown;
            nextTalk = Time.unscaledTime + cooldown;
            LunNarrative.Introduce();
        }
    }
}
