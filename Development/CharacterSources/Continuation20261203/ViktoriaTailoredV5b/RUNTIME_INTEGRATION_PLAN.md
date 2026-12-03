# Viktoria v5b runtime integration plan — no installation performed

## Observed loading path

`UpperFloorSceneBuilder.Character` loads `Assets/Models/Floor4_Characters/f4_hr_viktoria.glb` through `AssetDatabase.LoadAssetAtPath`, instantiates its prefab, attaches imported Idle, fits actual geometry and attaches native LOD. `Gameplay4` places Viktoria at (-13, 0, 15), yaw 180, height 1.76 m. `Floor4_Security.unity` currently serializes this imported prefab with GUID `2c3c0d887cba344419b14c874dccde36` and instance ID 615672639. It also contains many transform overrides targeting the old imported hierarchy.

This is scene-baked content. `GameAssetRegistryBuilder.IsRuntimeModelIncluded` returns false for `Floor4_Characters`; the live registry has no `f4_hr_viktoria` entry. **No registry entry replacement or whitelist expansion is required.** Adding one would change startup residency without solving scene binding. `RuntimeModelLoader` supports registry/Resources/disk fallback, but the inspected Viktoria creation path does not use it.

The live original GLB contains 233813 triangles, one mesh/material, 22 joints and an `Idle` animation. Each candidate has 29 meshes, 15 materials, 49 joints and **zero GLB animations**. The different hierarchy means preserving the GLB GUID alone does not preserve old subasset file IDs, transform overrides or animation bindings. Exact inspected file hashes and node names are recorded in `RUNTIME_INSPECTION.json`.

## Prerequisites before root imports

1. Keep this archive immutable. Create a separate integration candidate for any animation/export change and obtain new hashes and visual receipts for affected results.
2. Inspect the editable v5b rig action, export or author a looping Idle on its actual 49-bone hierarchy, then verify every animation channel targets that hierarchy. Retargeting the old 22-bone Idle requires explicit mapping and rest-frame validation; copying the old controller is insufficient. Verify hands, head/neck, shoulders and clothing through the full loop, not just the accepted static deform pose. Do not claim that existing archived GLBs include the Blender action.
3. Root must visually review LOD1 and LOD2 at their intended screen sizes before enabling them. Preserve faces/hair and garment silhouette. Current v5b LOD0 deformation pass does not extend to far LODs or all angles.

## Scoped replacement

1. Root snapshots user settings/saves, backs up the exact canonical GLB/meta, affected F4 scene and generated Viktoria animation assets, and records Git/source hashes. Use the bounded Unity launcher and existing resource limits. Do not launch an Editor from a worker.
2. Reuse canonical `f4_hr_viktoria.glb` path and its existing `.meta` GUID/import policy. Preserve the glTFast importer settings unless a separately evidenced issue requires changing them. Place the validated derived far LODs at `f4_hr_viktoria_lod1.glb` and `f4_hr_viktoria_lod2.glb`, with new unique metas. Raw/full-quality/rejected assets stay outside Assets.
3. Reimport and inspect generated subassets. Replace only the named Viktoria visual instance in the open F4 scene, recording its parent/sibling index and current transform first. Do not rebuild the whole floor through `Gameplay4`, which would duplicate/rewrite stations and props. Recreate visual instance from the new imported prefab so stale old-hierarchy overrides do not survive. Fit actual posed geometry to the saved placement and 1.76 m, including grounded shoes. Preserve the surrounding lecterns and signs.
4. Attach the newly validated Idle through `CharacterAnimationBuilder.AttachLoopingIdle`. It regenerates the canonical GUID-derived clip/controller under `Assets/Generated/CharacterAnimation`, strips root transform curves and disables root motion. Confirm its imported clip exists and every binding resolves. The method can return false for missing Idle, or preserve an independently authored controller; inspect the actual result rather than treating a call as success.
5. Add a scoped three-level LOD assembly. The current `AttachNativeLod` supports only `_lod1.glb`, with two levels at .18/0 and no crossfade; dropping `_lod2.glb` beside it does not install a third level. Either extend that builder with a backward-compatible optional LOD2 branch, or use a Viktoria-specific installer. Preserve current two-level behavior for other NPCs. Validate every skin's weights, rest frames, bindposes, root bone and unique bone mapping against LOD0 before committing any changes. Rebind all lower skins to the single LOD0 rig, remove only unused duplicate skeleton/animation objects, then create the final LODGroup. Do not animate three rigs independently. Select thresholds from actual game camera tests; do not silently certify the existing .18 threshold for this new model.
6. Candidate LOD UV/material schemas come from the same source, without independent unwrap/rebake. Share materials only after verifying corresponding imported shader settings, texture identities, UV use and per-module assignments. Reuse by exact identity, not fuzzy material-name matching. Preserve opaque single-sided clothing; no double-sided workaround for tears. Confirm mipmaps, Windows texture compression and actual texture residency; file size is not VRAM. Keep face/hair material choices unchanged unless a fresh Unity defect is demonstrated.

## Interaction invariants

`S4` creates separate trigger objects. Briefing is at (-13, 0, 14.6), LeakIntake at (-14.4, 0, 12.7), EvidenceReplay at (-11.6, 0, 12.7). Preserve their `Floor4Station` kinds, indices, collider sizes/centres, transforms and scene references. `Floor4Director` owns briefing, evidence, archive verdict and exit progression independently of the visible model. Do not attach new physics blockers to Viktoria or move the stations to fit a mesh. Verify the briefing prompt, evidence decision and post-boss verdict interaction on the same saved scene.

## Root-only acceptance and rollback

- Inspect fresh Unity front/profile/gameplay and neck/shoulder deformation after the last export/import/material edit. Check the small collar step-edge highlights in actual lighting; change them only if visibly defective there.
- Sample the complete Idle and force each LOD at matching screen coverage. Verify stable feet/scale, no missing modules, no animation reset, no transition pop or doubled renderers, valid renderer bounds and a single driving rig. Inspect console and scene YAML diff; unrelated material/light migrations are not accepted automatically.
- Reopen the saved scene, verify registry remains unchanged and check the same interaction route. Build the exact Windows executable and verify these visuals, transitions and interactions there. Record performance/residency separately; 29 modular renderers and 15 materials need measurement despite fewer triangles.
- Restore exact saved preferences/saves after the bounded session and verify restoration receipt. If import/rig/scene verification fails, restore backed-up canonical bytes/meta, generated animation and the scoped scene state, then reopen. Do not roll back unrelated concurrent work.

Status remains `LOD0_CANDIDATE_DEFORM_PASS_UNITY_PENDING` until these gates provide new evidence. This plan has not modified Assets, registry, scene or build outputs.
