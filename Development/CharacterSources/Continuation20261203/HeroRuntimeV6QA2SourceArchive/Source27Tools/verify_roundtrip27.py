from pathlib import Path
script=Path(__file__).with_name('verify_roundtrip_r9.py');text=script.read_text()
text=text.replace("P=O/'package_review_r9'","P=O/'candidate_neck27/verification'").replace("O/'review_r9/Hero_Garment25_Neutral.blend'","O/'candidate_neck27/Hero_Garment27_Neutral.blend'").replace("O/'review_r9/bone_basis.json'","O/'candidate_neck27/bone_basis.json'")
exec(compile(text,str(script),'exec'))
