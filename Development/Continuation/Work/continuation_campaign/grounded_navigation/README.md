# Bounded native grounding before strict waypoint height check

093528 defeated Max but failed while navigating to verdict. The last45 stationary frames after bossHP0 held Y1.003, including the existing1.5s post-fight pause and path planning. The first D moved off that position and Y dropped to0.911 before the strict waypoint-height assertion. Grounded/support state was not recorded, so continuous jumping is not proven; standing on a support and stepping off is plausible.

This sibling adds a neutral3s wait for two consecutive genuine CharacterController grounded observations after Fight, and before the original waypoint-height check only when its height differs and player is airborne. Queued movement/jump receives a neutral frame; synthetic jumping stays suppressed during the wait. The original0.65m wrong-floor guard remains byte-identical and still fails for a grounded player on the wrong height. No position, physics, collision, health or progression writes.

Grounding records include actual start/end position, grounded flags, collision flags and downward support hit names/heights. CPU compile and mutation audit pass. Fresh root run from093303 must distinguish support/airborne state and verify real verdict/lift navigation; no live acceptance yet.
