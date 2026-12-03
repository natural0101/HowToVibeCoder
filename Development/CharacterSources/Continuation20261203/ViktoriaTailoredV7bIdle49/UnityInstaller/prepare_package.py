"""Prepare only staging guards/entrypoints; never writes Assets or launches Unity."""
from pathlib import Path
import json,struct,hashlib,subprocess
P=Path('C:/Users/se-20/.gemini/antigravity/scratch/HowToVibeCoder_Unity')
S=Path(__file__).parent;C=S.parent.parent/'models/candidates/viktoria_collar_v7b_20261203'
sha=lambda p:hashlib.sha256(p.read_bytes()).hexdigest()
frozen=json.loads((C/'package_hashes.json').read_text())
assert all(sha(C/n)==h for n,h in frozen.items()),'Frozen candidate changed'
def glb(p):
 b=p.read_bytes();n=struct.unpack_from('<I',b,12)[0];j=json.loads(b[20:20+n]);binary=b[28+n:]
 images=[]
 for image in j.get('images',[]):
  v=j['bufferViews'][image['bufferView']];start=v.get('byteOffset',0);images.append({'name':image.get('name'),'mime':image['mimeType'],'sha256':hashlib.sha256(binary[start:start+v['byteLength']]).hexdigest()})
 return j,images
models=[];definitions=[]
for lod in [0,1,2]:
 name=f'Viktoria_LOD{lod}_{"Idle" if lod==0 else "Neutral"}.glb';p=C/name;j,images=glb(p)
 assert len(j['meshes'])==29 and all(len(s['joints'])==49 for s in j['skins'])
 assert [a['name'] for a in j.get('animations',[])]==(['Idle'] if lod==0 else [])
 definitions.append({'materials':j['materials'],'textures':j.get('textures',[]),'samplers':j.get('samplers',[]),'images':images})
 models.append({'lod':lod,'source':p.as_posix(),'sha256':sha(p),'destination':'Assets/Models/Floor4_Characters/f4_hr_viktoria'+('' if lod==0 else f'_lod{lod}')+'.glb',
 'triangles':sum(j['accessors'][prim['indices']]['count']//3 for mesh in j['meshes'] for prim in mesh['primitives'])})
assert definitions[0]==definitions[1]==definitions[2],'LODs do not share identical source material/texture definitions'
animation=['Assets/Generated/CharacterAnimation/f4_hr_viktoria_2c3c0d88_Idle.anim','Assets/Generated/CharacterAnimation/f4_hr_viktoria_2c3c0d88_Idle.controller']
touched=['Assets/Scenes/Floor4_Security.unity']+[m['destination'] for m in models]+animation
touched=[q for p in touched for q in [p,p+'.meta']]
guarded=touched+['Assets/Scripts/Editor/CharacterAnimationBuilder.cs','Assets/Scripts/Runtime/Floor4/Floor4Station.cs','Assets/Scripts/Runtime/Floor4/Floor4Director.cs']
guards=[{'path':p,'exists':(P/p).is_file(),'sha256':sha(P/p) if (P/p).is_file() else None} for p in guarded]
assert (P/models[0]['destination']).is_file()
assert all(not (P/m['destination']).exists() and not (P/(m['destination']+'.meta')).exists() for m in models[1:]),'Installer only supports fresh far-LOD paths'
manifest={'status':'PREPARED_NOT_EXECUTED','project':P.as_posix(),'gitHead':subprocess.check_output(['git','rev-parse','HEAD'],cwd=P,text=True).strip(),'models':models,'canonicalGuid':'2c3c0d887cba344419b14c874dccde36','touched':touched,'guards':guards,'animationAssets':animation,'sharedMaterialTextureProof':definitions[0],'thresholds':[.18,.08,0],
 'acceptance':'LOD0 collar front/profile/deform candidate pass; small undercollar gap remains Unity lighting gate. Far LOD visuals and performance remain pending.'}
(S/'manifest.json').write_text(json.dumps(manifest,indent=2)+'\n')
source=(S/'Installer.cs').read_text();package=S.as_posix()
for name,call in [('check',f'ViktoriaV7bInstaller.Check("{package}")'),('install',f'ViktoriaV7bInstaller.Install("{package}", "{package}/transactions/" + System.DateTime.UtcNow.ToString("yyyyMMdd_HHmmss_fff"))'),('verify','ViktoriaV7bInstaller.Verify()')]:
 (S/(name+'.cs')).write_text(source+'\nreturn '+call+';\n')
print(json.dumps({'status':manifest['status'],'models':models,'sameMaterialAndImageHashes':True,'guardFiles':len(guards)},indent=2))
