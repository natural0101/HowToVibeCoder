# Task lighting refinement — staging only

Inspected density2 F3 trading, F4 polygraph and archive screenshots personally. Checked current saved scene Light components and both postprocess profiles. F3 exposure is +0.1 EV/contrast12, F4 +0.2 EV/contrast5. Pipeline additional lights are per-pixel, renderer Forward+. None of those shared settings changes.

The current light origins were already below their slabs: archive3.22 versus lower CAD plane3.339, polygraph3.13 versus3.239. The main archive defect is direction: lights aimed straight down at z=-13, while the visible cabinet fronts lie near z=-8.63/-17.13 and face +Z. They sit outside the useful cone and on the wrong side of the light for their normal. Lowering the origin alone cannot fix that.

## Proposed source changes

- Trading keeps nine spots; outer six move 80mm below the nearest actual imported luminous-strip submesh and aim at paired desk groups. The cone narrows from80 to62 degrees; outer intensity20->28. Three middle spots retain X=-15 and intensity20 for the existing shadow selection, with a tighter task pool.
- Archive gets slanted front illumination from the front side of both cabinet rows, plus two warm pools over evidence workbenches. Existing local ceiling tiles use their integral fixtures in all three rows, adding six lamps within this workroom; no furniture changes. GPU/global ceiling fixture count stays unchanged.
- Both polygraph desks get their own nearby fixture pool (16 intensity,70 degrees). The obsolete two broad negative-Z security workspace fills are replaced by those aimed tasks. Briefing face keys aim at face height with moderate intensity increase and narrower cones.
- Two low-intensity local ceiling-return spots model tabletop bounce in the workrooms. Generic F4 ceiling fill6->3 preserves dark surrounding zones instead of washing the entire room. Exposure, ambient colors, fog and postprocessing remain unchanged.
- Actual diffuser geometry is read from the imported Mesh submesh bounds and material identity during generation. Bounds must be thin, luminous fixtures must exist at the required room height, and fixture/target distance must be <=4m. This avoids guessed Blender node names and puts light origins below the actual luminous face.
- Root-owned SceneShadowBudget.cs is untouched. Its four shadow keys per floor retain names/selection coordinates. No new point-light shadows.

## Handoff

Run `python -X utf8 apply_lighting.py` for dry-run. After the current input playthrough is finished, root can run with `--apply`; every unique context is checked before any write, only12 targeted replacements in two current source files are made, other live edits are preserved, and backup/readback is performed.

Offline Runtime+Editor Roslyn PASS against current live sources plus the two staged candidates. No Unity or live source was changed here. Root should rebuild F3/F4 and inspect same-position trading/polygraph/archive and briefing-face captures. This proposal is not a claimed >=4/5 visual result until those frames are seen.
