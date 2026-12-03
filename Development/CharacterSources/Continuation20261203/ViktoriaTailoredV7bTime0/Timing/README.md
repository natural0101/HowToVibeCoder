# V7b Idle time-origin diagnosis and regression probe

Status: CPU cause proved; timing-only derived candidate verified; external read-only import/clone probes compile. Root live import probe pending. No new installation attempt. V7b frozen assets, V3 installer and repository Assets remain unchanged.

## Cause

Frozen V7b source animation input accessors166 and171 begin at 1/24 seconds and end at73/24 seconds: binary min0.0416666679, max3.0416667461. Their difference is3 seconds, but Unity's AnimationClip length is measured from zero. The preserved v2 generated `.anim` has stopTime3.0416667 and loopTime1. This explains the strict three-second guard failure without claiming CopySerialized appended old curves.

Blender's `export_anim_slide_to_zero` defaults false. The owning export steps omit it. `future_exporter_time0.patch` adds the supported true flag to the original idle49 export, the v6 collar export that supplies final LOD0, and v7b LOD1 refinement export. This is a staged future-source patch only; frozen scripts/archives are not changed.

## Derived candidate

`derive_time0.py` creates `models/candidates/viktoria_collar_v7b_time0_20261203/Viktoria_LOD0_Idle_Time0.glb`. Only the two input time arrays and their accessor min/max metadata change to0..3. All animation output values, mesh, skin, material and texture binary bytes stay identical. Every non-timing JSON field stays identical. Original source SHA checked before/after. Lower neutral LODs are unchanged and retain their original exact references.

## Root read-only regression

Run `probe_original.cs`, then `probe_time0.cs` through the bounded private Editor helper. Each uses the owning glTFast importer machinery with the same Mecanim/name settings, importing the external GLB into memory only. No AssetDatabase import into Assets, scene instantiation, asset save or persistent clip mutation.

It clones the existing canonical AnimationClip into a transient object, applies CopySerialized from the imported source, proves all curve data exactly replaced, then applies the same root-curve removal/loop/continuity steps as CharacterAnimationBuilder. Original must fail the unchanged3-second guard; corrected must pass. Reports include imported and clone key ranges/settings/curve hashes. Existing `.anim`, controller and every native controller subasset must retain serialized content, dirty flags and file hashes; existing controller variants are preserved.

## Rollback for the next installer version

V3 is frozen. Its Resources.UnloadAsset gate failed and blocked byte restoration. Do not retain that gate or retry native cache unload as a prerequisite to restoring files. The next root transaction must catch failure only to record original exception and authoritative backup path, then close the private Editor. Run the root-proven `viktoria_v7b_install_v3/restore_closed_editor.py` with Editor absent, preserving changed artifacts; run the post-exit hash gate afterward. This path restored all12 touched entries successfully after V3. No in-Editor or pre-exit receipt is final rollback acceptance.

No duration tolerance is widened and no controller behavior is replaced to hide the failure.
