# Viktoria V7b: zero-origin Idle derivation

This separate archive preserves the corrected 0–3-second GLB, deterministic timing-only derivation, future exporter patch, full root import regression evidence and prepared V4 installer/recovery sources. It does not replace or rewrite the frozen V7b archive.

Only animation input timestamps and their min/max bounds changed. Geometry, skin, materials/textures and all animation output sample bytes match the frozen source. The original source blend and unchanged lower neutral LODs are referenced by exact SHA in ARCHIVE_RECEIPT.json rather than duplicated.

Root reproduced original3.0416667-second clip failure and corrected3-second looping pass with no persistent changes. Root installed and reloaded the visual:3 LODs×29 modules,49 shared bones,3-second Idle;12 installed-file hashes passed after Editor exit. Visual review remains pending: front/profile are fresh, full front is occluded by the real lectern; hem/collar details need diagnosis. Native LOD switching and standalone are separate pending gates. Files in InstallerV4 are provenance copies; root runs the staging package with its bounded launcher and mandatory closed-Editor recovery.
