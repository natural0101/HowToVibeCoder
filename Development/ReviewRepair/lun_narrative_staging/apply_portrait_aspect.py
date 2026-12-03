from pathlib import Path
import json,sys
s=Path(__file__).parent;q=json.loads((s/"portrait_aspect_patch.json").read_text(encoding="utf-8"));p=Path(q["file"]);t=p.read_text(encoding="utf-8-sig")
assert t.count(q["find"])==1,"Source drift"
if "--apply" in sys.argv:
 (s/"preapply.LunSceneBuilder.aspect.cs.txt").write_bytes(p.read_bytes());p.write_text(t.replace(q["find"],q["replace"]),encoding="utf-8");print("APPLIED: rebuild F2 or rerun ApplyPortrait on existing terminal")
else: print("DRY RUN PASS")
