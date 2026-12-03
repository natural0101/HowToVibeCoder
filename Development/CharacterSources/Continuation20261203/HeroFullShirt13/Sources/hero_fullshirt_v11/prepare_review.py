from pathlib import Path
O=Path(__file__).parent;S=O.parent/'hero_author_suit_v10'
t=(S/'root_review.py').read_text().replace('Hero_Suit3_Preview.blend','Hero_FullShirt_Preview.blend').replace('vibecoder-hero-author-suit-v10-20261203','vibecoder-hero-fullshirt-v11-20261203')
(O/'root_review.py').write_text(t);(O/'run_root_review.py').write_text((S/'run_root_review.py').read_text())
t=(S/'verify_preview.py').read_text().replace('Hero_Suit3_Preview.blend','Hero_FullShirt_Preview.blend').replace("'source_license' not in o","'ShirtWeldedSourceVertex' not in o.data.attributes").replace("me.attributes['WeldedSourceVertex']","me.attributes['ShirtWeldedSourceVertex']").replace("O.parent/'hero_tailoring_v9/source_research/sources/clothes/toigo_male_suit_3'","O.parent/'hero_author_suit_v10/fullshirt_research/sources/clothes/male_casualsuit03'")
(O/'verify_preview.py').write_text(t)
