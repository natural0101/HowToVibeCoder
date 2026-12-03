# V5 QA-only sibling patch

No source/Assets/frozenV5 changes. Exact installedV5 guards copied from candidate_manifest. Wardrobe avoids retaining deferred-destroy cosmetic renderers across frames, while adding canonical hero/renderer identity, architecture, topology, pose and current accessory-socket assertions. No null-skip or palette-guard weakening.

Root command: `python hero_runtime_v5_qa1/run_review_phase.py wardrobe --run-id hero-v5-wardrobe-live02` from hero_modular. Root already reports this runPASS; do not overwrite its evidence.

Additional `headmesh` phase is a read-only actual sharedMesh dump, used in the existing root-owned bounded session. It creates only TEMP JSON, with primitive position/normal/UV/index arrays. All7phase snippets CPU compiled. Worker never launches Unity.
