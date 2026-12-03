from pathlib import Path
S=Path(__file__).parent
for folder in ['viktoria_assembled_v4_20261203','viktoria_assembled_v4b_20261203']:
 p=S.parent/'models/candidates'/folder
 (p/'REJECTED.md').write_text('# Rejected by owner — 2026-12-03\n\nEntire fused/generated body and suit rejected. Do not repair or install this assembly. Owner requires separate editable anatomy, shirt/collar, jacket/lapels/sleeves, trousers, hands and shoes on a common rig. Portrait v4 remains a separate review-approved source; the fused body is not approved.\n',encoding='utf-8')
O=S.parent/'models/candidates/viktoria_tailored_modular_v1_20261203';O.mkdir(exist_ok=True)
