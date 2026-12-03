# Model audit handoff (staging only)

Five C# candidates; no model, scene, importer or live source has been changed by this handoff. Root owns all Unity runs and integration. `manifest.json` guards exact source and original live hashes. `python apply_manifest.py` validates only; root can explicitly run `python apply_manifest.py --apply` after stopping conflicting imports/edits. It backs up and reads back source copies. Do not rerun prepare_model_stage.py after manual validator edits.

## Root integration order

1. Integrate the visual agent's model/LOD files and these five source candidates. The two existing sources remove only forced `updateWhenOffscreen=true`; no forced false is substituted. They retain imported policy.
2. Let Unity import and compile. Run `HowToVibeCoder.Editor.ModelReviewValidator.CaptureAssets()` for actual current imported texture formats, meshes and skin facts. Review missing prefabs explicitly: DefaultImporter `.meta` alone does not establish whether the runtime registry, Resources or glTFast fallback is actually used.
3. Outside Play Mode call `HowToVibeCoder.Editor.ModelReviewImportSettings.Preview()`. Read `Logs/model-review/import-settings/plan.json`. It records hashes of all affected assets/meta and sampled animation evidence. Temporary instances go directly into an isolated preview scene. No imported/live object is modified during Preview.
4. Call `HowToVibeCoder.Editor.ModelReviewImportSettings.Apply()` to raise supported GLB/external TextureImporter anisotropy to at least 4 and disable offscreen skinning only for models whose imported bounds contain the sampled rest/compatible animation poses. Unsafe/unknown/no-animation skins preserve their setting and remain explicit unresolved observations. It backs up meta, verifies hashes before any mutation, uses serialized API + SaveAndReimport, rereads actual renderers/textures and repeats bounds sampling after import. There is no global PASS while unresolved observations remain.
5. Rebuild saved scenes to replace already serialized renderer settings. Run `HowToVibeCoder.Editor.ModelReviewValidator.Run()` outside Play Mode. It audits four scenes additively without saving; already loaded scenes are audited in their current in-memory state. Active scene is restored.
6. During the real run call `HowToVibeCoder.Editor.ModelReviewValidator.CaptureLoadedScene()` for runtime-generated hands/weapons, actual scene meshes, bones, weights, LOD membership and textures. Renderer rows include full mesh/skin metrics, including inactive objects. Actual deformation appearance, culling correctness under procedural motion, LOD transitions and performance still need root/visual live checks.

## Measurement semantics

- Reports use actual Unity objects: mesh index counts/topologies, bone-weight buffers, material raster-cull properties, texture dimensions/mips/graphicsFormat/aniso and LODGroup.GetLODs.
- Texture dedup is by Unity object identity. Profiler runtime bytes and GPU format/mip payload are separate; GPU payload excludes allocation/residency/driver overhead. Unknown texture formats/dimensions explicitly fail budget verification instead of passing as zero.
- Budgets use actual format; they are not BC7 estimates. Embedded RGBA32 can be four times BC7. Visual's 1024 albedo +512 normal atlas is about 1.67 MiB BC7 but 6.67 MiB RGBA32 with mipmaps. Do not claim a 2 MiB runtime budget from Blender estimates.
- LOD checks cover missing membership, one-level high-poly groups, invalid/non-descending thresholds, empty renderer lists, <=60k LOD1, <=.18 first switch and <=6 MiB incremental LOD1 textures.
- Historical REMOVE_UNUSED decisions produce dependency evidence and warnings, not deletion. char_hr_veronika/legacy viseme builder/runtime fallbacks must be retained unless source/dependency review establishes otherwise.
- Bounds sampling is finite evidence, not proof for arbitrary procedural animation. All compatible transform clips and their key/midpoint plus 17 uniform samples are tested without silently limiting coverage; Preview may take time on large animation libraries.

## Offline validation

`python -X utf8 compile_staged.py` uses bundled Roslyn and actual project references; Runtime and Editor compilation passed. This does not launch Unity or prove import/runtime success.
