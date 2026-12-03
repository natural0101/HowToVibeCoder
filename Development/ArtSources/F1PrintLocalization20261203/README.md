# F1 embedded print localization source

Editable source for the physical option poster, both whiteboard faces and its four sticky notes. Six EN/ZH textures target three exact material names: `Poster_EditorialPrint`, `PorcelainBoard`, `StickyNotes`. Russian textures and model geometry remain original.

`recipes.json` holds the extracted exact original drawing functions and their provenance hashes. The poster's source PowerShell recipe regenerates the currently used Russian texture pixel for pixel. The whiteboard and sticky source atlas PNGs also match the current GLB textures pixel for pixel. Translation maps live in `translations.json`.

Generator preserves all drawing calls, dimensions, atlas placement, diagrams, markers, paper, doodles and poster illustration. Text is fitted into existing areas. English handwriting keeps the existing Windows Segoe Print family; Chinese uses the project's Noto Sans CJK. Poster text uses Georgia/Arial/Consolas on Windows and Noto in Chinese. Decorative dot separators from the original Russian footer are omitted from localized text.

Requires Windows, Python and Pillow 11.2.1, the Windows fonts above, and the project's NotoSansCJKsc-Bold.otf. No Blender, Unity, GPU or network.

```powershell
python generate.py --project '<Unity project>' --output '<new staging output>'
```

Output inside Assets is refused. The command creates six PNGs plus a text-layout receipt; expected SHA256 values are enforced. The default project location works when this folder is installed under Development/ArtSources. Font or Pillow version changes can alter pixels; do not silently update expected hashes.

Source files only: this folder contains no generated PNGs, QA code, compiled binaries, snapshots or runtime descriptors. In-game material and screenshot acceptance is separate from texture generation.
