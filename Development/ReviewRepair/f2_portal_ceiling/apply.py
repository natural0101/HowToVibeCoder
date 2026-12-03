from pathlib import Path
import json,sys
p=Path(r"C:\Users\se-20\.gemini\antigravity\scratch\HowToVibeCoder_Unity\Assets\Scripts\Editor\Floor2SceneBuilder.Fitout.cs")
s=Path(__file__).parent
text=p.read_text(encoding="utf-8-sig")
for patch in json.loads((s/"patches.json").read_text(encoding="utf-8")):
    if text.count(patch["find"]) != patch.get("count",1): raise RuntimeError("Source context drift; inspect current Fitout before apply")
    text=text.replace(patch["find"],patch["replace"],patch.get("replace_count",1))
if "--apply" in sys.argv:
    (s/"preapply.Fitout.cs.txt").write_bytes(p.read_bytes())
    p.write_text(text,encoding="utf-8")
    print("APPLIED: rebuild F2 outside Play and inspect both lift vestibules")
else: print("DRY RUN PASS")
