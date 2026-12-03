# V5 residual neck bands: read-only diagnosis

Source26b and frozen/runtime V5 were not edited. Root ran existing bounded sessions; this worker ran no Unity Editor. Root supplied `hero-v5-neck-live01` and actual wardrobe sharedMesh dump `hero-v5-headmesh-live01`. Four relevant original/gray/geometric/posed PNGs were opened by this worker.

## Actual import

`actual_unity_import_audit.json`: all12015 head vertices across7submeshes match frozen GLB positions, normals, UVs and triangles after the expected X reflection, winding reversal and V convention. Max normal/UV component difference is approximately3e-8; neck position component difference4.85e-9m. No imported zero normals. This excludes an importer-generated normal/UV corruption as the cause of the residual banding.

`source_export_audit.json`: source corner normals and UVs survive export. Head maximum normal-vector difference8.16e-5 (about.0047degrees), neck7.90e-5; UV difference at most2.98e-8. Exporter quantization is far smaller than the source's local normal jumps.

## Source normal field

The geometry's authored neck rings fit the intended smooth4harmonic surface with maximum radial residual.38–3.01micrometres. Yet adjacent same-ring front vertices only.10–.23mm apart have6–9degree normal jumps. Example at height1.44m: two vertices.199mm apart, angular separation.268degrees, source normals jump9.114degrees; smooth-surface normal changes.212degrees. At1.455m the jump is7.108degrees across.115mm, expected.140degrees. The broad ridges are removed but the irregular triangulation's area-weighted normal field still produces narrow shading strips.

Root A/B independently shows the remaining strips in original and neutral gray without normal maps/textures. This agrees with the measured source normal-field discontinuity. A future scoped candidate should derive continuous surface normals for the authored lower-neck rings and blend across the shared lower-head boundary, preserving geometry, UV, weights and materials. That candidate still needs fresh source and actual Unity pixels; none is silently substituted here.

## Invalid geometric-normal diagnostic

`geometric_threshold_audit.json` reproduces the transient A/B's normalization on actual exported geometry. It sums raw triangle area vectors then calls `Vector3.normalized`. The shipped Unity implementation zeros vectors of magnitude≤1e-5. This invalidates19neck normals and166head-skin normals (plus tiny eye primitives), although the vectors are nonzero and the faces valid.

`actual_normalize_receipt.json` executes the shipped UnityEngine.CoreModule Vector3 implementation in a bounded managed CPU console process, without launching Unity: a real neck area sum2.805e-6 becomes a zero normal with `.normalized`; explicit division by magnitude gives unit length. The black slit in that diagnostic is therefore an A/B implementation defect, not evidence that production V5 has a geometry hole. Do not adopt that temporary mesh. Future diagnostic normalization must explicitly check finite nonzero magnitude and divide safely, preferably modifying only the intended skin region.

## Wardrobe QA

The original V5 asynchronous wardrobe probe cached all child Renderer references immediately after appearance changes. Deferred Destroy() removed a cosmetic MeshRenderer before the first palette read. The exception names MeshRenderer and does not identify architecture. QA patch is in sibling `hero_runtime_v5_qa1`, leaving frozenV5 unchanged. It freshly resolves exactly33canonical skinned modules/39primitives per palette and asserts preserved hero/renderer/architecture identities,49bones/rest pose, actual cosmetic sockets and palette colors. Root reports wardrobe-live02PASS and completed exact-session exit; palette visual review remains root-owned.
