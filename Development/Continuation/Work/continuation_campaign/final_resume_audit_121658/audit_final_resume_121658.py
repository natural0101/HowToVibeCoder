"""Read-only owning source, actual scene, authored parent and native frame audit."""
from pathlib import Path
import json,hashlib,os,re,csv,struct
B=Path(__file__).parent;R=Path('C:/Users/se-20/.gemini/antigravity/scratch/HowToVibeCoder_Unity');P=Path(os.environ['TEMP'])/'teamon-codex-artifacts/vibecoder-continuation-campaign';O=B/'final_resume_audit_121658';O.mkdir(exist_ok=True)
def sha(p):return hashlib.sha256(p.read_bytes()).hexdigest()
paths=['Assets/Scripts/Runtime/Narrative/LunEmergencyExitPresentation.cs','Assets/Scripts/Runtime/Narrative/LunNarrative.cs','Assets/Scripts/Runtime/Core/GameSaveSystem.cs','Assets/Scripts/Runtime/Floor4/Floor4Director.cs','Assets/Scripts/Runtime/Floor4/Floor4Station.cs','Assets/Scenes/Floor4_Security.unity','Assets/Models/Environment/elevator_lobby_facade_floor4.glb']
src=[(R/p).read_text(encoding='utf-8-sig') for p in paths[:6]]
exit,story,save,director,station,scene=src
for token in ['phase=Phase.Open;openElapsed=6.3f','Mathf.Abs(local.x)<1.15f && local.z<-.55f && local.z>-4.3f && local.y<2f','if(passageRequested && openElapsed>=6.3f) Finish();','phase=Phase.Complete; Director.CompleteFloor();','phase=Phase.Idle; elapsed=activeTotal=openElapsed=0;']:
 assert token in exit,token
assert 'public const int ExitOpened = 1 << 11;' in story
assert 'gsm.CurrentFloor == 4 && CampaignProgress.Active?.FloorFinished == true ? GameScreen.Victory' in save
assert 'Finished = true;' in director and 'bool saved = GameSaveSystem.SaveNow();' in director and 'g.SetScreen(GameScreen.Victory);' in director
assert 'GameStateManager.Instance.CurrentScreen == GameScreen.Playing' in station
blocks={int(re.match(r'--- !u!\d+ &(\d+)',b)[1]):b for b in re.split(r'(?=^--- !u!)',scene,flags=re.M) if b.startswith('--- !u!')}
instance=blocks[393467038];values=dict(re.findall(r'propertyPath: ([^\n]+)\n\s+value: ([^\n]*)',instance))
assert values['m_Name']=='elevator_lobby_facade_floor4'
assert [float(values['m_LocalPosition.'+a]) for a in 'xyz']==[0,0,-23]
assert [float(values['m_LocalRotation.'+a]) for a in 'xyzw']==[0,0,0,1]
assert 'Portal: {fileID: 393467039}' in blocks[393467041]
assert 'm_TransformParent: {fileID: 1327239530}' in instance
assert 'm_LocalPosition: {x: 0, y: 0, z: 0}' in blocks[1327239530] and 'm_LocalScale: {x: 1, y: 1, z: 1}' in blocks[1327239530]
data=(R/paths[-1]).read_bytes();length,kind=struct.unpack_from('<II',data,12);assert kind==0x4E4F534A
gltf=json.loads(data[20:20+length]);roots=gltf['scenes'][gltf.get('scene',0)]['nodes']
for n in roots:
 node=gltf['nodes'][n]
 assert node.get('scale',[1,1,1])==[1,1,1],node
parent=json.loads((P/'20261203_121658/campaign-input-report.json').read_text(encoding='utf-8-sig'));cp=Path(parent['checkpointPath']);saved=json.loads(cp.read_text(encoding='utf-8-sig'));upper=json.loads(saved['UpperFloorProgress'])
assert sha(cp)==parent['checkpointSha256']=='bc25e3ef2fc79bff8081d67a3acea7c42bb27b55630cd76d5cc5ee64a24483d5'
assert saved['StoryBeatsMask']&2048 and not upper['Finished'] and upper['Boss']['Defeated'] and upper['Verdict']==1
pos=saved['PlayerPos'];local=[pos['x'],pos['y'],pos['z']+23]
inside=lambda p:abs(p[0])<1.15 and -4.3<p[2]<-.55 and p[1]<2
assert inside(local)
frames=list(csv.DictReader((P/'20261203_121658/frames.csv').open(encoding='utf-8-sig')))
entered=[r for r in frames if r['screen']=='Playing' and inside([float(r['x']),float(r['y']),float(r['z'])+23])]
assert entered
lastoutside=next(r for r in reversed(frames[:frames.index(entered[0])]) if r['screen']=='Playing' and not inside([float(r['x']),float(r['y']),float(r['z'])+23]))
final=json.loads((P/'20261203_122102/campaign-input-report.json').read_text(encoding='utf-8-sig'))
assert final['status']=='CAMPAIGN_FINAL_REACHED' and final['resumeStateMatched'] and final['interactions']==0 and not final['plans']
receipt={'status':'EXPECTED_RESUMPTION_OF_ENTERED_OPEN_EXIT','source_sha256':{p:sha(R/p) for p in paths},'parent_checkpoint_sha256':sha(cp),'parent_finished':False,'parent_boss_defeated':True,'parent_verdict':1,'story_mask':saved['StoryBeatsMask'],'exit_opened_bit':2048,'portal_world_position':[0,0,-23],'saved_player_portal_local':local,'inside_authored_exit_zone':True,'prior_run_last_outside_row':lastoutside,'prior_run_first_inside_row':entered[0],'prior_run_inside_frames':len(entered),'flow':['RestoreProgressJson restores Finished=false and calls ResetAfterLoad','GameSaveSystem restores authored position and StoryBeatsMask, selects Playing','LunExit.Update sees saved ExitOpened, reconstructs actual open leaves and sets openElapsed6.3','Saved player is already inside authored passage zone; passageRequested=true','Finish calls CompleteFloor: Finished=true, SaveNow, Victory'],'interpretation':'Expected continuation after an already physically entered exit. Saved ExitOpened skips replay and thanks wait; eligible boss/verdict and passage geometry still gate completion. This is not a new passage in122102 and does not prove final SaveNow bytes or menu buttons.','after_boss_station_parent_121658_eligible':False,'reason':'First resumed update reaches Victory; station CanInteract requires Playing. Do not edit save bits/position or race movement before completion.','next_native_route':'From genuine120841 active boss, Fight4 to natural defeat, then station before verdict/exit, optionally nativePauseSave.','GP001_remaining':['Final saved Finished=true readback','Usable final menu/Continue readback','Exact standalone affected acceptance'],'no_assets_written':True,'no_unity_launched':True}
(O/'SOURCE_AUDIT.json').write_text(json.dumps(receipt,ensure_ascii=False,indent=2)+'\n',encoding='utf-8')
print(json.dumps({k:receipt[k] for k in ['status','saved_player_portal_local','inside_authored_exit_zone','prior_run_inside_frames','after_boss_station_parent_121658_eligible']},indent=2))
