from pathlib import Path
O=Path(__file__).parent;S=O.parent/'hero_author_suit_v10'
t=(S/'source_mesh.py').read_text().replace("HERE.parent/'hero_tailoring_v9/source_research/sources/clothes/toigo_male_suit_3'","HERE.parent/'hero_author_suit_v10/fullshirt_research/sources/clothes/male_casualsuit03'").replace('suit3.obj','male_casualsuit03.obj')
(O/'source_mesh.py').write_text(t)
t=(S/'fit_native.py').read_text().replace('toigo_male_suit_3.mhclo','male_casualsuit03.mhclo').replace('==8527','==len(raw)').replace('MakeHuman suits01 toigo_male_suit_3','MakeHuman system male_casualsuit03')
(O/'fit_native.py').write_text(t)
