# Reconciliation of the original 28 findings — 2026-12-03

This is an evidence ledger, not release acceptance. Original source: `D:/Codex/2026-11-30/x20/outputs/independent_review/review_20261201_0215/{findings.json,asset_matrix.csv,repair_plan.md}`. All28IDs and34matrix rows were read. The JSON uses **AUD-001**; repair_plan abbreviates it AUD-01. No finding is marked fully closed here.

## Latest verified deltas — 2026-12-03

### Subsequent native campaign evidence

- GP-006: genuine saved/continued campaign now reached F4 through real F1, F2 and F3 boss defeats and lift transitions. Latest successful parent105110 has F4 Briefed=true, AuditMask=7, cash5375 and HP80. `Work/continuation_campaign/receipts/f4_arrival_104714/` proves F3 boss/cryovalves/arrival; `receipts/f4_audit_105110/` proves the partial F4 audit. F4 objectives, boss and finale remain unverified. Run105708 failed during QA startup before driver installation and is not a checkpoint.
- GP-003: actual F2 station E/H/E/E probe101002 proved refusal during active combat, with unchanged station health/charge counts and visible feedback. F3/F4 and standalone remain open. See `Work/continuation_campaign/receipts/healing_f2_101002/`.
- Character scope: the new modular Hero is a working-tree integration whose pose-driver logic passed504frames/12exit states; the model is visually rejected for garment intersections. New garment and pose revisions remain staged. Viktoria V7b installation was rolled back; separate live import probes proved the original animation offset and corrected0–3second candidate. Neither new character has standalone acceptance.
- The clipped temporary cabin floor indicator is separate from the11permanent ENV-01 signs. Actual facade geometry proves the occlusion; a one-coordinate source correction is applied locally, pending fresh1080/720 native-lift pixels and standalone. No ENV-01 blanket closure.

The earlier bullet points and tables below retain their dated scope; these newer receipts supersede their campaign counts and candidate versions, without closing unrelated gates.

- UI: canonical light/sticker styling and Russo One/Onest typography reached the exact installed Windows player. Main Menu pixels and Play callback passed; all-menu native navigation is still unproven. Editor interaction evidence covers pause/settings/wardrobe returns, explicit knockout recovery and preserved IP inputs across languages. See `Work/menu_unification/latest_build_receipt.json` and related installed-player receipts.
- ENV-03: clean cloud chair v9 is now installed at both F2 reception anchors. Three independent atlases/materials retained, three close LOD views and near/distant views inspected in Unity; reopened scene verified after unrelated serialization cleanup. Existing colliders retained. Exact standalone acceptance remains open; current installer predates these chairs. See `Work/cloud_chair_unity/root_review.json`.
- GP-006: genuine hash-linked native Continue chain reached earned keycard, repaired elevator and active F1 boss. Latest successful checkpoint is run080516, cash75, HP77, boss not defeated. Run081053 failed honestly after18seconds: harness issued no movement because each desired step intersected the boss collider. A subsequent paused read-only probe confirmed capsule hits0.483/0.348/0.301m and free sideways paths; this is a harness navigation correction, not evidence to nerf the game. No F2–F4 campaign claim.
- MOD-06/MOD-08/MOD-09: modular Viktoria tailored v4 remains staged (distinct from the earlier rejected assembled v4). Neckline improved in root front/profile views; jacket collar/hair seam/deformation remain open. Hero authored Suit3 v10 has clean partial garment views, but grip is rejected; full-shirt v11/v12 regressions remain staged and are not installed. No character finding closed.

The tables below retain original requirement scope; newer evidence above supersedes dated counts and candidate descriptions without closing unrelated gates.

Owning-source audit: `D:/Codex/2026-11-30/x20/work/review_repair/continuation_campaign/current_audit.json`. It records hashes of current runtime files,34GLB paths, scenes, and six existing regression reports. Source-only checks do not prove pixels, imported memory, frustum behavior or a player build. Historical report hashes match; historical reports do not contain source fingerprints sufficient to prove every current code path unchanged.

## Campaign and interaction checks

