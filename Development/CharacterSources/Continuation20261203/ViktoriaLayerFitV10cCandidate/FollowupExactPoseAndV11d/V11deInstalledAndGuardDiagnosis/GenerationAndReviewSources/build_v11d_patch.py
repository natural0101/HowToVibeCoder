from pathlib import Path
import sys
sys.argv.append('--worker');s=Path('D:/Codex/2026-11-30/x20/work/review_repair/hero_modular/viktoria_hem_collar_review');exec((s/'verify_scoped_v8.py').read_text(encoding='utf-8-sig').split('old=GLB(')[0]);base=s.parent.parent/'models/candidates';out=base/'viktoria_inner_shirt_fit_v11d_20261203';old=GLB(base/'viktoria_collar_v7b_time0_20261203/Viktoria_LOD0_Idle_Time0.glb');new=GLB(out/'Viktoria_LOD0_Idle_Time0.glb');rows=[]
for name in ['Jacket_Body','Jacket_Collar','Hand_L','Hand_R','Shirt_Cuff_L','Shirt_Cuff_R','Jacket_Sleeve_L','Jacket_Sleeve_R','Shirt_Body']:
 a=old.mesh(name)['primitives'][0];b=new.mesh(name)['primitives'][0];r={'name':name,'referencePositions':old.acc(a['attributes']['POSITION']).tolist(),'referenceIndices':old.acc(a['indices']).ravel().tolist(),'positions':new.acc(b['attributes']['POSITION']).tolist(),'normals':new.acc(b['attributes']['NORMAL']).tolist(),'indices':new.acc(b['indices']).ravel().tolist(),'referenceJoints':old.acc(a['attributes']['JOINTS_0']).tolist(),'referenceWeights':old.acc(a['attributes']['WEIGHTS_0']).tolist(),'joints':new.acc(b['attributes']['JOINTS_0']).tolist(),'weights':new.acc(b['attributes']['WEIGHTS_0']).tolist()}
 for k in b['attributes']:
  assert k in ['POSITION','NORMAL','JOINTS_0','WEIGHTS_0','TEXCOORD_0'],(name,k)
 if 'TEXCOORD_0' in b['attributes']:r['uv']=new.acc(b['attributes']['TEXCOORD_0']).tolist()
 rows.append(r)
doc={'sourceSha256':hashlib.sha256(old.b).hexdigest(),'candidateSha256':hashlib.sha256(new.b).hexdigest(),'jointNames':[new.j['nodes'][i]['name'] for i in new.j['skins'][0]['joints']],'meshes':rows};p=out/'transient_mesh_patch.json';p.write_text(json.dumps(doc,separators=(',',':')));print('PATCH',p.stat().st_size,hashlib.sha256(p.read_bytes()).hexdigest())
