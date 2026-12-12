# Office foley — 2026-12-12

Eight new 44.1 kHz mono PCM16 mixes. The old WAVs are not source layers. The exact 28 field-recording takes used by the edits are in `sources/`; there is no download, synthesizer, TTS, or game install step. The per-cue source map, input and output SHA-256 digests and sample counts are in [hashes.json](hashes.json).

## Rights and source archives

Each uploader marks the linked work [CC0 1.0 Universal](https://creativecommons.org/publicdomain/zero/1.0/). The CC0 designation and archive links were checked on the item pages on 12 December 2026. Individual files are unmodified extracts; the original recordings are not from the untraced Unity-import batch.

| Source files | Author and license page | Original archive and SHA-256 |
| --- | --- | --- |
| Ogg files without the sfx100v2 prefix | rubberduck, [100 CC0 SFX](https://opengameart.org/content/100-cc0-sfx) | [100-CC0-SFX_0.zip](https://opengameart.org/sites/default/files/100-CC0-SFX_0.zip) `a5c135878c132f1c59cca54e60061c296cd0ac27ad031ca2c41b8cd5cab3c706` |
| sfx100v2_*.ogg | rubberduck, [100 CC0 SFX #2](https://opengameart.org/content/100-cc0-sfx-2) | [sfx_100_v2.zip](https://opengameart.org/sites/default/files/sfx_100_v2.zip) `0fc61b4494e2e893c0c015ced4877b3f689c7d84a48cb61daecd7ddb52db797b` |
| FLAC files, base names only | qubodup, [Liquid / Bottle / Drink Set](https://opengameart.org/content/liquid-bottle-drink-set) | [qubodup-bottle-and-drink-sounds.7z](https://opengameart.org/sites/default/files/qubodup-bottle-and-drink-sounds.7z) `6d2b9dade6ff4c20cbe2b2a7c405cd219b901bfce7045b28f5ba8b8683c7a5e7` |

## Reproduction

On Windows x64, CPython 3.12 with numpy 1.26.4, scipy 1.12.0 and soundfile 0.13.1 (libsndfile 1.2.2), run from this directory:

```powershell
python render.py "$env:TEMP/htvc-office-foley"
```

The renderer takes a scratch output path, compares the full result against the checked-in manifest, and fails on a digest mismatch. It does not update the game. Compare the reproduced WAVs with `Assets/Audio/SFX` by SHA-256. Do not copy the source recordings into Assets.

Timing, filtering, levels, pitch changes, fades and overlap positions are specified in [render.py](render.py). The ambient bed uses three different stretches of recorded machinery and traffic, rolled to a quiet point after equal-power overlap; the other seven cues have zero-valued outer samples. The mastering pass uses fourfold oversampling for peak checks. The recorded glass and bell strikes are repitched, not synthesized.
