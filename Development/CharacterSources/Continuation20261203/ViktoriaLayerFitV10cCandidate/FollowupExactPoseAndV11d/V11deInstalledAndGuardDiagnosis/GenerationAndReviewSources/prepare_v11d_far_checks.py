from pathlib import Path
s=Path(__file__).parent
for lod in [1,2]:
 t=(s/'check_v11d_shirt_pose.py').read_text().replace('viktoria_inner_shirt_fit_v11d_20261203','viktoria_inner_shirt_fit_v11d_lods_20261203').replace('Viktoria_LOD0_Idle.blend',f'Viktoria_LOD{lod}_Idle.blend').replace('shirt_deformation_receipt.json',f'lod{lod}_shirt_deformation_receipt.json')
 (s/f'check_v11d_lod{lod}_shirt_pose.py').write_text(t)
 t=(s/'check_v11d_preservation.py').read_text().replace('viktoria_layer_fit_v10c_20261203','viktoria_layer_fit_v10c_lods_20261203').replace('viktoria_inner_shirt_fit_v11d_20261203','viktoria_inner_shirt_fit_v11d_lods_20261203').replace('Viktoria_LOD0_Idle.blend',f'Viktoria_LOD{lod}_Idle.blend').replace('source_preservation_receipt.json',f'lod{lod}_source_preservation_receipt.json')
 (s/f'check_v11d_lod{lod}_preservation.py').write_text(t)
 t=(s/'verify_scoped_v11d.py').read_text().replace('viktoria_inner_shirt_fit_v11d_20261203','viktoria_inner_shirt_fit_v11d_lods_20261203').replace("base/'viktoria_collar_v7b_time0_20261203/Viktoria_LOD0_Idle_Time0.glb'",f"base/'viktoria_collar_v7b_20261203/Viktoria_LOD{lod}_Idle.glb'").replace("out/'Viktoria_LOD0_Idle_Time0.glb'",f"out/'Viktoria_LOD{lod}_Idle_Time0.glb'").replace('export_regression_receipt.json',f'lod{lod}_export_regression_receipt.json')
 (s/f'verify_v11d_lod{lod}_exports.py').write_text(t)
t=(s.parent/'package_viktoria_collar_v7b_neutral.py').read_text().replace("Path(__file__).parent.parent/'models/candidates/viktoria_collar_v7b_20261203'","Path(__file__).parent.parent.parent/'models/candidates/viktoria_inner_shirt_fit_v11d_lods_20261203'").replace('for lod in [0,1,2]:','for lod in [1,2]:')
(s/'package_v11d_far_neutral.py').write_text(t)
print('CHECK_RECIPES_READY')
