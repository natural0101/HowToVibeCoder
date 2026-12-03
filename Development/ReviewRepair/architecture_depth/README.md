# Architectural depth candidate

Root-only integration after gameplay run: python -X utf8 apply_architecture.py --apply, rebuild F3/F4, inspect tasklights camera positions again. Existing source changes preserved by six exact-context patches; dry run validates all before writes.

F3: clone actual soffit material, move linear albedo .024/.031/.036 to .075/.088/.10 using gamma conversion verified in glTFast ShaderGraphMaterialGenerator.cs:442. Lower plain spans75mm to give service recesses a reveal. Reuse6 original bevelled CAD acoustic wall panels at west perimeter. Six weak tabletop ceiling returns and3 local wall washes; original tasks/shadows/post settings unchanged.

F4:4 original CAD acoustic panels behind polygraph suite plus2 small local wall washes. Archive banks, archive light, geometry, stairs and all original collision untouched. New panels have no collision and sit within200mm wall lining band; original room clearance unaffected.

No GLB writes, no Unity primitives, no new furniture or luminaire geometry, no ambient/exposure change. Offline Runtime+Editor compile passed. Visual result remains pending root build/capture and must be inspected before acceptance.
