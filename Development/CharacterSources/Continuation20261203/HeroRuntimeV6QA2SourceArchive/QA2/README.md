# V5 QA2 diagnostic normal correction

Staging only; V5, QA1 and installed payload unchanged. Inherits QA1 wardrobe identity checks and headmesh dump. Neck geometric A/B replaces Vector3.normalized with double magnitude and explicit division, rejects nonfinite/zero/tiny-invalid vectors, asserts unit normals, and records minimum accumulated magnitude/zero count/below-Unity-epsilon count. All viewport, mask, frame, material, cleanup, payload and session guards remain.

Root only, inside bounded session: `python hero_runtime_v5_qa2/run_review_phase.py neck --run-id hero-v5-qa2-neck-live01`

This is diagnostic repair, not production shading acceptance.
