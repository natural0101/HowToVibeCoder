# V2 lighting/material staging, 3 December

NOT APPLIED. Runtime and Editor offline Roslyn PASS; apply dry-run PASS. Root controls integration, rebuild and visual acceptance.

This supersedes old lighting_readability completely. Do not apply old first. V2 preserves F4 native light soffit: original linear .680/.768/.815; old candidate .25/.28/.30 would have darkened it. F3-only material override remains. GLB source material SHA receipts in source_material_receipts.json.

11 patch contexts in4existing editor files plus DepartmentWallMaterialBuilder.cs. No sign code, GLB, geometry, mesh, collider, route, shader pipeline or exposure change. No new lights. New wall native material clones only on instantiated f3_wall/f4_wall structural slots. Other assets sharing same imported materials remain unchanged.

Root command: python -X utf8 .../lighting_readability_v2/apply_lighting.py --apply, outsidePlay. Rebuild F2–F4 using normal builders. Root-owned shadow budget remains last. Capture same views with actual Screen.width=1920,height=1080 and no geometry hiding. Inspect independent_environment_acceptance.json specific defects; no subjective scoring.

Required visual comparison: F2arena/lounge/interview (remove detached white point-fill discs, faces not silhouettes); F3entry/trading/cryo/servers (wall seams + ceiling planes readable, retain screen contrast); F4entry/balcony (matte partition backs), archive/polygraph (preserve bright native soffit). Do not count invalid f2_layout above-ceiling capture as coverage.

Out-of-scope observations passed to root: F2ceiling clips clock casing; F4Warden precombat silhouette remains very dark, needs actual combat capture before adding a boss key. These are not fixed by this staging. All baseline screenshots are dated1December and cannot certify fresh3December scenes.
