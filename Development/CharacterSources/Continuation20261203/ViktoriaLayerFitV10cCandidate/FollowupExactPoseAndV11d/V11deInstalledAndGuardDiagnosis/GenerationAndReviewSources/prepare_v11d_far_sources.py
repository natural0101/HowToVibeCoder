from pathlib import Path
import shutil,hashlib
s=Path(__file__).parent;base=s.parents[1]/'models/candidates';out=base/'viktoria_inner_shirt_fit_v11d_lods_20261203';out.mkdir(exist_ok=True)
for name in ['Viktoria_LOD0_Idle.blend','Viktoria_LOD0_Idle_Time0.glb']:
 src=base/'viktoria_inner_shirt_fit_v11d_20261203'/name;dst=out/name;assert not dst.exists();shutil.copy2(src,dst);assert dst.read_bytes()==src.read_bytes()
t=(s/'build_scoped_v11d.py').read_text();t=t.replace("src=base/'viktoria_layer_fit_v10c_20261203'","src=base/'viktoria_layer_fit_v10c_lods_20261203'").replace("out=base/'viktoria_inner_shirt_fit_v11d_20261203'","out=base/'viktoria_inner_shirt_fit_v11d_lods_20261203'")
t=t.replace("'Viktoria_LOD0_Idle_Time0.glb'","f'Viktoria_LOD{lod}_Idle_Time0.glb'").replace("'Viktoria_LOD0_Idle.blend'","f'Viktoria_LOD{lod}_Idle.blend'").replace("'source_repair_receipt.json'","f'lod{lod}_source_repair_receipt.json'").replace("'shirt_vertex_changes.json'","f'lod{lod}_shirt_vertex_changes.json'")
t=t.replace("'base':'V10c'","'base':'V10c own farLOD','lod':lod")
(s/'build_v11d_far_lod.py').write_text(t)
for lod in [1,2]:(s/f'build_v11d_lod{lod}.py').write_text('from pathlib import Path\nlod='+str(lod)+'\nexec((Path(__file__).parent/"build_v11d_far_lod.py").read_text())\n')
print('V11dLOD0 exact copy; far LOD recipes prepared')
