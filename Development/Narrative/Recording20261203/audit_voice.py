"""Read-only source/audio audit. No Unity, network calls, ASR or generation."""
from pathlib import Path
import json,re,wave,hashlib,collections,ast,urllib.parse,time
S=Path(__file__).parent
P=Path('C:/Users/se-20/.gemini/antigravity/scratch/HowToVibeCoder_Unity')
OLD=Path('C:/Users/se-20/.gemini/antigravity/scratch/HowToVibeCoder/scripts')
sha=lambda p:hashlib.sha256(p.read_bytes()).hexdigest()
start=time.monotonic();manifests={};inventory=[];missing=[];unmanifested=[];metadata_diffs=[]
for folder in sorted((P/'Assets/Audio/VO').iterdir()):
 if not folder.is_dir():continue
 lang=folder.name;mf=folder/'vo_manifest.json';manifest=json.loads(mf.read_text(encoding='utf-8-sig')) if mf.exists() else {};manifests[lang]=manifest
 files={p.stem:p for p in folder.rglob('*.wav')}
 missing += [{'lang':lang,'key':k} for k in manifest if k not in files]
 unmanifested += [{'lang':lang,'key':k} for k in files if k not in manifest]
 for key,p in sorted(files.items()):
  with wave.open(str(p),'rb') as w:rate=w.getframerate();frames=w.getnframes();channels=w.getnchannels();width=w.getsampwidth();duration=frames/rate
  mt=p.with_suffix('.wav.meta');meta=mt.read_text() if mt.exists() else '';guid=re.search(r'^guid:\s*(\w+)',meta,re.M);load=re.search(r'loadType:\s*(\d+)',meta)
  row={'language':lang,'key':key,'file':p.relative_to(P).as_posix(),'bytes':p.stat().st_size,'sha256':sha(p),'durationSeconds':duration,'sampleRate':rate,'channels':channels,'sampleWidthBytes':width,'guid':guid.group(1) if guid else None,'unityLoadType':int(load.group(1)) if load else None,'manifestText':manifest.get(key,{}).get('text')};inventory.append(row)
  declared=manifest.get(key,{})
  for field,actual,tolerance in [('duration',duration,.0011),('sr',rate,0),('bytes',p.stat().st_size,0)]:
   if field in declared and abs(float(declared[field])-actual)>tolerance:metadata_diffs.append({'lang':lang,'key':key,'field':field,'manifest':declared[field],'actual':actual})
runtime=P/'Assets/Scripts/Runtime';refs=[];source_map={}
for p in runtime.rglob('*.cs'):
 t=p.read_text(encoding='utf-8-sig')
 for match in re.finditer(r'"(vo_[a-zA-Z0-9_]+)"',t):refs.append({'key':match.group(1),'file':p.relative_to(P).as_posix(),'line':t[:match.start()].count('\n')+1})
 if 'vo_' in t or p.name in ['GameAssetRegistry.cs','GameStateManager.cs']:source_map[p.relative_to(P).as_posix()]=sha(p)
keys={r['key'] for r in refs}|{f'vo_comic_{n}' for n in range(1,9)}
bylang={lang:{r['key'] for r in inventory if r['language']==lang} for lang in manifests}
missing_runtime=[{'language':lang,'key':k} for lang,found in bylang.items() for k in sorted(keys-found)]
registry=P/'Assets/Resources/GameAssetRegistry.asset';rt=registry.read_text();registry_rows=re.findall(r'- Key: (VO/[^\r\n]+)\s+Clip: \{fileID: \d+, guid: ([a-f0-9]+)',rt)
registry_map=dict(registry_rows);registry_bad=[]
for row in inventory:
 key=f'VO/{row["language"]}/{row["key"]}'
 if registry_map.get(key)!=row['guid']:registry_bad.append({'key':key,'expectedGuid':row['guid'],'registryGuid':registry_map.get(key)})
ui=(runtime/'UI/GameUIManager.cs').read_text();block=ui[ui.index('ComicCaptions ='):ui.index('// Wardrobe dynamic elements')]
strings=[json.loads(x) for x in re.findall(r'"(?:\\.|[^"\\])*"',block)];assert len(strings)==24,len(strings)
norm=lambda text:re.sub(r'\s+',' ',text or '').strip()
comic=[]
for i in range(8):
 for lang,offset in [('ru',0),('en',1)]:
  key=f'vo_comic_{i+1}';actualkey=key if key in manifests[lang] else f'vo_comic_p{i+1}';caption=strings[i*3+offset];recorded=manifests[lang].get(actualkey,{}).get('text');comic.append({'language':lang,'panel':i+1,'runtimeKey':actualkey,'caption':caption,'voiceManifestText':recorded,'normalizedTextEqual':norm(caption)==norm(recorded)})
