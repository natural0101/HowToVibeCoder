from pathlib import Path
O=Path(__file__).parent;S=O.parent/'hero_author_suit_v10'
t=(S/'root_review.py').read_text().replace('Hero_Suit3_Preview.blend','Hero_SewnShirt_Preview.blend').replace('vibecoder-hero-author-suit-v10-20261203','vibecoder-hero-sewnshirt-v12-20261203')
(O/'root_review.py').write_text(t);(O/'run_root_review.py').write_text((S/'run_root_review.py').read_text())
t=(O.parent/'hero_fullshirt_v11/diagnose_regression.py').read_text().replace("(O/'Hero_FullShirt_Preview.blend','v11')","(O/'Hero_SewnShirt_Preview.blend','v12')")
(O/'diagnose_regression.py').write_text(t)
