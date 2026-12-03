# Strict preflight route — diagnosis first

Current install is blocked by 51 dirty imported subassets. The old three-LOD V11d candidate also fails the LOD2 hem review. Neither whole-model nor installation acceptance is claimed.

The 51 objects are fifteen LOD0 materials and twelve meshes in each of the three LODs. Every dirty mesh was serialized by `State()` before `Dirty()` first ran, so the existing receipt cannot establish when those flags appeared. Matching file hashes do not prove dirty in-memory values are safe to discard.

1. In a fresh root-owned bounded Editor, open the exact clean Floor4_Security scene. Before the old preflight or Play Mode, evaluate `dirty_read_probe.cs`. This records initial flags, then flags immediately after reading bindposes and after EditorJsonUtility.ToJson. It requests no save, reimport or dirty reset.
2. If serialization/read operations demonstrably introduce flags, replace only that diagnostic serialization with an explicit read-only mesh signature (vertices, normals, UVs, colors, tangents, submeshes, bindposes and weights) and verify that the replacement leaves flags unchanged. Keep the installation dirty guard at zero. Do not ignore a dirty flag merely because the source file matches.
3. If materials or meshes are already dirty at initial load, retain their complete snapshots and compare against a controlled fresh import of the exact source bytes in a root-owned diagnostic session with rollback. That is a separate, explicit reimport step, not part of this read probe. Compare actual serialized property deltas and complete mesh arrays; foreign edits or unexplained deltas stop the route. No generalized material-normalization exception is prepared.
4. Only after a clean, evidenced baseline is available may the root use a refreshed sibling installer. If root authorizes an exact known normalization prelude, it must verify the exact per-object before-state, synchronously import the identical sources, verify exact clean signatures and then invoke the unchanged dirty-zero installer guard in the same evaluator call. No ClearDirty or SaveAssets bypass.
5. Before any install, V11e LOD2 must pass fresh hem/full/collar review; accepted LOD0/1 payloads stay identical. Build a new sibling package manifest referencing those exact three sources. The old V11d manifest remains frozen and must not silently acquire a new source hash.

At this checkpoint only the read-only diagnostic and V11e preview are ready. No clean-baseline reimport or installation has been performed by the worker, and no dirty-state allowance has been added.
