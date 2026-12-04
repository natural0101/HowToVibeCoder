# World typography, 4 December 2026

This package reproduces 165 PNGs from the accepted scene artwork without rebuilding scenes, touching model geometry, or invoking Unity/Blender. It retains the existing backgrounds, controls, chart data, warning symbols and floor highlights. The runtime localizer selects explicit Russian variants as well as English and Chinese variants; the six original unsuffixed decal files remain reproducible source artwork.

## Font roles

| Surface | RU/EN | Chinese |
| --- | --- | --- |
| Physical signs, instrument panels, lift numerals | Podkova SemiBold / ExtraBold | Noto Serif CJK SC Regular |
| Printed posters and package labels | Bitter Medium / SemiBold / Black | Noto Serif CJK SC Bold |
| CAD monitor interface labels | Source Sans 3 Regular | Original technical display preserved |
| CAD code, filenames and terminal output | Source Code Pro Regular | Original code preserved |

The monitor code is authored English source text, keyboard legends are Latin, and vending packaging retains the original Russian product printing in all locales. Their matching locale variants deliberately have identical bytes. The guest badge has separate RU/EN/ZH printing. The legacy input recipes mention earlier font names, but `generate_rasters.py` resolves every font to this explicit role map; no operating-system font is used.

Source Code Pro is a raster-authoring dependency only, stored with Adobe's SIL OFL license and download provenance under `raster_sources/fonts`. Runtime font files and their licenses live in `Assets/Fonts` and are managed separately. Raster authoring requires Python 3, Pillow and NumPy. FontTools is useful for the glyph audit but not required for reproduction.

## Reproduction

Use an output and work directory outside `Assets`, from any checkout location:

```powershell
python Development/ArtSources/Typography20261204/reproduce.py --project . --output <outside-project-output> --work <outside-project-work>
```

The runner limits each isolated CPU recipe to 120 seconds and sets numerical workers to two threads. It generates nine groups, then applies the bounded lift numeral and quarantine text patches. It verifies all 165 final PNG names and SHA-256 hashes against `expected_outputs.json`. A hash match proves reproducible candidate pixels, not in-game acceptance.

The 162 localized decal PNGs go under `Assets/Art/Decals`. The three upper-floor dial PNGs retain their existing paths under `Assets/Textures/Upper`; these are direct GLB texture dependencies, not runtime registry texture keys. `asset_manifest.json` lists every target and expected hash. Existing `.meta` files must remain unchanged, and new variants must receive persistent GUIDs before import.

## Preserved source and exact boundaries

The six unsuffixed basic decal PNGs and the compressed original F1 lift/Xerox/HR textures remain unchanged. The drawing recipes and sanitized provenance are included here; no old mirror path, user profile, temporary screenshot, QA preference or save file is required. World plates use the existing shared TMP font asset with its GUID and material/atlas identities preserved. This package never saves a scene and never modifies a GLB.

The source inventory and raster review do not substitute for the root's native import, language switching, upper-floor negative checks, fresh screenshots, standalone campaign or shipping acceptance. Character model artwork is outside this package. The inactive `lift_entropic.png` remains an unused source asset.
