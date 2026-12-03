from pathlib import Path
import os,sys,subprocess
if '--worker' not in sys.argv:raise SystemExit(subprocess.run([sys.executable,'-X','utf8',__file__,'--worker'],env=dict(os.environ,OPENBLAS_NUM_THREADS='2',OMP_NUM_THREADS='2'),timeout=120).returncode)
s=Path(__file__).parent;script=s.parent/'viktoria_hem_collar_review/verify_scoped_v11d.py';exec(script.read_text().split('old=GLB(')[0]);s=Path(__file__).parent;d=json.loads((s/'preflight_20261203_114647_563.json').read_text());m=json.loads((s/'manifest.json').read_text());repo=Path(m['project']);rows=[]
for model in m['models']:
 g=GLB(repo/model['target']);dirty={r['name'] for r in d['dirtyAssets'] if r['type']=='UnityEngine.Mesh' and r['path']==model['target']}
 for mesh in g.j['meshes']:
  counts=np.concatenate([(g.acc(p['attributes']['WEIGHTS_0'])>1e-8).sum(1) for p in mesh['primitives']]);rows.append({'lod':model['lod'],'mesh':mesh.get('name'),'dirty':mesh.get('name') in dirty,'minInfluences':int(counts.min()),'maxInfluences':int(counts.max())})
report={'status':'OFFLINE_CORRELATION_NOT_CAUSATION','rows':rows};(s/'dirty_weight_correlation.json').write_text(json.dumps(report,indent=2));print(json.dumps([r for r in rows if r['lod']==0]))
