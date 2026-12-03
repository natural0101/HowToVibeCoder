from pathlib import Path
S=Path(__file__).parent;src=S.parent/'models/candidates/viktoria_assembled_v4_20261203';dst=S.parent/'models/candidates/viktoria_assembled_v4b_20261203';dst.mkdir(exist_ok=True)
s=(src/'assemble.py').read_text().replace("p.z>1.49 and abs(p.x)<.080","p.z>1.46 and abs(p.x)<.080")
s=s.replace(";v.co.y=.04+(v.co.y-.04)*(1-.78*t)","")
# Keep old candidate and all evidence; new anatomy retains the natural neck depth.
(dst/'assemble.py').write_text(s)
