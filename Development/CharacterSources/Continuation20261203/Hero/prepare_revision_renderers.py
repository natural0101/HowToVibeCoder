from pathlib import Path
S=Path(__file__).parent
p=(S/'root_review.py').read_text().replace('review_shotgun_v6','review_shotgun_v7').replace('vibecoder-characters-20261203','vibecoder-characters-v7-20261203');(S/'root_review_v7.py').write_text(p)
p=(S/'run_root_review.py').read_text().replace("with_name('root_review.py')","with_name('root_review_v7.py')");(S/'run_root_review_v7.py').write_text(p)
p=(S/'root_assembled_review.py').read_text().replace('viktoria_assembled_v4_20261203','viktoria_assembled_v4b_20261203').replace('vibecoder-characters-20261203','vibecoder-characters-v4b-20261203');(S/'root_assembled_review_v4b.py').write_text(p)
p=(S/'run_root_assembled_review.py').read_text().replace("with_name('root_assembled_review.py')","with_name('root_assembled_review_v4b.py')");(S/'run_root_assembled_review_v4b.py').write_text(p)
