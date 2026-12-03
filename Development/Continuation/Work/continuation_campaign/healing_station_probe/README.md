# Restricted F2 native healing-station probe

Root-only prepared probe from genuine093303 active-Max checkpoint. It first performs the unchanged strict native Continue comparison, then neutral grounding and physical WASD navigation to the actual Coffee station interaction ray. It never advances the campaign or fires.

Three native E presses: first while genuinely damaged, then one native H consumes an already-carried charge, then two E presses separated by1.2s. Each press records actual station, player/boss state, HP/charges before/after and refusal banner. HP must not increase, charges must remain unchanged, boss remains active. Synthetic automatic H is disabled; the single explicit H lies between observation windows. No health/charge/boss/position writes, no artificial damage, no direct Interact call. If no real damage or charge is available, probe fails instead of manufacturing state.

PASS ends without saving a campaign checkpoint. The timer's automatic checkpoint route is disabled for this restricted probe, with the original driver70+18s and owned Editor180s deadline unchanged. Root keeps093303 as campaign parent and restores owner state. F3/F4 and after-victory refills are separate checks. Compile/mutation checks pass; live acceptance pending.

Prepare with sibling prepare_segment.py, parent093303, seconds70, root snapshot before any explicit checkpoint installation. Staging executable dependencies unchanged.
