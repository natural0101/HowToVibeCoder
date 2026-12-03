from pathlib import Path
S=Path(__file__).parent
code=(S/'verify_grip_export.py').read_text().replace('review_shotgun_v5','review_shotgun_v6')
(S/'verify_grip_export_v6.py').write_text(code)
