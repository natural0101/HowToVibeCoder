from pathlib import Path
import json,shutil
base=Path(__file__).parent
project=Path(r'C:\Users\se-20\.gemini\antigravity\scratch\HowToVibeCoder_Unity')
source=project/'Assets/Scripts/Runtime/Floor4/Floor4Director.cs'
old='LocalizationDB.T("Акт подписан. Забери пропуск у северного лифта.", "Report signed. Collect the pass by the north lift.")'
new='LocalizationDB.T("Акт подписан. Открой аварийный выход у северного лифта.", "Report signed. Open the emergency exit by the north lift.", "报告已签署。打开北侧电梯旁的紧急出口。")'
text=source.read_text(encoding='utf-8-sig');assert text.count(old)==1
out=base/'objective_patch';out.mkdir(exist_ok=True)
(out/source.name).write_text(text.replace(old,new),encoding='utf-8')
(out/'patch.json').write_text(json.dumps(dict(path=str(source),old=old,new=new),ensure_ascii=False,indent=2),encoding='utf-8')
shutil.copy2(base/'dooropen_patch/apply.py',out/'apply.py')
compile_dir=out/'compile';compile_dir.mkdir(exist_ok=True)
shutil.copy2(out/source.name,compile_dir/source.name)
shutil.copy2(base/'compile/compile_staged.py',compile_dir/'compile_staged.py')
print(out)
