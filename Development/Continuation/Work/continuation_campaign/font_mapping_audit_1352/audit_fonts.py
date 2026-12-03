"""Read serialized scenes, font files and owning sources; no Unity or asset writes."""
from pathlib import Path
import json,re,hashlib,collections,datetime
import yaml
from fontTools.ttLib import TTFont
B=Path(__file__).parent;R=Path('C:/Users/se-20/.gemini/antigravity/scratch/HowToVibeCoder_Unity')
def sha(p):return hashlib.sha256(p.read_bytes()).hexdigest()
fonts={};guidmap={};cmaps={}
for p in (R/'Assets/Fonts').iterdir():
 if p.suffix.lower() not in ['.ttf','.otf','.asset']:continue
 meta=p.with_name(p.name+'.meta');m=re.search(r'^guid: (\w+)',meta.read_text(),re.M);guid=m.group(1);guidmap[guid]=p.name
 info={'path':p.relative_to(R).as_posix(),'guid':guid,'sha256':sha(p)}
 if p.suffix.lower() in ['.ttf','.otf']:
  f=TTFont(p);cmap=f.getBestCmap();cmaps[p.name]=cmap
  info.update(weight=f['OS/2'].usWeightClass,family=sorted(set(n.toUnicode() for n in f['name'].names if n.nameID==1)),internal_style=sorted(set(n.toUnicode() for n in f['name'].names if n.nameID==2)),variable='fvar' in f,include_data='includeFontData: 1' in meta.read_text(),glyphs={f'U+{ord(c):04X}':ord(c) in cmap for c in 'Ёё0123456789↑→↗★'})
 else:
  t=p.read_text(encoding='utf-8-sig');info.update(source_font_guid=re.search(r'm_SourceFontFileGUID: (\w+)',t).group(1),dynamic='m_AtlasPopulationMode: 1' in t,clear_dynamic_data_on_build='m_ClearDynamicDataOnBuild: 1' in t,character_table_empty='m_CharacterTable: []' in t,atlas=[int(re.search(r'm_AtlasWidth: (\d+)',t).group(1)),int(re.search(r'm_AtlasHeight: (\d+)',t).group(1))])
 fonts[p.name]=info
cmaps['Onest-Plate.asset']=cmaps[guidmap[fonts['Onest-Plate.asset']['source_font_guid']]]
registry=(R/'Assets/Resources/GameAssetRegistry.asset').read_text(encoding='utf-8-sig');fontblock=registry.split('  FontEntries:')[1].split('  AudioEntries:')[0]
entries=[{'key':k,'guid':g,'file':guidmap.get(g,'UNKNOWN')} for k,g in re.findall(r'- Key: ([^\r\n]+)\s+Font: \{fileID: \d+, guid: (\w+)',fontblock)]
scenes=[]
for p in sorted((R/'Assets/Scenes').glob('Floor*.unity')):
 text=p.read_text(encoding='utf-8-sig');blocks=re.split(r'^--- !u!(\d+) &(-?\d+).*\n',text,flags=re.M);names={};docs=[]
 for i in range(1,len(blocks),3):
  kind,identifier,body=blocks[i:i+3];docs.append((kind,identifier,body))
  if kind=='1':
   m=re.search(r'^  m_Name: (.*)$',body,re.M);names[identifier]=m.group(1) if m else ''
 labels=[];ui=[]
 for kind,identifier,body in docs:
  if kind not in ['114','102']:continue
  go=re.search(r'm_GameObject: \{fileID: (-?\d+)\}',body);name=names.get(go.group(1),'?') if go else '?'
  for field in ['BodyFont','DisplayFont']:
   m=re.search(r'^  '+field+r': \{fileID: \d+, guid: (\w+)',body,re.M)
   if m:ui.append({'object':name,'field':field,'font':guidmap.get(m.group(1),m.group(1))})
  m=re.search(r'(?m)^\s+(m_fontAsset|m_Font): \{fileID: (\d+)(?:, guid: (\w+))?',body)
  if not m:continue
  field,fileid,guid=m.groups();assigned=guidmap.get(guid,guid or ('UNASSIGNED' if fileid=='0' else 'BUILTIN_'+fileid))
  content=''
  for key in ['m_text','m_Text']:
   value=re.search(r'^  '+key+r': (.*?)(?=^  \w+:|\Z)',body,re.M|re.S)
   if value:
    try:content=yaml.safe_load(key+': '+value.group(1)).get(key,'') or ''
    except Exception:content=value.group(1).strip()
    break
  missing=[]
  if assigned in cmaps:
   missing=sorted(set(f'U+{ord(c):04X}' for c in content if not c.isspace() and ord(c) not in cmaps[assigned] and c not in '<>'))
  labels.append({'object':name,'component_id':identifier,'field':field,'font':assigned,'text':content,'source_cmap_missing':missing,'note':'Serialized assignment; runtime locale/other code may override'})
 scenes.append({'path':p.relative_to(R).as_posix(),'sha256':sha(p),'ui_assigned_fonts':ui,'text_count':len(labels),'font_counts':dict(collections.Counter(x['font'] for x in labels)),'labels':labels})
