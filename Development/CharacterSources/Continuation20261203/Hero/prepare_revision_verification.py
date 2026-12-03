from pathlib import Path
S=Path(__file__).parent
p=(S/'verify_grip_export.py').read_text().replace('review_shotgun_v5','review_shotgun_v7');(S/'verify_grip_export_v7.py').write_text(p)
p=(S/'diagnose_cloth.py').read_text().replace('review_shotgun_v6','review_shotgun_v7').replace('cloth_ray_diagnostic.json','cloth_ray_v7.json');(S/'diagnose_cloth_v7.py').write_text(p)
p=S.parent/'models/candidates';(p/'viktoria_assembled_v4b_20261203/verify.py').write_text((p/'viktoria_assembled_v4_20261203/verify.py').read_text())
