# Development snapshot, 2026-12-03

The playable Unity project is at the repository root. ReviewRepair preserves source generators, repair scripts, diagnostic receipts and acceptance records from the working directory. LegacyAssetSources preserves changes from the previous source checkout without replacing the Unity project or rewriting its history.

This is a work-in-progress source synchronization, not a release or a declaration of visual acceptance. Candidate character models and diagnostic scripts are not automatically installed in the game. In particular modular Hero grip and Viktoria face/hair work still require visual acceptance; the F4 wall cassette is a preview candidate. Existing receipts may refer to local evidence images intentionally excluded from Git.

Current validation: Runtime and Editor offline C# compilation pass. Live Editor checks for the frame budget, coffee placement, Lun passage and F4 header are documented in ReviewRepair. Fresh standalone campaign verification remains required.

Resource limits: no unattended GPU jobs. Root QA sessions are bounded to 180 seconds and 20 FPS; CPU-only asset checks use two threads and a timeout. Local saves, QA session-state pickle, credentials, caches, temporary backups and rendered evidence are excluded.

Scripts retain their original local paths for traceability and may need path configuration on another machine. Read the corresponding handoff before running any installer or scene mutation.
