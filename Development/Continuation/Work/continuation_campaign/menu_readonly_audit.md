# Read-only menu audit, 2026-12-03

Scope: owning GameUIManager, ShellTheme and MenuButtonHighlight source. No Unity launch or UI edits by this auditor. Root owns all implementation and visual acceptance. Owner stopped further fixes to synchronize/push current work. Findings below are source observations, not live acceptance.

## Current observations

1. Wardrobe weapon selection still iterates every child by index in RefreshWardrobeShell. ClearChildren deactivates and defers Destroy until frame end, then RebuildWardrobeWeaponSkinsUI creates five replacement pills and refreshes immediately. The selected index can target an inactive old pill, leaving all visible pills unselected. Select by SkinWeaponPill name/index or active children. Verify exactly one visible amber pill after every weapon change.
2. Contracts still uses the legacy flat ContractsCard and generic close button. Preserve contracts_corkboard.png and contract_note_card.png narrative artwork when harmonizing the shell. No state refresh on entry: cards remain enabled for active/completed/unavailable contracts, although GameStateManager.AcceptContract rejects them and shows a banner. Show the real states. Native route: F1 Contract_Board station near (-3.16, 0, 14.38), interact E.
3. Dossier has authored archive_desk_bg.png/archive_folder_sheet.png, but its two CreateKeycapActionButton choices remain flat boxes with ColorTint and brass outlines. Preserve archive art and both verdict choices while harmonizing action controls. Verify keyboard 1/2 and mouse.

## Correction already present in latest source

ShellTheme.SetButton now configures MenuButtonHighlight only when adding a new component. This removes its repeated ConfigureIndieJuice call on existing buttons, which previously could recapture animated scale/position as the baseline and reset authored language tilts. Source fix observed; live stability remains to verify. No claim that all callers are now idempotent.

## Avoid false positives

Shop purchase, wardrobe locked cards and soldering pins have purposeful disabled/owned/equipped presentation. Keep these functional distinctions. Color swatches are functional, not automatically a legacy-design defect. ConfigureCalm and CreateLabeledSlider have no current callers. Existing settings use CreateIndieSliderRow. ShellTheme.Apply now preserves authored sprites and disables named decorative status-dot images; no global reskin should flatten the authored artwork again.

## Root live acceptance matrix

- Main menu: RU/EN/ZH selected language, typography/tilts; Continue present/absent layout.
- Settings: all four tabs at 1920x1080 and 1280x720; click quality/VSync ten times while hovered, move away, ensure bounds return unchanged; active tabs correctly raised.
- Pause: Settings and Character round trips return to Pause; save feedback and back controls work.
- Character: appearance swatches/random; weapon changes repeatedly; exactly one selected visible pill; locked/owned/equipped states remain distinct.
- Shop: weapon/upgrade tabs, purchasable/unaffordable/owned states, close/back.
- Contracts: initial/active/completed/unavailable, close/Escape, no misleading enabled actions.
- Solo/coop modal and lobby: back/cancel, readable status; no real external peer needed.
- Dossier, F1/F4 Victory, Knockout, Soldering and SlotMachine action states: explicit UI fixtures allowed for visual checks, never campaign traversal evidence.

Current source references: GameUIManager.RefreshWardrobeShell, RebuildWardrobeWeaponSkinsUI, ClearChildren, BuildContractsScreen, BuildEscapeDossierScreen, CreateKeycapActionButton; GameStateManager.AcceptContract; ShellTheme.SetButton. Root may change line numbers during synchronization.
