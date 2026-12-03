from pathlib import Path
import csv,json,shutil
base=Path(__file__).parent
root=Path(r'C:/Users/se-20/.gemini/antigravity/scratch/HowToVibeCoder_Unity')
matrix=Path(r'D:/Codex/2026-11-30/x20/outputs/independent_review/review_20261201_0215/asset_matrix.csv')
rows=list(csv.DictReader(matrix.open(encoding='utf-8-sig')))
def q(s):return json.dumps(s,ensure_ascii=False)
code='#if UNITY_EDITOR\nnamespace HowToVibeCoder.Editor { public static partial class ModelReviewValidator {\ninternal static readonly MatrixRow[] Matrix = new MatrixRow[] {\n'
for r in rows:
    code+='new MatrixRow { assetId='+q(r['asset_id'])+', floor='+q(r['floor'])+', path='+q(r['glb_path'])+', decision='+q(r['decision'])+', acceptance='+q(r['acceptance_criteria'])+' },\n'
code+='}; } }\n#endif\n'
(base/'Editor/ModelReviewValidator.Matrix.cs').write_text(code,encoding='utf-8')
shutil.copyfile(matrix,base/'asset_matrix.csv')
paths=['Assets/Scripts/Runtime/Core/AaaGlbMeshFixer.cs','Assets/Scripts/Editor/Floor1AAAUpgradeIngestor.cs']
(base/'backup').mkdir(exist_ok=True)
for rel in paths:
    path=root/rel;backup=base/'backup'/path.name
    if not backup.exists():shutil.copyfile(path,backup)
    s=backup.read_text(encoding='utf-8-sig')
    if path.name=='AaaGlbMeshFixer.cs':
        s=s.replace('                smr.updateWhenOffscreen = true;','                // Preserve the imported offscreen setting; bounds are checked by ModelReviewImportSettings.')
        s=s.replace('                if (smr != null) smr.updateWhenOffscreen = true;','                // Preserve the imported offscreen setting. Animation playback must not override culling policy.')
        # Remove now-empty loops, not any animation or material behavior.
        s=s.replace('''            foreach (var smr in root.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                // Preserve the imported offscreen setting. Animation playback must not override culling policy.
            }
''','')
        dest=base/path.name
    else:
        s=s.replace('                var offscreenProp = so.FindProperty("instantiationSettings.skinUpdateWhenOffscreen");\n','')
        s=s.replace('''                if (offscreenProp != null && !offscreenProp.boolValue)
                {
                    offscreenProp.boolValue = true;
                    dirty = true;
                }
''','')
        s=s.replace('Configured AnimationMethod.Legacy (1) + skinUpdateWhenOffscreen=true','Configured AnimationMethod.Legacy (1); preserved validated skin culling settings')
        dest=base/'Editor'/path.name
    dest.write_text(s,encoding='utf-8')
shutil.copyfile(base.parent/'audio_localization/compile_staged.py',base/'compile_staged.py')
print('Matrix entries',len(rows),'prepared source-preserving culling override removal')
