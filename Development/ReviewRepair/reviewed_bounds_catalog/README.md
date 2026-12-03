# Reviewed skin envelopes

Root-only staged integration. All source compilations passed; nothing applied by preparer.

1. apply_catalog.py --apply outside Play, wait compile. 5 existing sources plus2 new helper/guard sources.
2. Export ModelReviewImportSettings.ExportReviewedBoundsCatalog() via external Pipeline eval. It uses current Preview plan, verifies exact source/meta and every sampled clip receipt, verifies actual contract is unchanged, unions imported plus sampled root-bone-local bounds, expands by min20mm per side or4% of full extent, then replays ALL same sampled poses with candidate bounds. Writes Resources catalog only after all eligible animated models pass. Hero with0clips/unknown/error statuses are excluded and preserved.
3. Rebuild F1/F2/F3/F4. Common RuntimeModelLoader, Floor1AAAUpgradeIngestor, CharacterAnimationBuilder and NativeLOD setup apply the catalog's serialized localBounds before toggling offscreenfalse. NativeLOD applies while native bone paths still exist, then verified existing remap preserves the same root-bone rest frame.
4. Capture model/scene facts and physically view animated characters near camera frustum margins; exact standalone check still required. Bake sampled pass is not proof of arbitrary future procedural animation.

Catalog holds exact prefab and mesh references, renderer/rootBone paths, bone counts, source/clip/controller hashes, pose counts and reviewedUTC. Editor application and build guard reject stale evidence; runtime checks mesh/hierarchy before any culling mutation. No imported GLB/.meta modifications; no raw asset serialization edits or unconditional offscreen disable. Missing runtime catalog preserves original policy; build guard requires catalog. Exporting catalog is explicit and reviewable.

The catalog is production culling data, not a QA driver. Importer metadata has no custom bounds field in glTFast6.21, so instance-local native SkinnedMeshRenderer.localBounds is the supported application point. Exact same resource is used by scene builders and runtime spawns.

Current prerequisite plan: Logs/model-review/import-settings/plan.json01:18:53,0coordinateerrors/9actualboundsfail/8pass/HeroREST_ONLY. Do not run old ModelReviewImportSettings.Apply after export without regenerating catalog, because imported meta receipts intentionally invalidate on setting changes.
