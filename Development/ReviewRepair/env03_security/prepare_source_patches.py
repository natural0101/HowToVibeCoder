from pathlib import Path
import ast,json,hashlib,difflib,struct
ROOT=Path(r'C:\Users\se-20\.gemini\antigravity\scratch\HowToVibeCoder_Unity')
STAGE=Path(__file__).parent
upper=ROOT/'BuildTools/generate_upper_floors_cad.py';floor2=ROOT/'BuildTools/generate_floor2_cad.py'
source=upper.read_text(encoding='utf-8-sig');lines=source.splitlines(keepends=True)
node=next(n for n in ast.parse(source).body if isinstance(n,ast.FunctionDef)and n.name=='f4wall')
old=''.join(lines[node.lineno-1:node.end_lineno]).rstrip('\n')
prototype=(STAGE/'build_cpu_modules.py').read_text(encoding='utf-8');prototype_lines=prototype.splitlines(keepends=True)
fn=next(n for n in ast.parse(prototype).body if isinstance(n,ast.FunctionDef)and n.name=='wall')
body=''.join(prototype_lines[fn.lineno:fn.end_lineno]).replace('box(', '_cassette_box(')
body=body.replace("    backing=mat('Gunmetal anodized',(22,27,32),.7,.3) # Existing builder override remains compatible.","    backing=black # Preserve the exact material slot expected by DepartmentWallMaterialBuilder.")
new='''def f4wall():
    # Replacement cassettes and real edge closures; preserve old collision envelope exactly.
    def _cassette_box(name,center,size,material,bevel=.004):
        o=box(name,center,size,material,bevel)
        for modifier in o.modifiers:
            if modifier.type=='BEVEL':modifier.segments=2
        return o
'''+body
patches=[dict(path=str(upper),purpose='ENV03 wall module',old=old,new=new.rstrip('\n')),
 dict(path=str(upper),purpose='F3/F4 glass frame butt joint',old="for z in [.025,2.975]:box('Cage crossbar',(0,0,z),(3,.13,.05),black,.004)",new="for z in [.025,2.975]:box('Cage crossbar',(0,0,z),(2.88,.13,.05),black,.004)"),
 dict(path=str(floor2),purpose='F2 glass frame butt joint',old="for z in [.03,4.37]:box('Facade transom',(0,0,z),(4,.13,.06),black,.005)",new="for z in [.03,4.37]:box('Facade transom',(0,0,z),(3.88,.13,.06),black,.005)")]
for path in [upper,floor2]:
    original=path.read_text(encoding='utf-8-sig');updated=original
    for patch in [p for p in patches if p['path']==str(path)]:
        if updated.count(patch['old'])==1:
            updated=updated.replace(patch['old'],patch['new'])
            patch['state']='pending'
        else:
            assert updated.count(patch['new'])==1,patch['purpose']+' source drift'
            patch['state']='already_applied'
    ast.parse(updated)
    (STAGE/path.name).write_text(updated,encoding='utf-8')
    (STAGE/(path.name+'.diff')).write_text(''.join(difflib.unified_diff(original.splitlines(True),updated.splitlines(True),fromfile=str(path),tofile='staged/'+path.name)),encoding='utf-8')
(STAGE/'source_patches.json').write_text(json.dumps(patches,indent=2),encoding='utf-8')
def metrics(path):
    b=path.read_bytes();n=struct.unpack_from('<I',b,12)[0];j=json.loads(b[20:20+n]);prims=j['meshes'][0]['primitives'];acc=j['accessors']
    lows=[acc[p['attributes']['POSITION']]['min']for p in prims];highs=[acc[p['attributes']['POSITION']]['max']for p in prims]
    return dict(min=[min(x[i]for x in lows)for i in range(3)],max=[max(x[i]for x in highs)for i in range(3)],
        triangles=sum(acc[p['indices']]['count']//3 for p in prims),primitives=len(prims),materials=j['materials'],sha256=hashlib.sha256(b).hexdigest())
checks=[]
for rel in ['Assets/Models/Floor4_CAD/f4_wall.glb','Assets/Models/Floor2_CAD/f2_window_bay.glb','Assets/Models/Floor3_CAD/f3_server_cage.glb']:
    before=metrics(ROOT/rel);after=metrics(STAGE/rel)
    delta=max(abs(a-b)for k in ['min','max']for a,b in zip(before[k],after[k]));assert delta<1e-6,(rel,delta)
    if 'f4_wall'not in rel:assert before['materials']==after['materials'],rel+' material drift'
    checks.append(dict(asset=rel,before=before,after=after,maxBoundsDelta=delta,exactMaterialMatch=before['materials']==after['materials']))
(STAGE/'source_and_bounds_receipt.json').write_text(json.dumps(dict(status='PASS_CPU_ONLY_PENDING_VISUAL',assets=checks),indent=2),encoding='utf-8')
print(json.dumps([dict(asset=c['asset'],boundsDelta=c['maxBoundsDelta'],trianglesBefore=c['before']['triangles'],trianglesAfter=c['after']['triangles'],materialMatch=c['exactMaterialMatch'])for c in checks]))
