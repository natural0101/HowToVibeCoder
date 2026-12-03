# World raster localization artwork sources

Editable, portable source for fourteen localized textures installed under Assets/Art/Decals. This folder contains no QA probes, screenshots, runtime binaries, saves, registry snapshots or build outputs.

- Six EN/ZH surfaces: Floor2 remote laptop, Floor2 sprint monitor, Floor4 biometric reader.
- Eight previously missing ZH surfaces: bug terminal, vending marquee/plaque/LCD/payment/push, Xerox control panel and printed pass.

`recipes.json` holds the exact authored drawing code, translations and source provenance hashes. The six new screens reuse their original procedural recipes; RU regeneration was pixel-identical to the scene-referenced originals. The eight F1 recipes reproduced their installed EN variants pixel-identically before adding ZH. Layout, colors, glyph positions, controls and non-text artwork remain from those recipes.

Run with Python and Pillow from any directory:

```text
python generate.py --project <Unity repository> --output <external staging directory>
```

When installed at this path, `--project` defaults to the repository root. Generation refuses an output inside Assets. Review results, then install through the existing guarded asset workflow. `expected-png-sha256.json` verifies exact PNG outputs; update it only after deliberate source changes and fresh visual review. Fonts are the existing Onest SemiBold/Regular and Noto Sans CJK SC Bold in Assets/Fonts. Xerox/bug recipes read their existing non-text compressed artwork from Assets/Models/_CompressedTextures; no external legacy paths are required.

ZH vending labels use 卢布 (rubles), because the chosen Noto font lacks the ₽ glyph. Currency and amounts remain unchanged. EN/RU existing textures are not regenerated or replaced by this script.

Runtime binding is intentionally separate: WorldSignLocalizer maps `Biometric status` → `review_biometric`, `Remote laptop embedded display` → `review_remote_lcd`, and `Embedded sprint display` → `review_sprint_display`; all three preserve the embedded RU original. Existing F1 rules load the added ZH filenames. Registry entries are maintained through the product's normal registry workflow.

F1 lift marquee/dial are not included: their current exact source revision still needs reconciliation. Do not silently substitute the older archived elevator artwork.
