"""Cloud export v9: reuse decoded source, skip expansion remesh, fresh per-LOD bake."""
from pathlib import Path
import argparse,gc,json,time,shutil
import torch,o_voxel,inspect
# Cap remesh resolution only. Attribute sampling remains on the original voxel grid.
source_code=inspect.getsource(o_voxel.postprocess.to_glb)
old="resolution = grid_size.max().item()"
assert source_code.count(old)==1
source_code=source_code.replace(old,"resolution = min(512, grid_size.max().item())")
# Remeshing upstream lacked cleanup; collapsed inner/outer shell creates coincident faces.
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
    # Hole filling can insert collinear triangles. Drop only zero/near-zero-area faces before UV.
    v,f=mesh.read()
    edge_a=v[f[:,1].long()]-v[f[:,0].long()]
    edge_b=v[f[:,2].long()]-v[f[:,0].long()]
    invalid=torch.linalg.vector_norm(torch.linalg.cross(edge_a,edge_b),dim=1)<1e-10
    print('POST_FILL_DEGENERATES',int(invalid.sum().item()),flush=True)
    valid_faces=f[~invalid].contiguous()
    assert valid_faces.shape[0]>10000, 'Cleanup must preserve the chair surface'
    mesh.init(v.contiguous(),valid_faces)
    assert mesh.num_faces==valid_faces.shape[0]
    mesh.remove_unreferenced_vertices()
    mesh.unify_face_orientations()
namespace=dict(o_voxel.postprocess.__dict__);namespace['clean_coincident_mesh']=clean_coincident_mesh
exec(source_code,namespace)
export_glb=namespace["to_glb"]
p=argparse.ArgumentParser();p.add_argument('--level',type=int,required=True);a=p.parse_args()
torch.set_num_threads(2)
torch.cuda.set_per_process_memory_fraction(.90,0)
source=Path('/content/vibe_candidates/office_boucle_chair_clean_lods/decoded_mesh.pt')
drive=Path('/content/drive/MyDrive/3D_Studio_Colab/HowToVibeCoder_OfficeProps_20261203/clean_atlas_v9')
root=Path('/content/vibe_candidates/office_boucle_chair_clean_v9');root.mkdir(exist_ok=True,parents=True);drive.mkdir(exist_ok=True,parents=True)
assert source.stat().st_size==665020472
level=a.level;target,size={0:(30000,2048),1:(20000,1024),2:(12000,1024)}[level]
dest=root/f'office_boucle_chair_clean_LOD{level}.glb'
assert not dest.exists() and not (drive/dest.name).exists(), 'Frozen output already exists'
payload=torch.load(source,map_location='cuda',weights_only=False)
started=time.monotonic();torch.cuda.reset_peak_memory_stats()
print('EXPORT_START',level,target,size,'remesh=True resolution=512',flush=True)
glb=export_glb(vertices=payload['vertices'],faces=payload['faces'],attr_volume=payload['attrs'],coords=payload['coords'],attr_layout=payload['layout'],voxel_size=payload['voxel_size'],aabb=[[-.5,-.5,-.5],[.5,.5,.5]],decimation_target=target,texture_size=size,remesh=True,remesh_band=1,remesh_project=0,verbose=True)
# Preserve geometry and own baked UV atlas; dielectric cloth, no two-sided concealment.
glb.visual.material.doubleSided=False
glb.visual.material.metallicFactor=0.0
glb.visual.material.roughnessFactor=.88
glb.visual.material.metallicRoughnessTexture=None
glb.export(str(dest),extension_webp=False);shutil.copy2(dest,drive/dest.name)
report={'level':level,'target_triangles':target,'actual_triangles':len(glb.faces),'texture_size':size,'file':dest.name,'bytes':dest.stat().st_size,'seconds':time.monotonic()-started,'peak_reserved_gib':torch.cuda.max_memory_reserved()/1024**3,'independent_atlas':True,'share_lod0_material':False,'remesh':True,'remesh_resolution':512,'cleanup_before_atlas':True,'status':'candidate_pending_visual_review'}
(drive/f'export_LOD{level}.json').write_text(json.dumps(report,indent=2));print('CLEAN_LOD_EXPORTED',json.dumps(report),flush=True)
