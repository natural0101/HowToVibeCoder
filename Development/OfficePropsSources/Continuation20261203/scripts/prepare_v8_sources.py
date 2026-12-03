from pathlib import Path
s=Path('office_props_20261203/export_clean_v7.py').read_text().replace('v7','v8')
s=s.replace('    mesh.unify_face_orientations()', '''    # Hole filling can insert collinear triangles. Drop only zero/near-zero-area faces before UV.
    v,f=mesh.read()
    edge_a=v[f[:,1].long()]-v[f[:,0].long()]
    edge_b=v[f[:,2].long()]-v[f[:,0].long()]
    invalid=torch.linalg.vector_norm(torch.linalg.cross(edge_a,edge_b),dim=1)<1e-10
    print('POST_FILL_DEGENERATES',int(invalid.sum().item()),flush=True)
    mesh.remove_faces(invalid.contiguous())
    mesh.remove_unreferenced_vertices()
    mesh.unify_face_orientations()''')
Path('office_props_20261203/export_clean_v8.py').write_text(s)
for name in ['prepare_clean_v7.py','prepare_remaining_v7.py','topology_v7.py','status_clean_v7.py']:
 Path(name.replace('v7','v8')).write_text(Path(name).read_text().replace('v7','v8'))
