using HowToVibeCoder.Core;
using HowToVibeCoder.Player;
using UnityEngine;

namespace HowToVibeCoder.Floor3
{
    // One large focus per column, including the digit above its fuse.
    // The cash event remains on the existing director, never in the collider.
    public sealed class BatchControl : MonoBehaviour, IInteractable
    {
        public int Index { get; internal set; }
        internal BoxCollider Hit { get; set; }
        public bool CanInteract()
        {
            var game = GameStateManager.Instance;
            var d = Floor3Director.Instance;
            var p = PlayerFPSController.Instance;
            return isActiveAndEnabled && Hit && Hit.enabled && game && game.CurrentFloor == 3 &&
                game.CurrentScreen == GameScreen.Playing && p && p.PlayerCamera && !p.IsDowned &&
                !p.CarriedPartner && BatchNotes.Available(d) && d.FuseMask == 7 &&
                !BatchNotes.Reading(game);
        }

        public string GetPromptText() => CanInteract() ? BatchNotes.Prompt(Floor3Director.Instance.Batch, Index) : "";

        public void Interact(GameObject interactor)
        {
            if (!CanInteract() || interactor != PlayerFPSController.Instance.gameObject) return;
            Floor3Director.Instance.PressPanel(Index);
        }
    }
}
