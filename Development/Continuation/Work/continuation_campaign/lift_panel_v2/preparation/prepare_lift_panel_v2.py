from pathlib import Path
import json,hashlib,difflib,shutil
B=Path(__file__).parent;old=B/'lift_panel_v1';new=B/'lift_panel_v2';new.mkdir(exist_ok=False)
(old/'REJECTED.json').write_text(json.dumps({'status':'CPU_BACKING_REJECTED','reason':'Lower panel band y2.56..2.76 is supported by cabin_upper_shell at z=-4.41, not the upper reveal at -4.36. v1 leaves 52mm air gap. Never installed.','next':'Sibling v2 shifts housing/display/glyphs 50mm deeper; live acceptance still required.'},indent=2)+'\n',encoding='utf-8')
c=(old/'CampaignLiftTransition.cs').read_text(encoding='utf-8').replace('against the CAD door reveal','against the CAD upper cabin wall').replace('-4.358f','-4.408f').replace('-4.324f','-4.374f')
(new/'CampaignLiftTransition.cs').write_text(c,encoding='utf-8',newline='\n')
shutil.copy2(old/'CampaignLiftTransition.before.cs.txt',new/'CampaignLiftTransition.before.cs.txt')
shutil.copy2(old/'compile_staged.py',new/'compile_staged.py')
before=(old/'CampaignLiftTransition.before.cs.txt').read_text(encoding='utf-8-sig')
(new/'candidate.diff').write_text(''.join(difflib.unified_diff(before.splitlines(True),c.splitlines(True),fromfile='Assets/Scripts/Runtime/Core/CampaignLiftTransition.cs',tofile='Assets/Scripts/Runtime/Core/CampaignLiftTransition.cs')),encoding='utf-8',newline='\n')
verify=(old/'verify_geometry_font.py').read_text(encoding='utf-8').replace('-4.358','-4.408').replace('-4.324','-4.374').replace('4.324','4.374').replace('+4.36','+4.41').replace('-4.36,','-4.41,').replace('-4.326','-4.376').replace('-4.328','-4.378')
verify=verify.replace('),support',"),{'surface_names':sorted(set(s['first_surface']['mesh'] for s in support if s['first_surface']))}")
(new/'verify_geometry_font.py').write_text(verify,encoding='utf-8',newline='\n')
print(json.dumps({'status':'V2_STAGED_NOT_INSTALLED','candidate_sha256':hashlib.sha256((new/'CampaignLiftTransition.cs').read_bytes()).hexdigest(),'path':str(new)},indent=2))
