# F2 Continue early-check diagnosis

091447 is a failed QA check, not evidence that native Continue permanently lost inventory. Its two F2 Update rows had cash0/HP100; the old report did not record numeric weapon-mask or nested diagnostics. Root's end-of-frame screenshot displayed Save loaded.

The owning source sets F2 Playing in Floor2Director.ConfigureScene. GameStateManager.Start first yields null, then ApplyPendingLoad runs after Update. The old harness manually advanced its own IEnumerator in Update and compared on the frame before that native coroutine resumed. No runtime source fix was made.

The frozen f2_resume_lifecycle harness waits for the changed scene and native pending-load field to clear, then applies the unchanged strict floor/cash/weapon-mask/health/position comparison. It does not wait for expected values. Genuine084949 parent resumed successfully in092115 and native Pause Save produced a new genuine checkpoint. Root viewed save screenshot and reported native exit0 plus exact owner-state restoration. This proves an Editor resume segment, not standalone or completed F2.

JsonUtility omitted nested custom DTOs from the Pipeline-generated assembly, including existing stages/plans. receipt_json_v2 serializes public instance fields explicitly, with no properties or gameplay changes. Its CPU C# roundtrip passed.092556's pending resume observation now records pending=true with F2 defaults on frames7/8, then pending=false with exact restored state on frame9; every strict comparison is true. That confirms the early-check cadence. Full092556 acceptance remains PENDING_ROOT_FINAL until root confirms terminal run and restore.

Both source variants were copied byte-for-byte, with scoped -text attributes to preserve receipt hashes in Git. Saved-game bytes, screenshots, compiled outputs, QA snapshots and generated launch.cs are deliberately absent. Archive copies depend on external staging paths and must not be executed in place. No commit performed by this worker.
