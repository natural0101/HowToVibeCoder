from pathlib import Path
s=Path('topology_v5.py').read_text().replace('range(3)','range(1)').replace('clean_atlas_v5','clean_atlas_v6').replace('office_boucle_chair_LOD','cloud_clean_LOD').replace('topology.json','cloud_topology_LOD0.json')
Path('topology_v6_lod0.py').write_text(s)
