# F1 lift text-box localization candidate

These are deterministic edits on the exact current authored pixels, not a reconstruction of the whole lift artwork. Read four input PNGs already in Assets/Models/_CompressedTextures; source SHA256 guards reject a changed art revision. No Unity, Blender, GPU or network.

Requires Python, Pillow11.2.1, NumPy and the project's existing Onest/Noto fonts. Two CPU-thread environment limits are set before NumPy import.

```powershell
python generate.py --project '<Unity project>' --output '<staging output>'
```

Output inside Assets is refused. Eight exact expected PNG hashes are checked. Translation rectangles: marquee title(580,120)-(1810,250), subtitle(850,250)-(1510,320), dial label(930,505)-(1118,570). All pixels outside those boxes remain exactly original. The complete dial emission PNG is copied byte for byte because it has no Russian text. Numbers01–12, highlighted01, rules, frame, divider and all other artwork remain unchanged.

Inside text rectangles, smooth background is estimated from surrounding unprinted pixels using robust cubic surface fitting; measured retained background residual P99 is below1RGB level. Current text colors are sampled exactly. Marquee glow model is fitted to the current emission mask; best radius6 and mean absolute error below0.23RGB levels. This is a local background/glow estimate inside authorized text boxes, not an assertion that hidden original background pixels were recovered exactly. Root must review fresh in-game pixels before acceptance.

The EN and ZH variants translate the lobby title, tower subtitle and floor label. The exact strings used for this artwork are in [generate.py](generate.py). Original RU files are unchanged. Upper-floor dial textures are separate numeric-only faces and are never edited or selected by the new runtime rule.
