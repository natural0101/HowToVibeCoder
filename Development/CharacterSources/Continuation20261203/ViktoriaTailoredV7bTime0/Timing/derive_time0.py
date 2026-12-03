"""Derive time-origin-only GLB. Frozen V7b and all geometry/output tracks stay untouched."""
from pathlib import Path
import json,struct,hashlib,copy
s=Path(__file__).parent
source=s.parent.parent/'models/candidates/viktoria_collar_v7b_20261203/Viktoria_LOD0_Idle.glb'
out=s.parent.parent/'models/candidates/viktoria_collar_v7b_time0_20261203';out.mkdir(exist_ok=True)
raw=source.read_bytes();assert hashlib.sha256(raw).hexdigest()=='7189d4ae282209dc471d03a4c27b1de3f5b55ed32a473711bf98c8028bc0c40d'
n,kind=struct.unpack_from('<II',raw,12);assert kind==0x4e4f534a
j=json.loads(raw[20:20+n]);original=copy.deepcopy(j);binlen,binkind=struct.unpack_from('<II',raw,20+n);assert binkind==0x004e4942
binary=bytearray(raw[28+n:28+n+binlen]);oldbinary=bytes(binary)
assert len(j['animations'])==1 and j['animations'][0]['name']=='Idle'
inputs=sorted({sampler['input'] for sampler in j['animations'][0]['samplers']})
allvalues={};spans=set()
for i in inputs:
    a=j['accessors'][i];v=j['bufferViews'][a['bufferView']];assert a['componentType']==5126 and a['type']=='SCALAR' and 'sparse' not in a
    offset=v.get('byteOffset',0)+a.get('byteOffset',0);stride=v.get('byteStride',4)
    values=[struct.unpack_from('<f',binary,offset+k*stride)[0] for k in range(a['count'])];allvalues[i]=(offset,stride,values)
origin=min(min(row[2]) for row in allvalues.values());assert abs(origin-1/24)<1e-8
rows=[]
for i,(offset,stride,values) in allvalues.items():
    assert abs(values[0]-origin)<1e-8
    adjusted=[struct.unpack('<f',struct.pack('<f',v-origin))[0] for v in values]
    assert adjusted[0]==0 and abs(adjusted[-1]-3)<1e-7
    for k,value in enumerate(adjusted):
        pos=offset+k*stride;struct.pack_into('<f',binary,pos,value);spans.update(range(pos,pos+4))
    j['accessors'][i]['min']=[min(adjusted)];j['accessors'][i]['max']=[max(adjusted)]
    rows.append({'accessor':i,'samples':len(values),'beforeMin':min(values),'beforeMax':max(values),'afterMin':min(adjusted),'afterMax':max(adjusted)})
assert len(binary)==len(oldbinary) and all(a==b or i in spans for i,(a,b) in enumerate(zip(oldbinary,binary)))
# Ensure no non-time accessor aliases the changed views; output samples/skins/geometry/images are byte-identical.
timeviews={j['accessors'][i]['bufferView'] for i in inputs}
assert not any(a.get('bufferView') in timeviews for i,a in enumerate(j['accessors']) if i not in inputs)
untouched=copy.deepcopy(j)
for i in inputs:untouched['accessors'][i]['min']=original['accessors'][i]['min'];untouched['accessors'][i]['max']=original['accessors'][i]['max']
assert untouched==original
doc=json.dumps(j,separators=(',',':'),ensure_ascii=False).encode();doc+=b' '*((-len(doc))%4)
result=struct.pack('<III',0x46546c67,2,12+8+len(doc)+8+len(binary))+struct.pack('<II',len(doc),0x4e4f534a)+doc+struct.pack('<II',len(binary),binkind)+binary
target=out/'Viktoria_LOD0_Idle_Time0.glb';target.write_bytes(result)
report={'status':'TIME_ORIGIN_ONLY_DERIVATION_CPU_PASS_UNITY_PENDING','source':str(source),'sourceSha256':hashlib.sha256(raw).hexdigest(),'output':str(target),'sha256':hashlib.sha256(result).hexdigest(),'originSecondsRemoved':origin,'timeAccessors':rows,'allAnimationOutputBytesUnchanged':True,'geometrySkinMaterialTextureBytesUnchanged':True,'nonTimingJsonUnchanged':True,'frozenSourceUnchanged':hashlib.sha256(source.read_bytes()).hexdigest()==hashlib.sha256(raw).hexdigest()}
(out/'time0_receipt.json').write_text(json.dumps(report,indent=2));(s/'time0_receipt.json').write_text(json.dumps(report,indent=2));print(json.dumps(report,indent=2))
# Exact sourcepatch for future exports only; no Blender execution or frozen source mutation.
owner=s.parent/'build_viktoria_idle49.py';text=owner.read_text(encoding='utf-8-sig');needle="export_force_sampling=True,export_frame_range=True,export_frame_step=1)";assert text.count(needle)==1
patched=text.replace(needle,"export_force_sampling=True,export_frame_range=True,export_frame_step=1,export_anim_slide_to_zero=True)")
(s/'build_viktoria_idle49.time0.py').write_text(patched,encoding='utf-8')
