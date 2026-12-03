# Shotgun grip candidate v5

Status: CPU contract passed, root visual review required. Not installed in Unity.

Open `Hero_Shotgun_Review.blend`, frame 1. This is the assembled Hero and actual current project shotgun. Select camera `Grip_LeftFront` or `Grip_RightFront`. No rendering was performed by the asset worker.

Camera coordinates are Blender world coordinates:
- LeftFront position (-0.62, -0.80, 1.52), target (-0.04, -0.235, 1.27), orthographic scale 0.56.
- RightFront position (0.57, -0.72, 1.48), same target and scale.

`Hero_Shotgun_PosedPreview.glb` contains baked posed geometry for simple viewers. `Hero_Shotgun_Rigged.glb` contains the 49-bone shared rig and the two-frame static `Shotgun_Equipped_Review` action. Play its action to see the equipped pose. Do not replace the rest Hero with the baked preview.

Root cause corrected in `build_fingers.py`: MPFB selection masks `body`, `Left`, `Right`, and `fingernails` were incorrectly mapped into Hand deform influence. Only finger, wrist, metacarpal, and lower-arm deform weights now transfer. Rest vertices remain unchanged.

The left palm was moved below the real forend; the arm was solved to the shifted wrist. Finger adjustments rotate anatomical joint chains; no hand vertices or gun vertices were warped, rescaled, deleted, or hidden. The original frozen_v3 model remains unchanged.

Full hand mesh contact audit: no vertices deeper than 2 mm on either side. Each fingertip and both palms have vertices within 3 mm of the gun. Maximum nearest-normal depth is 0 on the left and about 0.05 mm on the right. This is a geometric check, not visual acceptance.

`Shotgun_Review_Profile.json` stores all 49 exporter-derived local rotation deltas for Unity: importedRestLocalRotation * rotationDeltaUnity. Quaternion reflection is (x,-y,-z,w). The exported animated deltas exactly match Blender matrix_basis quaternions. This is a complete fixed review pose, not a finished runtime IK component.

`export_roundtrip.json` verifies the skeletal GLB reimport against the posed Blender mesh surfaces: ten modules passed, largest surface error 14.6 micrometres. The frozen_v3 SHA is in the profile.

Pending: two root-rendered close-up views, then Unity runtime weapon anchoring / hand IK and a separate Uzi grip. Existing FPS viewmodels were not changed.
