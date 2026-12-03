from pathlib import Path
import json,hashlib,shutil,datetime
base=Path(__file__).parent
root=Path(r'C:/Users/se-20/.gemini/antigravity/scratch/HowToVibeCoder_Unity')
sha=lambda p: hashlib.sha256(p.read_bytes()).hexdigest() if p.exists() else None
mapping={
 'StudioAudioSystem.cs':['Assets/Scripts/Runtime/Audio/StudioAudioSystem.cs'],
 'BreakableGlassPanel.cs':['Assets/Scripts/Runtime/Environment/BreakableGlassPanel.cs'],
 'WorldSignLocalizer.cs':['Assets/Scripts/Runtime/Core/WorldSignLocalizer.cs'],
 'Editor/StudioAudioRegressionValidator.cs':['Assets/Scripts/Editor/StudioAudioRegressionValidator.cs'],
 'Audio/THIRD_PARTY_AUDIO.md':['Assets/Audio/THIRD_PARTY_AUDIO.md'],
}
for name in ['Localization_ZH.json','Localization_RU_EN.json','Floor1_GameplayData.json']:
    mapping[name]=['Assets/StreamingAssets/Config/'+name,'Assets/Config/'+name]
for path in (base/'Audio/SFX').glob('*.wav'):mapping[path.relative_to(base).as_posix()]=['Assets/Audio/SFX/'+path.name]
entries=[];errors=[]
for source,targets in mapping.items():
    for target in targets:
        live=root/target;backup=base/'backup/tree'/target
        initial=base/'backup'/Path(source).name
        if initial.exists() and target.startswith('Assets/Scripts/Runtime') and sha(live)!=sha(initial):
            errors.append('Live source changed since candidate base: '+target)
        if live.exists():
            backup.parent.mkdir(parents=True,exist_ok=True)
            if not backup.exists():shutil.copyfile(live,backup)
        entries.append({'source':source,'target':target,'source_sha256':sha(base/source),'expected_target_sha256':sha(backup) if backup.exists() else None,'backup':backup.relative_to(base).as_posix() if backup.exists() else None})
manifest={'created_utc':datetime.datetime.now(datetime.timezone.utc).isoformat(),'project':str(root),'status':'READY_FOR_ROOT_REVIEW' if not errors else 'REBASE_REQUIRED','errors':errors,'entries':entries,'requires':['Import new WAV and 30 localized bitmap PNG assets','Rebuild GameAssetRegistry after Config and assets are imported','Rebuild all affected scenes after applying visual and GP006 changes','Run audio validator with DSP enabled, no -quit/no -noaudio','Run qa_signage_ru_en_zh.csx separately in all four floors, inspect screenshots']}
(base/'manifest.json').write_text(json.dumps(manifest,ensure_ascii=False,indent=2),encoding='utf-8')
print(manifest['status'],len(entries),'targets',errors)