| ID | Current source and evidence | Required remaining acceptance |
|---|---|---|
| GP-001 P0 | `Floor4Director.CompleteFloor` now gates boss/verdict, saves and sets Victory; first completion alone invokes OnCompleted. `Floor4Station.Exit` uses LunEmergencyExitPresentation with actual door geometry and cabin passage. Local native-passage report20261203: PASS9, one completion, no runtime errors; explicitly prerequisite fixture, not campaign. | Fresh exact-build finale, authored-save readback, usable Main Menu button; complete genuine campaign provenance. |
| GP-002 P1 | F3 Initialize/Park hides VisualRoot below shaft, entrance reveals after opening; F4 Initialize places boss at UpperAnchor before BeginEncounter. Existing Department regression172 covers continuity and reload. | Fresh before/intro frames F3/F4 from current scenes/build, no visible teleport/pop. |
| GP-003 P1 | F2/F3/F4 coffee stations guard BossActive before health/charge refill. Existing fixture172 exercises before/during/after/reload. Design permits leaving arena but removes infinite station refill. | Real E at each station while respective boss active; health/charges unchanged, feedback visible, exact build. |
| GP-004 P2 | Max Park deactivates VisualRoot. Shared DepartmentBossPresentation stops animation/lights/colliders and animates76° fall over1.2seconds. Fixture172 checks lifecycle and restored defeat states. | Current boss death views and precombat Max skinning/profile; collider/animation fixture alone does not accept visual fall. |
| GP-005 P2 | Directors now issue banners for premature verdict/exit, rather than silent return; fixture172 covers gate feedback. | Actual ray-selected E before completion F2/F3/F4 and visible banners in exact build. |
| GP-006 P2 | Distinct F2 employee/archive/interview, F3 fuse/power/ordered cooling/feed, F4 audit evidence/keys/laser objectives are owning code. Upper-floor upgrade terminals exist and block during combat. All9retained input reports ended on F1; none proves full campaign. | Genuine progression1→2→3→4, upper-floor spending and distinct mechanics; final native passage. |

No new runtime patch is proposed for GP001–005 solely from the old review: their original roots have already been addressed in owning code. Test the actual current behavior before replacing it.

## Environment and interface checks

| ID | Current source and evidence | Required remaining acceptance |
|---|---|---|
| ENV-01 P1 | Signage builders changed; signs_portal_v3 receipt explicitly PARTIAL. Later interior_fill_v4 receipt also PARTIAL and contains unresolved signs/ceiling angles. | Each of original11clearance/glyph defects must have current1080p view; generic mechanical PASS is insufficient. |
| ENV-02 P1 | Floor1SceneBuilder no longer contains PrimitiveType.Quad for lore monitors. Remaining SceneFixesUtility line620 quad is named ContactShadowAO, mounted flat under props, not a pasted display: do not remove it on a grep-only diagnosis. F4 prop work exists. | Fresh ServerRack, polygraph and Viktoria lectern closeups; preserve physical CAD screens. |
| ENV-03 P1 | F2 Taxelle fitout and plant diversity are installed; latest reception receipt is local improvement. F4 wall cassette remains one-instance candidate; F2 black triangle remains unresolved in handoff. | Root-cause isolation of F2 triangle, current F3/F4 fitout/light/portal corrections, full key-zone scorecard≥4/5 and fresh standalone views. |
| FPS-01 P1 | Separate viewmodel/wall handling and earlier captures exist. Shotgunv5 is staged static pose, not installed runtime rig. | All5weapons at60/74/95FOV,16:9/16:10, near wall; sleeves/grips/hotbar clearance after final asset changes. |
| UI-01 P1 | Shared PlayerLookPreferences supplies finite/clamped60–105FOV/.3–8sensitivity and unconditional storage. Existing look report PASS118; historical report hash matches. | Verify changed dependent UI only where source drift requires; with/without player and restart persistence remain original scope. Do not equate repeated compile to slider behavior. |
| UI-02 P2 | Secondary shell work integrated previously. Latest WeaponDockReview checks a different surface:1080/720, owned/empty/carry/pause states in Editor. It does not certify MainMenu→Pause→Settings→Wardrobe. | Fresh theme transitions at1080/720 with canonical menu retained; latest dock in exact build. |
| LOC-01 P1 | New read-only audit scans actual75runtime files and actual config:536literal Russian keys,1884ZHentries,0missing. Old audit_live_keys shadows owning paths with staging and is not sufficient by itself. | Actual ZH signs/UI across4floors, no unsupported glyph/fallback; static completeness is only one part. |
| LOC-02 P2 | Current literal scan has no missing translations. Earlier localization audit reported no manualLatinReview errors; price/leak scope is not exhausted by key existence. | Check original Cloud Entropic Max/TOWER leaks and rare-frog price against current config/display, not only dictionary coverage. |
| AUD-001 P2 | Owning StudioAudioSystem uses pooled2D sources, finite volume guards, gameplay pause and persistent audio owner; historical playback report PASS42 with exact receipt hash. | Preserve unaffected passing playback evidence; review current source drift and final listening/scene transition only where changed. Do not rerun broad suite without new risk. |

## Models, LOD and performance checks

