from pathlib import Path
import json,re
from frog_economy import reconcile_frogs
base=Path(__file__).parent
root=Path(r'C:/Users/se-20/.gemini/antigravity/scratch/HowToVibeCoder_Unity')
def read(name):return json.loads((base/name).read_text(encoding='utf-8-sig'))
def save(name,value):(base/name).write_text(json.dumps(value,ensure_ascii=False,indent=2)+'\n',encoding='utf-8')
en=read('backup/Localization_RU_EN.json');zh=read('backup/Localization_ZH.json')
et=en['ruToEn'];zt=zh['ruToZh']
pairs=read('all_pairs.json')
# The source snapshot predates the canonical city name.
for table in (pairs, et, zt):
    table.pop('МОСКВА-СИТИ, 2026', None)
pairs['ТЕХНО-СИТИ, 2026']='TECHNO-CITY, 2026'
zt['ТЕХНО-СИТИ, 2026']='科技城，2026'
et.update(pairs)
zt.update(read('inline_zh.json'))
missing=read('missing_zh.json')
if (base/'zh_additions.txt').is_file():
    for line in (base/'zh_additions.txt').read_text(encoding='utf-8').splitlines():
        n,value=line.split('\t',1)
        value=value.replace(r'\n','\n').replace('薇罗妮卡','维罗妮卡').replace('爱丽丝','阿丽莎').replace('熵增大厦','熵能大厦')
        zt[missing[int(n)]['ru']]=value
else:
    # Plain text additions were not archived; recover only their listed keys.
    staged=read('Localization_ZH.json')['ruToZh']
    for entry in missing:
        ru=entry['ru']
        zt[ru]=staged[ru]
game=read('backup/Floor1_GameplayData.json')
changes = reconcile_frogs(game, et, zt)
oldtitle='HOW TO VIBE CODER - ЭТАЖ 1: ЭНТРОПИК TOWER (1994 -> 2026)'
newtitle='HOW TO VIBE CODER — ЭТАЖ 1: БАШНЯ «ЭНТРОПИК» (1994 → 2026)'
et[newtitle]='HOW TO VIBE CODER — FLOOR 1: ENTROPIC TOWER (1994 → 2026)'
zt[newtitle]='如何成为氛围程序员 — 第1层：熵能大厦（1994 → 2026）'
et.pop(oldtitle,None);zt.pop(oldtitle,None)
for key in zt:zt[key]=zt[key].replace('Cloud Entropic Max','熵能旗舰版').replace('Tabsor Pro','塔布索专业版')
zt['о неразглашении']='保密协议'
extra={
 'КЛАПАН I':('VALVE I','阀门 I'), 'КЛАПАН II':('VALVE II','阀门 II'), 'КЛАПАН III':('VALVE III','阀门 III'),
 'ЛИЧНЫЕ КЛЮЧИ':('PERSONAL KEYS','个人密钥'), 'СЕРВИСНЫЙ ТОКЕН':('SERVICE TOKEN','服务令牌'),
 '«ЭНТРОПИК» Макс ($300)':('ENTROPIC Max ($300)','熵能旗舰版（$300）'),
 'Техническая шахта':('Service shaft','维修竖井'),
 'Вернуть Северный лифт в строй в Технической части':('Restore the North Elevator in the Service Section','在技术区修复北侧电梯'),
}
for ru,(eng,chi) in extra.items():et[ru]=eng;zt[ru]=chi
dynamic_missing=[]
def dynamic(node,path=''):
    if isinstance(node,dict):
        for key,value in node.items():
            if key.endswith('Ru') and isinstance(value,str):
                eng=node.get(key[:-2]+'En')
                if eng:et[value]=eng
                if value not in zt and re.search('[А-Яа-яЁё]',value):dynamic_missing.append({'ru':value,'en':eng,'where':path+'/'+key})
            dynamic(value,path+'/'+key)
    elif isinstance(node,list):
        for i,value in enumerate(node):dynamic(value,path+'/'+str(i))
dynamic(game,'Floor1_GameplayData')
en['stats']['totalUniquePairs']=len(et);en['stats']['total']=len(et);en['stats']['csharpLocKeys']=len(pairs)
en['sourceFiles']=['Assets/Scripts/Runtime/**/*.cs','Assets/StreamingAssets/Config/Floor1_GameplayData.json','GP006 staged runtime and world signage']
zh['stats']={'totalUniquePairs':len(zt),'csharpLocKeys':len(pairs)}
save('Localization_RU_EN.json',en);save('Localization_ZH.json',zh);save('Floor1_GameplayData.json',game)
save('gameplay_text_changes.json',changes);save('dynamic_missing_zh.json',dynamic_missing)
print('RU-EN',len(et),'RU-ZH',len(zt),'dynamic missing',len(dynamic_missing))
for row in dynamic_missing:print(row)
