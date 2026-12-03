from pathlib import Path
import hashlib
s=Path(__file__).parent
candidate=s.parents[1]/'models/candidates/viktoria_layer_fit_v10c_20261203'
digest=lambda p:hashlib.sha256(p.read_bytes()).hexdigest()
t=(s/'ScopedV9Preview.cs').read_text().replace('ViktoriaScopedV9Preview','ViktoriaScopedV10cPreview').replace('ViktoriaCandidateCaptureV9','ViktoriaCandidateCaptureV10c').replace('viktoria_wrist_neckline_v9_20261203','viktoria_layer_fit_v10c_20261203').replace('1a7aafd6c51602d14d146a87a0709bb221c1374cf7fe620f1541bada0c8c8ab8',digest(candidate/'Viktoria_LOD0_Idle_Time0.glb')).replace('af74fb1c27c0b7755cd39d0618e051ac2486f786ed961aeff593a054fdd8f551',digest(candidate/'transient_mesh_patch.json'))
t=t.replace('patch.meshes.Length==4','patch.meshes.Length==6').replace('new[]{"Jacket_Body","Jacket_Collar","Hand_L","Hand_R"}','new[]{"Jacket_Body","Jacket_Collar","Hand_L","Hand_R","Shirt_Cuff_L","Shirt_Cuff_R"}').replace('for(int m=0;m<4;m++)','for(int m=0;m<6;m++)').replace('four meshes','six meshes').replace('four-mesh','six-mesh').replace('FOUR_MESH','SIX_MESH').replace('25OtherModules','23OtherModules').replace('TRANSIENT_V9','TRANSIENT_V10C')
(s/'ScopedV10cPreview.cs').write_text(t)
c=(s/'CandidateCaptureV9.cs').read_text().replace('ViktoriaCandidateCaptureV9','ViktoriaCandidateCaptureV10c').replace('TRANSIENT_V9','TRANSIENT_V10C')
(s/'CandidateCaptureV10c.cs').write_text(c)
text=c+'\n'+t;imports='\n'.join(dict.fromkeys(l for l in text.splitlines() if l.startswith('using ')));bodies='\n'.join(l for l in text.splitlines() if not l.startswith('using '))
for view in ['cuff_threequarter','collar_threequarter','full_threequarter_left']:
 (s/('preview_v10c_'+view+'.cs')).write_text(imports+'\n'+bodies+'\nreturn ViktoriaScopedV10cPreview.Run("'+view+'","C:/Users/se-20/AppData/Local/Temp/teamon-codex-artifacts/vibecoder-review-characters/viktoria-v7b-installed/v10c_'+view+'.png");\n')
(s/'compile_v10c_preview.py').write_text((s/'compile_v9_preview.py').read_text().replace('CandidateCaptureV9','CandidateCaptureV10c').replace('ScopedV9Preview','ScopedV10cPreview').replace('compile_receipt.json','v10c_compile_receipt.json'))
(s/'run_v10c_preview_phase.py').write_text((s/'run_v9_preview_phase.py').read_text().replace('preview_v9_','preview_v10c_').replace('v9_preview_phase_receipt','v10c_preview_phase_receipt').replace('TRANSIENT_NORMAL_AB_CAPTURED_REVIEW_PENDING','TRANSIENT_V10C_CAPTURED_REVIEW_PENDING'))
print('V10c strict six-mesh preview prepared; root only')
