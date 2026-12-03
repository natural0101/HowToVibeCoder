# AUD-001 / LOC-01 / LOC-02 candidate

This directory is staging only. No Unity process, scene, live source or live config
was changed by this candidate. The coordinating root owns integration and live checks.

## Contents

- `StudioAudioSystem.cs`: dedicated persistent audio-only owner; three original
  music decks retain clips and playback positions. Shared scene Systems is never
  persisted or destroyed. Lift-time menu requests do not interrupt music.
- Independent sixteen-source 2D pool and twelve-source spatial pool; each voice
  retains its own pitch and volume. Pause/settings freeze gameplay SFX and voice,
  resume their sample positions, and permit new UI clicks. Explicit stop while
  paused removes the resume record. Nonfinite volumes and pitches are sanitized.
- `BreakableGlassPanel.cs`: routes both explicit clip overrides and default glass
  sounds through the tracked spatial pool.
- `Audio/SFX/glass_break.wav`: real CC0 glass shatter, Till Behrend / TinyWorlds.
  Source and license in `Audio/THIRD_PARTY_AUDIO.md`. Original file is unchanged.
- Three new twenty-second department ambience loops: design/paperwork, GPU cooling,
  security relays. Crossfaded on two decks; all three authored music tracks unchanged.
- Both locale tables cover runtime T/FormatT, literal Tr/Format, new GP006 strings,
  dynamic GameplayData and new physical labels. Chinese placeholders are preserved.
- GameplayData changes only four RU/EN hint/bio pairs. Actual frog values are
  $15/$25/$40/$65, net $15. No numeric balance field changed.
- `WorldSignLocalizer.cs`: missing world strings use table-backed Tr; fifteen
  bitmap material rules from visual_staging bind its EN/ZH textures. The thirty PNG
  assets remain in the visual agent's manifest, not duplicated here.

## Apply

1. Review `manifest.json` and `gameplay_text_changes.json`. Hash guards compare the
   exact source snapshots. Full pre-integration target copies are in `backup/tree`.
2. `python -X utf8 apply_manifest.py` performs read-only guards. Root may run with
   `--apply` after coordinating its active Unity process. A changed target blocks
   the whole copy; merge that target explicitly instead of replacing its base hash.
3. Apply GP006 and the visual agent's own manifest, including all thirty translated
   `review_*_en/zh.png` textures. Import assets; rebuild GameAssetRegistry and scenes.
   Both Assets/Config and StreamingAssets/Config must match. Existing registry
   references take precedence over disk JSON in player builds.
4. `python -X utf8 compile_staged.py` uses Roslyn only, not Unity. `audit_locales.py`
   and `audit_live_keys.py` verify literal coverage, placeholders and text-only balance
   preservation. These static checks do not certify rendered text or audible output.

## Root live verification

In a dedicated Unity Editor invocation (do not use `-quit` or `-noaudio`):

`-batchmode -projectPath <project> -executeMethod HowToVibeCoder.Editor.StudioAudioRegressionValidator.Run -logFile <log>`

The validator advances normal real frames asynchronously. It mutes the output
listener but keeps DSP enabled, observes real source timeSamples, checks pitch and
scale isolation, both pause screens, VO stop/resume, real shatter resolution, saved
volume sanitization, and persistent audio across three real scene loads. It restores
volume/language prefs, save files, editor play options and listener state. It writes
`Logs/studio-audio-regression.json` and exits the batch Editor itself. It is an audio
fixture; it does not claim a full input-only playthrough or subjective listening QA.

Run `qa_signage_ru_en_zh.csx` through the Unity script evaluator separately in every
floor after rebuilt scenes load. It checks TMP text overflow, Cyrillic and Latin
prose leaks, glyph coverage, decorative separators and actual localized bitmap
bindings, while preserving the player's language preference. Inspect screenshots
in all three languages; OCR/visual quality of the bitmap text is not inferred from
texture binding success.

Manual audible pass: fire overlapping varied-pitch shots, break glass, trigger VO,
pause/resume, change department using the real lift, and hear all three original
tracks and each department ambience. Original shatter source has 23 full-scale
samples (about 0.26 ms stereo); source clipping is reported in audio_asset_report.json.

## Evidence at handoff

- Runtime + Editor offline Roslyn: PASS.
- `localization_audit.json`: zero missing covered keys, zero placeholder mismatches,
  zero Cyrillic Chinese values, no unreviewed Latin-only Chinese entries.
- `live_key_audit.json`: current runtime + GP006 + visual staged literal call coverage.
- `audio_asset_report.json`: durations, sample rates, peaks, RMS and exact hashes.
- Unity playback, rendered Chinese text and built-player registry coverage remain
  unexecuted by this agent because root exclusively owns Editor/Player sessions.
