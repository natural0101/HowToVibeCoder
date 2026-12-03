# URP explosion flash lifetime

Actual input campaign failed231.48s during elevator boss intro:2 errors Cannot remove Light because UniversalAdditionalLightData depends on it. BossOrdnance.Impact destroyed Light component after.11s while URP-dependent component remained. Fix owns Light on Ignition flash child and destroys its entire GameObject at.11s. Smoke parent keeps1.4s lifetime, all FX/color/strength intact.

Root-only apply_ordnance.py --apply, wait compilation, run external lifecycle-regression.cs in ordinary Play before new full input run. Then fresh main menu and reuse recovery driver source (prepare_input_run.py creates separate run receipt).
