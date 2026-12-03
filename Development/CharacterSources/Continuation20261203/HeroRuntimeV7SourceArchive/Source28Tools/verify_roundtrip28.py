from pathlib import Path
script=Path(__file__).with_name('verify_roundtrip_r9.py');text=script.read_text()
text=text.replace("P=O/'package_review_r9'","P=O/'candidate_neck28/verification'").replace("O/'review_r9/Hero_Garment25_Neutral.blend'","O/'candidate_neck28/Hero_Garment28_Neutral.blend'").replace("O/'review_r9/bone_basis.json'","O/'candidate_neck28/bone_basis.json'")
exec(compile(text,str(script),'exec'))
