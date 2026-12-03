from pathlib import Path
import sys,os,subprocess
if '--worker' not in sys.argv:raise SystemExit(subprocess.run([sys.executable,'-X','utf8',__file__,'--worker'],env=dict(os.environ,OPENBLAS_NUM_THREADS='2',OMP_NUM_THREADS='2'),timeout=120).returncode)
s=Path(__file__).parent
exec((s/'verify_scoped_v10c.py').read_text().split('old=GLB(')[0])
base=s.parents[1]/'models/candidates';out=base/'viktoria_layer_fit_v10c_lods_20261203';rows=[]
script=(s/'verify_scoped_v10c.py').read_text();checks=script[script.index('for node in old.j'):script.index("(out/'export_regression_receipt.json')")]
for lod in [1,2]:
 old=GLB(base/'viktoria_collar_v7b_20261203'/f'Viktoria_LOD{lod}_Idle.glb');new=GLB(out/f'Viktoria_LOD{lod}_Idle_Time0.glb');rows=[];exec(checks);report['lod']=lod
 (out/f'lod{lod}_export_regression_receipt.json').write_text(json.dumps(report,indent=2));print(json.dumps({k:v for k,v in report.items() if k not in ['meshRows','animationSamplerTimeRanges']}))
