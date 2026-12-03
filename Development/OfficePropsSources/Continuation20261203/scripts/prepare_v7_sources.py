from pathlib import Path
p=Path('office_props_20261203/export_clean_v6.py');s=p.read_text().replace('v6','v7')
anchor='namespace=dict(o_voxel.postprocess.__dict__);exec(source_code,namespace)'
patch='''# Remeshing upstream lacked cleanup; collapsed inner/outer shell creates coincident faces.
start=source_code.index("        # Simplify and clean the remeshed result")
end=source_code.index("    if use_tqdm:",start)
source_code=source_code[:start]+"""        mesh.simplify(decimation_target * 3, verbose=verbose)
        clean_coincident_mesh(mesh)
        print(f"After staged cleanup: {mesh.num_vertices} vertices, {mesh.num_faces} faces",flush=True)
        mesh.simplify(decimation_target, verbose=verbose)
        clean_coincident_mesh(mesh)
        print(f"After final cleanup: {mesh.num_vertices} vertices, {mesh.num_faces} faces",flush=True)

"""+source_code[end:]
def clean_coincident_mesh(mesh):
    v,f=mesh.read()
    u,inv=torch.unique(v,dim=0,return_inverse=True)
    mesh.init(u.contiguous(),inv[f.long()].to(torch.int32).contiguous())
    mesh.remove_degenerate_faces(abs_thresh=1e-12,rel_thresh=1e-6)
    mesh.remove_duplicate_faces()
    mesh.repair_non_manifold_edges()
    mesh.fill_holes(max_hole_perimeter=3e-2)
    mesh.unify_face_orientations()
namespace=dict(o_voxel.postprocess.__dict__);namespace['clean_coincident_mesh']=clean_coincident_mesh
exec(source_code,namespace)'''
assert s.count(anchor)==1;s=s.replace(anchor,patch).replace("'remesh_resolution':512", "'remesh_resolution':512,'cleanup_before_atlas':True")
Path('office_props_20261203/export_clean_v7.py').write_text(s)
for name in ['prepare_clean_v6.py','prepare_remaining_v6.py','topology_v6.py','status_clean_v6.py']:
 Path(name.replace('v6','v7')).write_text(Path(name).read_text().replace('v6','v7'))
