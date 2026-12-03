# Contract board staging proposal

Root integrates; no owning source changed by this worker. Existing uGUI helpers and author sprites retained. This is a staged candidate, not live visual acceptance.

## Integration

1. Replace BuildContractsScreen with both methods in GameUIManager.contracts.methods.cs.
2. Replace GameStateManager.AcceptContract with both methods in GameStateManager.contracts.api.cs. CanAcceptContract is the exact read-only inverse of the prior rejection guard; the mutation body stays unchanged. UI must not duplicate the elevator/index/active eligibility rule.
3. In GameUIManager.HandleScreenChanged, add `else if (screen == GameScreen.Contracts) { RefreshContractsScreen(); }` before the Settings branch. This refreshes real state every open and after a language rebuild. GSM.Update returns when not Playing, so contract timers do not advance while the board is open; no per-frame board rebuild needed.
4. On rejected stale click, RefreshContractsScreen updates states without leaving the board. Success retains the existing Playing transition.

## Intended visual structure

1600x940 cream shell centered on the current Canvas. Crimson icon close control. Corkboard content at (48,-144), 1504x696, with five authored paper notes in three/two rows. Notes retain their own artwork; title, objective, reward and state action have separate readable regions. Available cream buttons, active amber, completed green; disabled unavailable buttons use muted ink and explicit text. Completed/active actions are noninteractive. No decorative dots, no new assets, no dark-theme overlay.

Rewards show the current GSM CashMultiplier estimate, using the same rounding as completion. Future multiplier changes can alter the final payout; no new reward rule added. New strings include RU/EN/ZH; existing contract titles/objectives still use owning LocalizationDB translations.

## Root visual/interaction acceptance

At 1080p and720p inspect fresh screenshots after integration: no text overflow in all three languages; all five notes and the close control within cream shell; no artwork covering labels; selected/disabled colors clear. Exercise initial all-available; one active plus other locked; one completed; elevator already repaired (technical-shaft unavailable); active technical-shaft completed when elevator repaired; failed/expired contract available again; reopen after changes and switch language. Confirm only available cards accept and clicking close/Escape restores Playing.

Read package docs: UIBasicLayout.md, class-RectTransform.md, script-CanvasScaler.md. Used the installed Unity create-ui/uGUI and design-review guidance with the established Unity6000.3/uGUI2 workflow; no framework or version migration. Root owns Editor and standalone review.
