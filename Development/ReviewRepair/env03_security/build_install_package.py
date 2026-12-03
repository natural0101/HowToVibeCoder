"""Read-only project audit and staged package creation. Never installs."""
from pathlib import Path
import json,hashlib,re,struct,collections,shutil,subprocess
BASE=Path(__file__).parent
PROJECT=Path(r'C:\Users\se-20\.gemini\antigravity\scratch\HowToVibeCoder_Unity')
OUT=BASE/'safe_wall_package';OUT.mkdir(exist_ok=True)
MODEL='Assets/Models/Floor4_CAD/f4_wall.glb';SCENE='Assets/Scenes/Floor4_Security.unity'
MATERIAL='Assets/Materials/UpperFloors/SecurityPartitionBacking.asset';SOURCE='BuildTools/generate_upper_floors_cad.py'
sha=lambda p:hashlib.sha256(p.read_bytes()).hexdigest()
guid=re.search(r'guid: (\w+)',(PROJECT/(MODEL+'.meta')).read_text()).group(1)
refs=subprocess.run(['rg','-l',guid,str(PROJECT/'Assets'),'-g','*.unity','-g','*.prefab','-g','*.asset'],capture_output=True,text=True,check=True).stdout.splitlines()
assert [Path(p).resolve()for p in refs]==[(PROJECT/SCENE).resolve()],refs
scene=(PROJECT/SCENE).read_text(encoding='utf-8-sig')
instances=[]
for block in re.split(r'(?m)^--- ',scene):
    if not block.startswith('!u!1001 ')or guid not in block:continue
    values=dict(re.findall(r"propertyPath: '?([^\r\n']+)'?\s+value: ([^\r\n]*)",block))
    instances.append(dict(id=block.splitlines()[0],position=[float(values.get('m_LocalPosition.'+a,0))for a in'xyz'],
        scale=[float(values.get('m_LocalScale.'+a,1))for a in'xyz'],meshOverrides=[k for k in values if k=='m_Mesh'],materialOverridePaths=[k for k in values if k.startswith('m_Materials')]))
assert len(instances)==60
def metrics(p):
    data=p.read_bytes();n=struct.unpack_from('<I',data,12)[0];j=json.loads(data[20:20+n]);ps=j['meshes'][0]['primitives']
    return dict(triangles=sum(j['accessors'][p['indices']]['count']//3 for p in ps),sections=len(ps),materials=[m['name']for m in j['materials']],bytes=len(data))
before=metrics(PROJECT/MODEL);after=metrics(BASE/MODEL);count=len(instances)
tracked=[]
for rel in [SCENE,MODEL,MATERIAL,SOURCE,'Assets/Scripts/Editor/DepartmentWallMaterialBuilder.cs','Assets/Scripts/Editor/UpperFloorSceneBuilder.cs']:
    for candidate in [rel,rel+'.meta']:
        p=PROJECT/candidate
        if p.exists():tracked.append(dict(path=candidate,sha256=sha(p),mutated=candidate in [SCENE,MODEL,SOURCE]))
patch=next(p for p in json.loads((BASE/'source_patches.json').read_text())if p['purpose']=='ENV03 wall module')
current=(PROJECT/SOURCE).read_text(encoding='utf-8-sig');assert current.count(patch['old'])==1
shutil.copy2(BASE/MODEL,OUT/'candidate.glb')
manifest=dict(version=1,project=str(PROJECT),model=MODEL,scene=SCENE,material=MATERIAL,source=SOURCE,modelGuid=guid,
    instanceCount=count,expectedTriangles=after['triangles'],expectedMaterialNames=after['materials'],candidateSha256=sha(OUT/'candidate.glb'),trackedFiles=tracked,
    oldFunction=patch['old'],newFunction=patch['new'])
(OUT/'manifest.json').write_text(json.dumps(manifest,indent=2),encoding='utf-8')
audit=dict(status='SOURCE_AUDIT_PASS_NOT_INSTALLED',instances=instances,meshOverrideCount=sum(len(i['meshOverrides'])for i in instances),
    before=before,after=after,instanceCount=count,totalTrianglesBefore=count*before['triangles'],totalTrianglesAfter=count*after['triangles'],
    totalTriangleDelta=count*(after['triangles']-before['triangles']),totalSectionsBefore=count*before['sections'],totalSectionsAfter=count*after['sections'],
    sectionDelta=count*(after['sections']-before['sections']),scaleGroups=dict(collections.Counter(str(i['scale'])for i in instances)),
    referenceScope=refs,batchCaveat='Sections are theoretical full-visibility base-pass submissions before batching, NOT measured draw calls. Shadows/additional passes/culling/SRP/static batching change actual counts.',
    transientProfilerCaveat='Compare candidate clones to original-mesh clones; production static batching can differ. Keep frame cap and quality fixed; report unavailable GPU timers as unavailable.')
(OUT/'source_cost_audit.json').write_text(json.dumps(audit,indent=2),encoding='utf-8')
print(json.dumps({k:v for k,v in audit.items()if k not in['instances','referenceScope']},indent=2))
