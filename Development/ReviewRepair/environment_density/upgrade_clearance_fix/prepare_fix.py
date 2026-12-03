from pathlib import Path
import hashlib,json,difflib,shutil
stage=Path(__file__).parent
project=Path(r'C:\Users\se-20\.gemini\antigravity\scratch\HowToVibeCoder_Unity')
target=project/'Assets/Scripts/Editor/DepartmentEnvironmentFitoutBuilder.cs'
before=target.read_text(encoding='utf-8-sig')
old='''                Place("Floor3_CAD/f3_trading_terminal_"+(z>6?1:0),new Vector3(x,0,z),180);
                Place("Floor1_AAA/f1_ergo_chair",new Vector3(x,0,z-1.10f),0,true,.98f);
                Place("Floor1_AAA/f1_pc_tower",new Vector3(x+1.02f,0,z),180,false,.53f);
                Paperwork(new Vector3(x-.65f,.865f,z-.20f),180);'''
new='''                // Keep 1.40 m from the upgrade-terminal approach; shift this entire desk group together.
                float deskX=x==-20f && z<0f ? -19.2f : x;
                Place("Floor3_CAD/f3_trading_terminal_"+(z>6?1:0),new Vector3(deskX,0,z),180);
                Place("Floor1_AAA/f1_ergo_chair",new Vector3(deskX,0,z-1.10f),0,true,.98f);
                Place("Floor1_AAA/f1_pc_tower",new Vector3(deskX+1.02f,0,z),180,false,.53f);
                Paperwork(new Vector3(deskX-.65f,.865f,z-.20f),180);'''
if before.count(old)!=1:raise SystemExit('Expected exact single placement block')
after=before.replace(old,new)
(stage/'Editor').mkdir(parents=True,exist_ok=True)
(stage/'Editor/DepartmentEnvironmentFitoutBuilder.cs').write_text(after,encoding='utf-8')
(stage/'live_before.cs.txt').write_text(before,encoding='utf-8')
(stage/'patch.json').write_text(json.dumps(dict(target=str(target),old=old,new=new),indent=2),encoding='utf-8')
(stage/'clearance.diff').write_text(''.join(difflib.unified_diff(before.splitlines(True),after.splitlines(True),fromfile='live/DepartmentEnvironmentFitoutBuilder.cs',tofile='staged/DepartmentEnvironmentFitoutBuilder.cs')),encoding='utf-8')
shutil.copyfile(stage.parent/'compile_staged.py',stage/'compile_staged.py')
print('Staged one placement group; F4 current live report:',json.loads((project/'Logs/environment-density/floor4.json').read_text())['status'])