providers=[]
for name in ['generate_studio_voices.py','generate_english_voices.py','generate_comic_voices.py']:
 p=OLD/name;t=p.read_text(encoding='utf-8-sig');tree=ast.parse(t);urls=[]
 for node in ast.walk(tree):
  if isinstance(node,ast.Constant) and isinstance(node.value,str) and node.value.startswith(('http://','https://')):
   u=urllib.parse.urlparse(node.value);urls.append(u.scheme+'://'+u.netloc+u.path)
 providers.append({'file':str(p),'sha256':sha(p),'httpEndpointsWithoutQuery':sorted(set(urls)),'docstring':ast.get_docstring(tree),'invoked':False})
totals={lang:{'wavCount':sum(r['language']==lang for r in inventory),'manifestKeys':len(manifests[lang]),'seconds':sum(r['durationSeconds'] for r in inventory if r['language']==lang),'bytes':sum(r['bytes'] for r in inventory if r['language']==lang),'notReferencedByLiteralOrComicPattern':sorted(bylang[lang]-keys)} for lang in bylang}
intro=next(r for r in inventory if r['language']=='ru' and r['key']=='vo_veronika_intro')
report={'status':'READ_ONLY_SOURCE_AND_WAV_HEADER_AUDIT','scope':'Current Unity source, VO manifests/WAVs/import metadata and serialized registry; historic generator code inspected without execution. No semantic transcription of waveform is claimed.','summary':totals,'inventory':inventory,'manifestKeysWithoutWav':missing,'wavWithoutManifest':unmanifested,'manifestHeaderMismatch':metadata_diffs,'runtimeLiteralAndComicKeysMissingPerLanguage':missing_runtime,'runtimeKeyReferences':refs,'registryVoEntries':len(registry_rows),'registryWrongOrMissingGuid':registry_bad,'comicTextComparisons':comic,'knownSourceMismatches':[{'id':'FIRST_MEETING_DIFFERENT_SPEAKER_AND_TEXT','source':'Assets/Scripts/Runtime/Entities/VeronikaBoothController.cs:170-195','trigger':'First interaction when MetVeronika=false','voiceKey':'vo_veronika_intro','voiceManifestTextRu':intro['manifestText'],'wavDurationRu':intro['durationSeconds'],'simultaneousFirstCaptionRu':'Герой: Слышь, барышня, там у входа два рыжих квадрата бастуют, а лифт внизу вообще разнесли. Чё у вас тут творится?','firstCaptionSeconds':3.9,'queuedLines':4,'cause':'SpeakLine starts old greeting; QueueDialogue immediately replaces banner with independent four-line script. QueueDialogue stores only text/duration, no voice key or speaker.','consequence':'Source schedules Veronika greeting during Hero subtitle. Remaining three dialogue turns have no linked recordings.','actualWaveformTranscriptVerified':False}],'runtimeArchitecture':{'owner':'Assets/Scripts/Runtime/Audio/StudioAudioSystem.cs','resolution':'GameAssetRegistry -> Resources -> external WAV; nonRU/EN falls back EN then RU; EN falls back RU','playback':'Separate Veronika channel; narrator and boss share narration channel and each new play stops the current clip.','dialogueQueue':'GameStateManager.QueueDialogue is banner-only, accepts text+duration without speaker/voice key.','transcriptManifestUsedAtRuntime':False},'generators':providers,'providerAvailability':{'observedLocalPort3900Listener':False,'probe':'Read-only Get-NetTCPConnection -LocalPort3900 -State Listen returned none','remoteProviderReadiness':'Not established; generators call localhost. No remote generation or local engine was started.','existingEngine':'generate_comic_voices.py docstring identifies VoiceStudio OmniVoice CUDA','currentConstraint':'Existing CUDA workflow cannot be started under the current no-local-GPU instruction.'},'languageCoverage':{'ru':bylang.get('ru') is not None,'en':bylang.get('en') is not None,'zhVoiceFolder':(P/'Assets/Audio/VO/zh').is_dir(),'zhRuntimeBehavior':'English fallback, then Russian; text can be Chinese.'},'mostValuableNextLocalStep':'Consolidate the authorized first-meeting scenario into one recording sheet with stable line ID, speaker, RU/EN/ZH text, voice key and duration policy. Resolve the text-only/old greeting mapping and comic divergence. Recording requires an available provider compatible with the no-local-GPU constraint, not another owner permission gate. Add a text-hash/voice-key consistency check before recording or rebuild.','sourceHashes':source_map,'assetEdits':False,'unityStarted':False,'generationStarted':False,'asrStarted':False,'auditSeconds':time.monotonic()-start}
(S/'VOICE_AUDIT.json').write_text(json.dumps(report,ensure_ascii=False,indent=2),encoding='utf-8')
print(json.dumps({'summary':totals,'missingManifestWav':missing,'unmanifestedWav':unmanifested,'metadataMismatchCount':len(metadata_diffs),'runtimeMissing':missing_runtime,'registryEntries':len(registry_rows),'registryIssues':registry_bad,'comicMismatchCount':sum(not r['normalizedTextEqual'] for r in comic),'sourceMismatch':'FIRST_MEETING_DIFFERENT_SPEAKER_AND_TEXT','seconds':report['auditSeconds']},ensure_ascii=False,indent=2))
