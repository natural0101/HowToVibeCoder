from pathlib import Path
import json,re
from frog_economy import OBSOLETE, RUNTIME, TEXT
base=Path(__file__).parent
root=Path(r'C:/Users/se-20/.gemini/antigravity/scratch/HowToVibeCoder_Unity')
def load(p):return json.loads(p.read_text(encoding='utf-8-sig'))
e=load(base/'Localization_RU_EN.json')['ruToEn'];z=load(base/'Localization_ZH.json')['ruToZh']
pairs=load(base/'all_pairs.json');inline=load(base/'inline_zh.json')
errors=[];findings=[]
pattern=re.compile(r'(?<!\{)\{\d+(?:,-?\d+)?(?::[^}]+)?\}(?!\})')
def slots(value):return sorted(pattern.findall(value))
# all_pairs is a historical snapshot; verify current strings instead of retired literals.
pairs['ТЕХНО-СИТИ, 2026']='TECHNO-CITY, 2026'
for key in OBSOLETE | {'МОСКВА-СИТИ, 2026'}:
    pairs.pop(key, None)
    if key in e or key in z:errors.append({'type':'obsolete_key','ru':key})
for key,eng,chi in RUNTIME + list(TEXT.values()):
    pairs[key]=eng
    if e.get(key)!=eng or z.get(key)!=chi:errors.append({'type':'frog_translation','ru':key})
for ru,en in pairs.items():
    value=inline.get(ru) or z.get(ru)
    if not value:errors.append({'type':'missing_runtime_zh','ru':ru})
    elif slots(ru)!=slots(value):errors.append({'type':'runtime_placeholder','ru':ru,'zh':value})
for ru,value in z.items():
    if re.search('[А-Яа-яЁё]',value):errors.append({'type':'cyrillic_in_zh','ru':ru,'zh':value})
    if slots(ru)!=slots(value):errors.append({'type':'table_placeholder','ru':ru,'zh':value})
    if 'Cloud Entropic Max' in value:errors.append({'type':'old_brand','ru':ru})
    # Known code commands, brands and acronyms may remain Latin; ordinary UI prose may not.
    without_tags=re.sub('<[^>]+>','',value)
    without_slots=pattern.sub('',without_tags)
    if re.search('[A-Za-z]{3,}',without_slots) and not re.search('[\u3400-\u9fff]',without_slots):
        findings.append({'type':'latin_only_review','ru':ru,'zh':value})
game=load(base/'Floor1_GameplayData.json');old=load(base/'backup/Floor1_GameplayData.json')
# Only frog prices and the capture net description changed in this revision.
for row in old['vibeCoderSpecies']:
    if row.get('isFrog'):
        row['salePrice']=row['bonusPayout']=1
net=next(row for row in old['weapons'] if row['id']=='CaptureNet')
net['detailRu'],net['detailEn'],_=TEXT[('CaptureNet','detail')]
def compare(a,b,path=''):
    if isinstance(a,dict):
        if a.keys()!=b.keys():errors.append({'type':'schema_change','path':path})
        for key in a:compare(a[key],b[key],path+'/'+key)
    elif isinstance(a,list):
        if len(a)!=len(b):errors.append({'type':'array_change','path':path})
        for i,(left,right) in enumerate(zip(a,b)):compare(left,right,path+'/'+str(i))
    elif a!=b and not path.endswith(('/hintRu','/hintEn','/bioRu','/bioEn')):
        errors.append({'type':'balance_or_unowned_change','path':path,'before':a,'after':b})
compare(old,game)
def dynamic(n,path=''):
    if isinstance(n,dict):
        for key,value in n.items():
            if key.endswith('Ru') and isinstance(value,str) and re.search('[А-Яа-яЁё]',value):
                if value not in z:errors.append({'type':'missing_dynamic_zh','path':path+'/'+key,'ru':value})
            dynamic(value,path+'/'+key)
    elif isinstance(n,list):
        for i,value in enumerate(n):dynamic(value,path+'/'+str(i))
dynamic(game)
report={'status':'PASS' if not errors else 'FAIL','runtimePairs':len(pairs),'inlineZh':len(inline),'enEntries':len(e),'zhEntries':len(z),'errors':errors,'manualLatinReview':findings}
(base/'localization_audit.json').write_text(json.dumps(report,ensure_ascii=False,indent=2),encoding='utf-8')
print(json.dumps(report,ensure_ascii=False,indent=2))
raise SystemExit(bool(errors))
