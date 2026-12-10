using HowToVibeCoder.Core;
using HowToVibeCoder.Floor2;
using UnityEngine;

namespace HowToVibeCoder.Narrative
{
    public sealed class LunReserveTerminal : MonoBehaviour, IInteractable
    {
        // The introduction has three banners; later check-ins have just one.
        private const float IntroductionCooldown = 12f;
        private float talkCooldownRemaining;

        private void Update()
        {
            // The HUD pauses queued dialogue outside gameplay, including in the shop.
            if (talkCooldownRemaining > 0f && GameStateManager.Instance
                && GameStateManager.Instance.CurrentScreen == GameScreen.Playing)
                talkCooldownRemaining -= GameStateManager.UnscaledStep;
        }

        public string GetPromptText() => "[E] " + LunNarrative.TerminalPrompt;
        public bool CanInteract() => isActiveAndEnabled && GameStateManager.Instance
            && GameStateManager.Instance.CurrentScreen == GameScreen.Playing
            && (!Floor2Director.Instance || !Floor2Director.Instance.BossActive)
            && talkCooldownRemaining <= 0f;
        public void Interact(GameObject interactor)
        {
            if (!CanInteract()) return;
            talkCooldownRemaining = LunNarrative.HasMet ? LunNarrative.CheckInDuration : IntroductionCooldown;
            LunNarrative.Introduce();
        }
    }
}
