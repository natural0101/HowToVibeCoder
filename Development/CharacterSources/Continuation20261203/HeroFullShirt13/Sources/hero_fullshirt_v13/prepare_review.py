from pathlib import Path
O=Path(__file__).parent;S=O.parent/'hero_author_suit_v10'
t=(S/'root_review.py').read_text().replace('Hero_Suit3_Preview.blend','Hero_PhysicalCollar_Preview.blend').replace('vibecoder-hero-author-suit-v10-20261203','vibecoder-hero-physicalcollar-v13-20261203')
(O/'root_review.py').write_text(t);(O/'run_root_review.py').write_text((S/'run_root_review.py').read_text())
t=(O/'diagnose_collar.py').read_text().replace("O.parent/'hero_fullshirt_v12/Hero_SewnShirt_Preview.blend'","O/'Hero_PhysicalCollar_Preview.blend'").replace("'v12'","'v13'").replace("'MODULE_FullShirt_Sewn'","'MODULE_ShirtBody_Sewn','MODULE_ShirtCollar_Fabric'").replace('collar_diagnosis.json','collar_verification.json')
(O/'verify_normal_rays.py').write_text(t)
