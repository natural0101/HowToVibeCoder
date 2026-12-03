# Explicit evidence JSON writer

Frozen predecessor: `f2_resume_lifecycle`, used by root in092115. That run completed CHECKPOINT_SAVED with resumeStateMatched true, cash1575, owned63, HP90 and pocket2 at its native checkpoint. Root reported screenshot inspection, native exit0 and exact owner-state restore. Native save lifecycle wait passed; no Assets change was needed. Original091447 failed before the deferred restore, consistent with the previously documented Update/coroutine timing diagnosis.

The092115 JSON omitted all nested custom-object fields, including older `stages` and `plans`, despite direct `JsonUtility.ToJson(report)` in Save. New fields were not missing from an anonymous projection; Unity's serializer omitted Pipeline dynamic nested types.

This sibling changes only Save/Status serialization. A small writer reads public instance fields; Vector3 becomes x/y/z without reflecting properties or static fields. It handles existing primitive fields, null, lists and escaped strings, formats numbers invariantly and rejects nonfinite numbers. It is not a parser and introduces no dependencies. The entire gameplay and resume guard section remains byte-identical.

CPU compile, mutation audit and actual C# serializer roundtrip passed. Tests include nested expected/actual/vector values, timeline/stages/plans, primitive lists, null, Russian culture numbers and escaped unicode strings. Live serialization acceptance remains for root's next bounded run, resuming the genuine092115 partial-pocket checkpoint. No save bytes installed by worker. No Unity launch or Assets edit.
