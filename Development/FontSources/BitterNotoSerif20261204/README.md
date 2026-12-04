# Bitter and Noto Serif CJK SC source recipe

Selected by the owner for the typography revision. Installed static files:

| Asset | Role | Actual weight | Internal full name / PostScript name |
| --- | --- | --- | --- |
| Assets/Fonts/Bitter-Black.ttf | Display and reward titles |900| Bitter Black / Bitter-Black |
| Assets/Fonts/Bitter-SemiBold.ttf | Short labels |600| Bitter SemiBold / Bitter-SemiBold |
| Assets/Fonts/Bitter-Medium.ttf | Running text |500| Bitter Medium / Bitter-Medium |
| Assets/Fonts/NotoSerifCJKsc-Regular.otf | Chinese body |400| Noto Serif CJK SC / NotoSerifCJKsc-Regular |
| Assets/Fonts/NotoSerifCJKsc-Bold.otf | Chinese display/labels |700| Noto Serif CJK SC Bold / NotoSerifCJKsc-Bold |

Bitter files are real frozen weight instances of the original Google Fonts Bitter variable font. The original source is preserved here as Bitter-Variable.ttf. fontTools4.62.1 instanced wght900/600/500 with updateFontNames=True. The source's copyright/license records were preserved. All fvar/gvar variation data is gone, OS/2 weights match the selected cuts, and the full/PostScript/typographic names identify each weight. The legacy nameID2 Regular on each distinct Bitter weight family is expected; it does not mean the outlines are weight400. Render the selected asset normally instead of applying artificial bold on top.

Noto Serif CJK SC Regular and Bold are unmodified official static OTF files from the Noto CJK repository. No subsetting, synthetic weight or invented glyphs were applied. Their exact original bytes are installed under Assets/Fonts; sources.json pins download URLs and SHA256 hashes. Download those two files into an external source directory before reproducing the package. This avoids keeping duplicate50MB binaries in Development.

Both families use SIL Open Font License1.1. Original license texts are preserved here and in Assets/Fonts as Bitter-OFL.txt and NotoSerifCJKsc-OFL.txt. Retain these notices when distributing the fonts; an unreferenced Unity TextAsset alone is not evidence that a Player/installer includes the notices.

## Reproduction

Use Python with fonttools==4.62.1 and psutil. From this folder, run:

```text
python build_fonts.py --output <external-output-folder> --noto-source-dir <downloaded-official-noto-folder>
```

The script verifies source hashes, produces three static Bitter TTFs, copies the exact two static Noto OTFs and emits static-fonts.json. It runs on two CPU affinity cores with a120-second hard bound. It never invokes Unity, changes Assets automatically, alters runtime code, updates an asset registry or edits OS font registration. Asset installation and metadata were a separate guarded copy.

## Coverage and visual evidence

verification_20261204.json binds installed font hashes, internal names, weights and the exact localized catalog hashes. At verification time all107 distinct RU/EN catalog characters were covered by every Bitter cut, and all1630 Chinese catalog characters by both Noto cuts. Full Russian upper/lower alphabets including Ё/ё, basic English upper/lower alphabets and digits were checked independently.

Bitter includes ↑, → and ₽, but not ↗ or decorative circle/star/music glyphs. Noto includes ↑, →, ↗ and those pictograms, but not ₽. The owner-directed text cleanup removed the decorative symbols from the current catalogs; no fake glyph was added. CJK fallback/role selection remains runtime integration work owned separately.

A fresh CPU/Pillow specimen rendered directly from all five installed font files, including18px RU/ZH body samples, was opened with view_image. It showed distinct genuine weights, readable letters and no missing-glyph boxes. This accepts the font bytes and CPU specimens only; Unity import, atlas generation, actual UI layout and native Player pixels require their separate live checks. No Unity/Player/GPU process was launched by this worker.
