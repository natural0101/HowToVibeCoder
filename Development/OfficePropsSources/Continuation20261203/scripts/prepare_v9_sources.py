from pathlib import Path
s=Path('office_props_20261203/export_clean_v8.py').read_text().replace('v8','v9')
s=s.replace('    mesh.remove_faces(invalid.contiguous())','''    valid_faces=f[~invalid].contiguous()
    assert valid_faces.shape[0]>10000, 'Cleanup must preserve the chair surface'
    mesh.init(v.contiguous(),valid_faces)
    assert mesh.num_faces==valid_faces.shape[0]''')
Path('office_props_20261203/export_clean_v9.py').write_text(s)
for name in ['prepare_clean_v8.py','prepare_remaining_v8.py','topology_v8.py','status_clean_v8.py']:
 Path(name.replace('v8','v9')).write_text(Path(name).read_text().replace('v8','v9'))
