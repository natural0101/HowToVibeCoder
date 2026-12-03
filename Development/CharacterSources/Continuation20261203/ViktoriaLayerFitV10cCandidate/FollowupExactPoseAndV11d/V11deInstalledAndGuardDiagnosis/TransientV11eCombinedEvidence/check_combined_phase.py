"""Offline receipt validation and failure persistence. Never calls Unity."""
from pathlib import Path
import json,tempfile,hashlib,py_compile,uuid
from unittest.mock import patch
import run_combined_phase as phase
s=Path(__file__).parent;sha=lambda p:hashlib.sha256(p.read_bytes()).hexdigest()
dependencies=[phase.UPGRADE/'manifest.json',phase.UPGRADE/'dirty_read_probe.cs']+[phase.SOURCE/f'preview_v11e_lod2_{n}.cs' for n in phase.VIEWS]
candidate=phase.STAGE/'models/candidates/viktoria_lod2_cap_adjacency_v11e_20261203';dependencies += [candidate/'Viktoria_LOD2_Neutral.glb',candidate/'transient_lod2_mesh_patch.json']
frozen=s/'SOURCE_HASHES.json'
if frozen.exists():assert json.loads(frozen.read_text())=={str(p):sha(p) for p in dependencies},'Frozen sibling dependencies changed'
else:frozen.write_text(json.dumps({str(p):sha(p) for p in dependencies},indent=2))
py_compile.compile(str(s/'run_combined_phase.py'),doraise=True);rows=[]
with tempfile.TemporaryDirectory(prefix='receipt-tests-',dir=s) as folder:
 root=Path(folder);source=root/'dirty_read_probe_20261203_150000_000.json';dest=root/'readback.json';result={'status':'READ_ONLY_DIRTY_TRANSITION_DIAGNOSTIC','output':str(source),'initialDirty':0,'finalDirty':1};data={'status':result['status'],'owningFileHashesUnchanged':True,'assetsSaveOrReimportRequested':False,'start':[{'id':'mesh','dirty':False}],'rows':[{'id':'mesh','before':False,'afterBindRead':False,'afterJson':True}],'end':[{'id':'mesh','dirty':True}]};source.write_text(json.dumps(data));observed=phase.validate_probe(result,root,dest);assert observed['jsonSerializationNewDirty']==1 and sha(source)==sha(dest);rows.append('valid_probe_file_readback_and_copy_sha')
 for name,change in [('missing_output',{'output':str(root/'dirty_read_probe_20261203_150001_000.json')}),('output_escape',{'output':str(root.parent/'dirty_read_probe_20261203_150001_000.json')}),('wrong_summary',{'finalDirty':2}),('wrong_status',{'status':'PASS'})]:
  try:phase.validate_probe(dict(result,**change),root,dest);raise AssertionError(name+' accepted')
  except RuntimeError:rows.append(name+'_rejected')
 source.write_text('{bad json')
 try:phase.validate_probe(result,root,dest);raise AssertionError('Malformed JSON accepted')
 except json.JSONDecodeError:rows.append('malformed_json_rejected')
run_id='offline-failure-'+uuid.uuid4().hex
with patch.object(phase,'owner_budget',side_effect=RuntimeError('OFFLINE_INJECTED_NO_UNITY')):
 try:phase.main(['--run-id',run_id]);raise AssertionError('Injected failure not raised')
 except RuntimeError as e:assert str(e)=='OFFLINE_INJECTED_NO_UNITY'
saved=json.loads((s/'runs'/run_id/'phase.json').read_text());assert saved['status']=='FAIL' and saved['captures']==[] and saved['probeBeforePlayAndState'] is False and saved['error']=='OFFLINE_INJECTED_NO_UNITY';rows.append('failure_always_persists_phase_json')
report={'status':'OFFLINE_CHECKS_PASS','cases':rows,'caseCount':len(rows),'unityCalls':0,'assetsWrites':False,'frozenDependencyCount':len(dependencies),'phaseSha256':sha(s/'run_combined_phase.py')};(s/'offline_check_receipt.json').write_text(json.dumps(report,indent=2));print(json.dumps(report))
