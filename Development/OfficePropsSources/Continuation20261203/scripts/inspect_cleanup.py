#@title Inspect CuMesh cleanup API
from pathlib import Path
p=Path('/root/micromamba/envs/trellis2/lib/python3.10/site-packages/cumesh/cumesh.py')
s=p.read_text();print(s[:18000])
