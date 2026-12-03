# F2 route cost — measured CPU only, runtime code unchanged

Fresh saved-scene extraction:273 nontrigger BoxColliders,0 unmapped. Source-scene hash and helper hashes are in route_cost_receipt.json. All named duty legs reach their stations on this conservative map.120 measured calls per leg after15 warmups, .NET6 with tiered compilation disabled. Only counters were injected into a separate benchmark copy; the installed and staged runtime routing algorithm was not edited.

| Role | Grid cells | Expanded | Overlap | Capsule | Total queries | CPU median / p95 ms |
|---|---:|---:|---:|---:|---:|---:|
| Coach | 950 | 593 | 721 | 645 | 1366 | 0.9193 / 1.3076 |
| Champion | 0 | 0 | 1 | 1 | 2 | 0.0015 / 0.0015 |
| Designer | 0 | 0 | 0 | 0 | 0 | 0.0000 / 0.0001 |
| Cat | 540 | 367 | 429 | 413 | 842 | 0.5902 / 0.8983 |
| Remote | 0 | 0 | 1 | 1 | 2 | 0.0011 / 0.0011 |

Initial spawn invokes only the coach's route search:217 expanded nodes,554 total query equivalents. Other four start at their first stop, so their controller does not call Find. In ordinary duty cycles only coach and cat use BFS; champion and remote pass the direct-edge fast path, designer stays at work.

If each role's most expensive measured duty leg were requested in the same frame, the batch has2212 query equivalents (1152 overlap,1060 capsule),960 expanded nodes across the two searches. Pure managed CPU batch median1.5542ms, p952.0240ms, maximum2.2007ms. These timings include a managed273-box scan per predicate, not Unity Physics. They are NOT Unity frame timings or proof of no hitch.

The full4096-cell cap is not reached on these authored legs: largest grid950 cells. Exceptional lure/save positions or dynamic blockers can search more, and LOS oscillation can restart a search after encounter interruption. The current algorithm is synchronous; no universal frame budget is claimed. A conservative4096-cell bound permits4097 overlap checks and24608 edge checks before normal early-outs. This is a combinatorial ceiling, not an observed workload. Per-frame following/LOS and the collision mover are additional to these Find-only counts.

No measured five-BFS freeze was established, so no routing redesign or new scheduling variant was introduced. Physics cost remains unmeasured by this agent. Optional measure_one_live_find.cs is a prepared root-only probe for ONE coach or cat leg with actual Physics predicates; it assigns no route and verifies actor Snapshot/frame unchanged. It has not been executed.

Root separately found the real waypoint dead zone. That fix changes only step/arrival calculation, not Find; exact algorithm comparison after the fix passed. Its94-test red/green receipt is separate from this cost audit.