source_paths=['Assets/Scripts/Runtime/UI/GameUIManager.cs','Assets/Scripts/Runtime/UI/ShellTheme.cs','Assets/Scripts/Runtime/Core/LocalizationDB.cs','Assets/Scripts/Runtime/Core/WorldSignLocalizer.cs','Assets/Scripts/Runtime/Core/RuntimeModelLoader.cs','Assets/Scripts/Runtime/Core/CampaignLiftTransition.cs','Assets/Scripts/Runtime/Entities/VibeCoderNPC.cs','Assets/Scripts/Runtime/Entities/BossIntroCutsceneController.cs','Assets/Scripts/Runtime/Coop/LanCoopSession.cs','Assets/Scripts/Runtime/VFX/CombatJuiceVFX.cs','Assets/Scripts/Editor/OfficeSignageBuilder.cs','Assets/Scripts/Editor/Floor1SceneBuilder.Parity.cs','Assets/Scripts/Editor/Floor2SceneBuilder.cs','Assets/Scripts/Editor/UpperFloorSceneBuilder.cs']
sources=[]
for path in source_paths:
 p=R/path;lines=p.read_text(encoding='utf-8-sig').splitlines();hits=[{'line':i,'text':line.strip()} for i,line in enumerate(lines,1) if re.search(r'\.font\s*=|Font =|BodyFont=|DisplayFont=|GetIndieHeavyFont|GetIndieBoldFont|LoadFontOrBuiltin|GetBodyFont|GetDisplayFont|GetCjkDisplayFont|Onest-Plate|PlateFont\(',line)]
 sources.append({'path':path,'sha256':sha(p),'mapping_lines':hits})
native=R/'Development/Continuation/Work/continuation_campaign/receipts/lift_panel_134233/lift-moving-read-indicator.json';n=json.loads(native.read_text(encoding='utf-8-sig'))
receipt={'status':'READ_ONLY_SOURCE_AND_SERIALIZED_FONT_MAPPING_AUDIT','created_utc':datetime.datetime.now(datetime.timezone.utc).isoformat(),'fonts':fonts,'registered_fonts':entries,'scenes':scenes,'source_mappings':sources,'native_verified_subset':{'path':str(native),'sha256':sha(native),'scope':'lift moving phase only; rest of audit is owning source/serialized scene, no new runtime collection','font':n['font'],'font_size':n['fontSize']},'important_distinctions':['Onest-Plate.asset is dynamic1024 with empty serialized glyph table and ClearDynamicDataOnBuild; empty table does not mean missing glyphs. Source is Onest-SemiBold weight600.','Onest-Bold source is static weight700 but internal styleRegular, not evidence of Regular weight.','World plates keep original Onest-SemiBold in RU/EN and WorldSignLocalizer switches to NotoSansCJKsc-Bold in ZH.','Main indie heavy menu/buttons use RussoOne; secondary body uses Onest-Medium; HUD prompt/objective use Onest-Bold.','Generic CreateText may use assigned BodyFont/DisplayFont, not indie helpers.','NPC/coop/cutscene body labels call GetBodyFont default Onest-Bold; combat VFX uses GetDisplayFont default Unbounded-Bold; ZH resolves NotoSansCJKsc-Bold.','RuntimeModelLoader can fallback to LegacyRuntime then OS fonts if registered assets fail. Registry exists; fallback activation is not proven here.','Image/GLB-textured signage typography is raster artwork, not a Unity font assignment; requires separate pixels/source-art audit.'],'Assets_written':False,'Unity_launched':False,'whole_runtime_font_acceptance':False}
(B/'FONT_MAPPINGS.json').write_text(json.dumps(receipt,ensure_ascii=True,indent=2)+'\n',encoding='utf-8')
print(json.dumps({'status':receipt['status'],'registered_fonts':len(entries),'scenes':[{'scene':x['path'],'text_count':x['text_count'],'fonts':x['font_counts'],'ui':x['ui_assigned_fonts'],'source_missing':[{'object':l['object'],'missing':l['source_cmap_missing']} for l in x['labels'] if l['source_cmap_missing']]} for x in scenes]},ensure_ascii=True,indent=2))
