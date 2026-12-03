# Floor 2 countertop automatic

Staged new asset: `prop_coffee_automatic_countertop.glb`. Full Floor 1 cabinet asset and installed Hero untouched.

Derived from the reviewed automatic GLB; all cabinet geometry and the spare cup resting on that cabinet removed. Serving cup, saucer, drip tray, grinder/brew housing, controls, hopper and service panels retained. Machine center x=0, floor/pivot y=0 after glTF Y-up export. Native dimensions: width 0.5095 m, depth 0.513 m, height 0.4935 m. No rescaling needed.

Fresh exported GLB audit (`audit_countertop.json`): 46,348 triangles, one static mesh, ten PBR primitives, 1,260,544 bytes, zero external resources, zero double-sided materials, finite coordinates, zero boundary/non-manifold/wire edges after 0.000001 m seam weld. Hopper/lid alpha requires Unity material check.

`floor2_countertop.patch` changes only two coffee placement lines in `Assets/Scripts/Editor/Floor2SceneBuilder.Fitout.cs`. New Environment asset, unit scale, world position (-22,1.02,17.5), yaw180, explicit GroundModel(coffee,1.02). The old .55-height scaling is removed.

Root installation (model + mirror + exact source patch, checks SHA and backup/readback):

`python work/review_repair/coffee_automatic/install_countertop.py`

`python work/review_repair/coffee_automatic/install_countertop.py --apply`

Runtime destination: `Assets/Models/Environment/prop_coffee_automatic_countertop.glb`; handoff mirror: `3D_Handoff_Floor1/04_out_glb_from_3d_chat/Environment/prop_coffee_automatic_countertop.glb`. Unity generates the new .meta; installer leaves existing metadata untouched. Import the model, rebuild registry and regenerate Floor2 with the existing scene builder. Check world bounds minY1.02, maxY1.5135, localScale1, no mini cabinet, and visible front at yaw180. Existing matcha set at (-22,1.035,17.40) is close to the same placement; inspect/resolve overlap in the live fitout before accepting.

Two current 1080p exported-GLB views: `%TEMP%/teamon-codex-artifacts/vibecoder-coffee-automatic/countertop_front.png` and `countertop_back.png`. Staging audit/preflight and Blender visual inspection do not replace root's Unity scene acceptance.
