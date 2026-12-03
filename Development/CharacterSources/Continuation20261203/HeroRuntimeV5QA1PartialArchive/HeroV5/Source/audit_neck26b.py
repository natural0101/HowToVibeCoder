from pathlib import Path
script=Path(__file__).with_name('audit_neck26.py')
text=script.read_text().replace("candidate_neck26'","candidate_neck26b'").replace('Hero_Garment26_Neutral.blend','Hero_Garment26b_Neutral.blend').replace('hero-neck26-source','hero-neck26b-source')
exec(compile(text,str(script),'exec'))