| ID | Current source and evidence | Required remaining acceptance |
|---|---|---|
| MOD-01 P1 | Current cat GLB72,291tris,1skin,opaque materials. Multiple staged repair/deform audits exist. | Match current hash to accepted candidate; fresh45°stride/arm views proving tail, vest and whiskers. Counts do not prove weights. |
| MOD-02 P1 | Current design-lead239,930tris,1skin. Staged trousers/volume audits exist. | Exact imported trousers/skin/hair deformations and active scene LOD. |
| MOD-03 P1 | Source GLBs may reference external texture assets after optimization; naive embedded-image sum is not GPU budget. Earlier compression evidence is scoped, older imported aggregate failed/stale. | Actual imported F2 character GPU payload≤100MiB BC7, no duplicate incompatible LOD atlas; include latest assets. |
| MOD-04 P1 | Serialized LODGroup counts: F1=0,F2=13,F3=2,F4=0. F2 has10plant groups, so13is not evidence of≥5character groups. Matrix GLB meta entries still report skinUpdateWhenOffscreen1; runtime policy may override and must be inspected. | Final runtime character LOD counts/bounds and frustum animation; missing F1/F4 serialized groups cannot be assumed supplied by candidates. Profile offscreen skinning. |
| MOD-05 P1 | Installed Leviathan243,079tris; improved model/LOD candidates and previous21.333MiB imported compression receipt exist. | Current joints/visor/topology and finalLOD/bounds; verify imported≤22MiB against exact hash. |
| MOD-06 P1 | Current canonical Viktoria233,813tris; v4modularhair candidate remains separate pending root front/profile acceptance. | Install only accepted rig-preserving candidate, fresh eyes/lips/skin and hair profile in Unity/build. |
| MOD-07 P2 | Coach74,346,remote238,022,Max235,028,Warden78,644tris; repair/reheat evidence exists outside Assets. | Match exact imported hashes;4current45°shoulder/65°elbow deformation sheets, no chest collapse/webbing/lining. |
| MOD-08 P2 | Model-specific face/neck/garment candidates are not blanket acceptance. Hero current107,221tris; hand/neck/garment quality still separate. | Current closeups of coach,Alisa,remote,Veronika,vibecoder2 against original5blemishes. |
| MOD-09 P2 | Four canonical FPS-hand meshes23,997–24,000tris; opaque materials doubleSided0. Belt15,604tris,doubleSided0. These source subcriteria improved. External texture remaps mean GPU size not inferred here. | Exact imported hands≤2MiB/belt≤2MiB and all required culling/grip/deformation/wardrobe views; candidate pose not runtime acceptance. |
| MOD-10 P3 | Legacy char_hr_veronika is absent from original Assets path; previous archive receipt preserved active viseme fallbacks. Current matrix GLB anisotropicFilterLevel entries remain1. | Confirm external texture importer/runtime effective anisotropy and clean import; archive only proven-unused refs. Do not delete active fallback parts. |
| LIVE-01 P1 | Earlier source fix wrote correct serialized punctual shadow field and budget; accepted menu canon remains protected. | Fresh exact-build1920x1080 Player.log has no atlas reduction warning; assess bright hologram using current pixels. |
| PERF-001 P1 | No fresh final standalone frame-time/light/shadow profile in retained acceptance. Editor20FPS cap is resource control, not headroom evidence. | Measured standalone frame times and memory/shadow behavior on all4floors. |
| PERF-002 P2 | CampaignLiftTransition.LateUpdate now calls HoldScene only under one-shot discovery flag; F2 objective is state-key cached; player capsule cache exists. Fixture172 includes1000idle objective polls. | Actual lift/F2/F4profiler allocation check; grep and fixture bytes do not prove all runtime hot paths. |

## Bounded campaign continuation

Full details and executable preparation live in external `work/review_repair/continuation_campaign/README.md`. `BoundedCampaignInputDriver.cs` is prepared and Roslyn Runtime+Editor compiled, not yet live-certified. It keeps existing normal input navigation/combat and uses genuine Pause→Save/Continue across≤180second Editor sessions. The default segment70seconds plus18second checkpoint deadline leaves room for Editor startup/exit. Root can choose60seconds.

Every segment preserves a hash-linked byte-for-byte game-authored checkpoint before restoring prior saves. It never writes progression/health/position or loads a scene directly. Only the original guarded initial Btn_Play callback is excepted; subsequent UI is native InputSystem events. Current final door requires opening and actual cabin passage, which the prepared driver handles instead of the obsolete10second Victory expectation.

Require first fresh segment and first native resume to pass live before scaling the chain. Retain all reports/checkpoints from zero-resource start through1→2→3→4. Call this a resumed campaign, not an uninterrupted run. Standalone checkpoint resume, full-campaign gameplay, visuals, performance and installer remain distinct acceptance gates.
