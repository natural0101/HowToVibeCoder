from pathlib import Path
script=Path(__file__).parent.parent/'hero_garment_v17/verify_roundtrip_r9.py'
text=script.read_text().replace("O=Path(__file__).parent;P=O/'package_review_r9';","O=Path(__file__).parent/'Source';P=Path(__file__).parent/'Models';")
text=text.replace("O/'review_r9/Hero_Garment25_Neutral.blend'","O/'Hero_Garment26b_Neutral.blend'").replace("O/'review_r9/bone_basis.json'","O/'bone_basis.json'")
exec(compile(text,str(script),'exec'))
