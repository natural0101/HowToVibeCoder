# Shipping and isolated installation acceptance

`acceptance_20261204.json` records the successful shipping02 build, accepted
installer, isolated installation and four real menu smoke checks. It contains
19 receipt hashes plus artifact, screenshot, log and source-manifest hashes.
Private paths, owner settings, saved-game data and recovery snapshots are omitted.

## Accepted artifacts

- Windows shipping build: 55.9098961 seconds, zero errors and warnings, native
  exit 0, exact owner/project-state restoration. The strict payload check found
  no Pipeline, interpreter or Roslyn assemblies. All nine required SFX were packed.
- Initial `lzma2/max` packaging reached the unchanged 180-second watchdog and
  failed with exit 124. Its FAIL receipt and partial artifact were retained.
- The separate `lzma2/fast` attempt completed in 68.781 seconds, native exit 0,
  under the same two-CPU/180-second bound. Only compression changed; installer
  behavior, source spec and input payload remained unchanged.
- Accepted installer: 797124250 bytes, SHA256
  `d541c87c8874e70ac334b4d21545046fe6a20637a5eed4ec1c6d622905e1b9cb`.
  Root reported an exact-hash copy to the delivery outputs directory as
  `HowToVibeCoder_Setup.exe`. No release was published.
- Isolated installation: 204 files checked, native exit 0, payload matched,
  complete process-tree exit, uninstall registry and all eight scoped shortcuts
  restored exactly. The installer check itself did not launch the game.

## Four native menu smokes

Both the exact shipping executable and the exact isolated installed executable
passed separately at 1920x1080 and 1280x720. Every run exited natively with code 0,
kept the payload unchanged, restored owner state exactly, captured the real menu
and passed the actual Play-button callback. Full logs had no captured runtime
errors or renderer/shadow-atlas failure markers. Screenshot and log hashes were
checked against the receipts; root explicitly confirmed viewing all four PNGs.
The original machine receipts remain `VISUAL_REVIEW_REQUIRED`; the root view
confirmation is recorded separately rather than rewriting those receipts.

These checks cover menu pixels and the actual button callback. They are not an
OS focus/input test, an earned campaign or a foreground performance benchmark.
Campaign evidence is recorded separately under `Development/Tests/Campaign`.

## Source-only cleanup

After the four views, root removed exactly `Assets/Settings/Pipeline.meta` and
`Assets/Settings/Pipeline/Resources.meta`, plus their empty directories, using
literal nonrecursive operations. Exact original metadata backups were retained;
`Assets/Settings.meta` stayed intact. The cleanup receipt confirms unchanged
shipping and installed payloads. Frozen build source manifests remain preserved;
the separate cleanup manifests describe the two-file source delta.

No native build, packaging, installation or Player run was repeated to prepare
this documentation. Receipt values were read back, and existing image/log hashes
were verified. Historical failed and successful stages remain distinct.
