from pathlib import Path
import struct,json,hashlib,math
S=Path(__file__).parent;R=Path('C:/Users/se-20/.gemini/antigravity/scratch/HowToVibeCoder_Unity')
paths={'hero_installed':R/'Assets/Models/Hero/Hero90s_Unity.glb','hero_rest_v6':S/'grip_candidate/rig_rest_v6/Hero_Fingers.glb','shotgun_v6':S/'grip_candidate/review_shotgun_v6/Hero_Shotgun_Rigged.glb','uzi_hands_installed':R/'Assets/Models/Weapons/fps_hands_uzi.glb','uzi_installed':R/'Assets/Models/Weapons/weapon_uzi_90s.glb','viktoria_installed':R/'Assets/Models/Floor4_Characters/f4_hr_viktoria.glb','viktoria_v4':S.parent/'models/candidates/viktoria_modular_cpu_v4_20261203/portrait_candidate.glb'}
rows={}
for label,path in paths.items():
 raw=path.read_bytes();n=struct.unpack_from('<I',raw,12)[0];d=json.loads(raw[20:20+n]);b=raw[28+n:]
 def acc(i):
  a=d['accessors'][i];v=d['bufferViews'][a['bufferView']];ct={5120:'b',5121:'B',5122:'h',5123:'H',5125:'I',5126:'f'}[a['componentType']];cnt={'SCALAR':1,'VEC2':2,'VEC3':3,'VEC4':4,'MAT4':16}[a['type']];sz=struct.calcsize(ct)*cnt;offset=v.get('byteOffset',0)+a.get('byteOffset',0)
  return [struct.unpack_from('<'+ct*cnt,b,offset+j*v.get('byteStride',sz)) for j in range(a['count'])]
 checks=[]
 for node in d['nodes']:
  if 'mesh' not in node:continue
  mesh=d['meshes'][node['mesh']];wrong=0;bad=0;unweighted=0;count=0
  if 'skin' in node:
   names=[d['nodes'][i].get('name','') for i in d['skins'][node['skin']]['joints']]
   for p in mesh['primitives']:
    if 'WEIGHTS_0' not in p['attributes']:continue
    for weights,joints in zip(acc(p['attributes']['WEIGHTS_0']),acc(p['attributes']['JOINTS_0'])):
     count+=1
     if abs(sum(weights)-1)>1e-4:bad+=1
     if sum(weights)<1e-6:unweighted+=1
     side='Left' if node.get('name')=='MODULE_Hand_L' else ('Right' if node.get('name')=='MODULE_Hand_R' else None)
     if side and any(w>1e-6 and names[j].startswith('Right' if side=='Left' else 'Left') for w,j in zip(weights,joints)):wrong+=1
  checks.append({'name':node.get('name'),'skinned':'skin' in node,'weightedVertices':count,'invalidWeightSums':bad,'unweighted':unweighted,'crossSideVertices':wrong})
 rows[label]={'path':str(path),'sha256':hashlib.sha256(raw).hexdigest(),'bytes':len(raw),'triangles':sum(d['accessors'][p['indices']]['count']//3 for m in d.get('meshes',[]) for p in m['primitives'] if 'indices' in p),'skins':[len(s['joints']) for s in d.get('skins',[])],'animations':[a.get('name') for a in d.get('animations',[])],'checks':checks}
(S/'acceptance_20261203/glb_audit.json').write_text(json.dumps(rows,indent=2))
for k,v in rows.items():print(k,json.dumps({a:b for a,b in v.items() if a not in ['path','sha256','checks']}))
for k in ['hero_rest_v6','shotgun_v6']:
 assert all(x['invalidWeightSums']==x['unweighted']==x['crossSideVertices']==0 for x in rows[k]['checks'])
print('V6_EXPORTED_WEIGHT_CHECK_PASS')
