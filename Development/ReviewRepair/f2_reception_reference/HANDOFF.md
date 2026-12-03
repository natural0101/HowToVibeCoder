# F2 reception: Taxelle reference staging

Status: five atomic CAD assets and a scoped scene preview helper prepared. No project files changed, no Unity/GPU/render launched. Visual acceptance belongs to root after integration. Shotgun v5 remains frozen.

The exact owner photo and current reception screenshot were inspected. The composition uses the existing solid south wall (z=4), because the north/east/west room boundaries are glazed. No new blind wall is introduced. Felt is saturated raspberry #A30E42, solid surface #E6E0D6, pale oak #C8B99D, dark reveals #242828. The reference chair remains a separate atomic asset supplied by root/cloud.

## Assets

`assets/` contains individual GLB and editable Blender source for:
- `f2_taxelle_felt_arch`: 2.15 m wide, 3.25 m high, 39 mm deep, milled complementary nested-arch flutes.
- `f2_taxelle_reception_counter`: single continuous curved U shell and rounded countertop; 3.44 m wide, 1.25 m deep, top 1.095 m. Open staff side, real lower worktop/drawers.
- `f2_taxelle_side_table`: 490 x 410 mm oval, 555 mm high, thin stem and weighted oval base.
- `f2_taxelle_document_cabinet`: existing 2.45 m width, top exactly 1.025 m, 2.19 m overall, closed lower doors and actual upper folders/paper stacks.
- `f2_taxelle_floor_lamp`: 1.66 m, thin stem, spun shallow dish, warm opal lens.

All GLBs have one mesh renderer each, material submeshes, embedded PBR images, physical UVs and backface culling. Closed topology passes before export and after exported GLB seam welding. `asset_audit.json` and `export_inspection.json` contain the measurements. The original component-based .blend sources are retained for editing.

## Placement, Unity world metres

| Object | Position | Yaw |
| --- | --- | --- |
| Counter | (-12, 0, 10) | 180 |
| Felt arch | (-7.3, .025, 4.13) | 0 |
| Document cabinet A | (-13, 0, 4.48) | 0 |
| Document cabinet B | (-10.4, 0, 4.48) | 0 |
| Oval table | (-7.3, .020, 5.45) | 0 |
| Floor lamp | (-8.85, .020, 4.65) | 0 |
| Left chair anchor | (-8.1, 0, 5.10) | 12 |
| Right chair anchor | (-6.5, 0, 5.10) | -12 |

The seating footprint finishes before z=5.8; the 7.2..8.7 south approach band stays clear. Existing east/west portals at x=-4/-16,z=10 and north portal at x=-9,z=18 are untouched. Root must run live navigation acceptance after visual approval.

## Scoped root integration

Import only the five GLBs to `Assets/Models/Floor2_Taxelle/`; put `Floor2TaxelleReceptionPreview.cs` in an Editor source folder. After Unity compilation, with Floor2_HR already loaded, invoke:

`HowToVibeCoder.Editor.Floor2TaxelleReceptionPreview.Preview("Assets/Models/.../approved_chair.glb")`

Without a chair path, the helper makes an explicitly incomplete architectural preview with two empty anchors. It does not substitute cubes, sofas or toruses. The chair must already have correct human-scale metres and face local +Z; no silent normalization is applied.

The helper preflights exact existing objects and stations before its first mutation; it uses one Undo group and rolls back on exceptions. It never saves/rebuilds/opens scenes or rebuilds registry. It hides only the matched old desk/storage renderers, retaining original desk/storage collisions. It disables only the matched old sofa, low table, tabletop paperwork and laptop at (-5.05..-6.55,13). It preserves all quest-station positions/IDs/kinds and Alisa (-12,0,11.6).

Retained LunTerminal (-13.25,1.095,9.82), folders (-12.72,1.095,9.58), and desk lamp (-11.25,1.095,9.85) were ray-checked against the exported new countertop. They remain supported at 1.095 m. The existing Alisa nameplate moves 280 mm back from z=9.25 to z=9.53 to sit on the new top; its text is untouched. Its new support plane was also checked.

## Remaining root acceptance

Preview helper is source-reviewed, not Unity-compiled by this agent. Render the complete scene from the east doorway looking southwest and from near (-11,1.65,7.3) looking toward the felt/seating wall. Verify chair shape/contact, counter shading, Raspberry felt saturation under actual lighting, no floating signage/props, preserved briefing/intake interaction and open door routes. No success claim replaces those visual/live checks.

Source generation: `run_cpu.ps1 -Script generate.py`; exported inspection: `run_cpu.ps1 -Script inspect_kit.py`. Both are bounded to CPU2 and 120 seconds. Geometry generation observed about 5 seconds; inspection about 3 seconds. No render API is present.
