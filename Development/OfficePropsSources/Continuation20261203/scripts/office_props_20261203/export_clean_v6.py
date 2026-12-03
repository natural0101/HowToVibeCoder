"""Cloud export v6: reuse decoded source, skip expansion remesh, fresh per-LOD bake."""
from pathlib import Path
import argparse,gc,json,time,shutil
import torch,o_voxel,inspect
# Cap remesh resolution only. Attribute sampling remains on the original voxel grid.
source_code=inspect.getsource(o_voxel.postprocess.to_glb)
old="resolution = grid_size.max().item()"
assert source_code.count(old)==1
source_code=source_code.replace(old,"resolution = min(512, grid_size.max().item())")
namespace=dict(o_voxel.postprocess.__dict__);exec(source_code,namespace)
export_glb=namespace["to_glb"]
p=argparse.ArgumentParser();p.add_argument('--level',type=int,required=True);a=p.parse_args()
torch.set_num_threads(2)
torch.cuda.set_per_process_memory_fraction(.90,0)
source=Path('/content/vibe_candidates/office_boucle_chair_clean_lods/decoded_mesh.pt')
drive=Path('/content/drive/MyDrive/3D_Studio_Colab/HowToVibeCoder_OfficeProps_20261203/clean_atlas_v6')
root=Path('/content/vibe_candidates/office_boucle_chair_clean_v6');root.mkdir(exist_ok=True,parents=True);drive.mkdir(exist_ok=True,parents=True)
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
report={'level':level,'target_triangles':target,'actual_triangles':len(glb.faces),'texture_size':size,'file':dest.name,'bytes':dest.stat().st_size,'seconds':time.monotonic()-started,'peak_reserved_gib':torch.cuda.max_memory_reserved()/1024**3,'independent_atlas':True,'share_lod0_material':False,'remesh':True,'remesh_resolution':512,'status':'candidate_pending_visual_review'}
(drive/f'export_LOD{level}.json').write_text(json.dumps(report,indent=2));print('CLEAN_LOD_EXPORTED',json.dumps(report),flush=True)
