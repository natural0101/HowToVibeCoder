# Hero garment25 and rigid torso hardware

Frozen editable source and runtime candidate. Root reviewed R9 plus45 pixels after max4-weight consolidation; prior R8 front/plus45 pocket and R7 plus/minus45 torso/rigid prototype views passed scoped review. This is not Unity or standalone acceptance.

The runtime model is neutral, skeletal,49bones/33modules/39primitives. Profile v2 adds9export-matched support vertices. Three rigid MeshRenderers reuse original neutral button meshes while original SkinnedMeshRenderers remain disabled and intact for rollback. Bone paths compute root-local skin points, with no per-frame mesh bake. Materials and LOD references follow lifecycle changes. Previous grip profile,36arm rotations, mount and release behavior remain unchanged.

Cloth neck UV/texture, shared broad torso field, physical2mm pocket welts and button seating are source corrections. Analytic cloth intersections: zero nonadjacent self-crossings and zero cuff/jacket crossings in11tested states. Hidden non-cuff underlap/inner-bend intersections remain. Source max4 consolidation preserves reviewed shotgun/spine poses below0.3micrometres; an artificial25degree thigh rotation changes lower cloth up to19mm. Current remote avatar does not animate those bones. Artificial Chest45+Spine20 combined65degree bend can bury a button edge; not claimed accepted. Actual active-shotgun controller restores Spine and clamps Chest±45.

Source scripts retain provenance to staging review revisions. Final .blend is the editable canonical source. Intermediate frozen stages remain in external staging; previous HeroGarment20Grip19 archive is retained. No QA screenshots, user saves or preferences are archived here.

Root must install model/config/driver/new follower+meta atomically with Unity closed, refresh registry, run hardware, wardrobe and runtime acceptance with fresh pixels, then exact Windows build checks. No releases authorized.
