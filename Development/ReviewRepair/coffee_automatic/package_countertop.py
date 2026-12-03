from pathlib import Path
import json,hashlib,difflib
S=Path(__file__).parent
P=Path(r'C:\Users\se-20\.gemini\antigravity\scratch\HowToVibeCoder_Unity')
sha=lambda p:hashlib.sha256(p.read_bytes()).hexdigest()
relative='Assets/Scripts/Editor/Floor2SceneBuilder.Fitout.cs'
source=(P/relative).read_text(encoding='utf-8-sig')
old='''            var coffee=Place("prop_coffee_machine",new Vector3(-22,1.04f,17.5f),180,folder:"Assets/Models/Environment/");
            var coffeeRenderers=coffee.GetComponentsInChildren<Renderer>();if(coffeeRenderers.Length>0){var b=coffeeRenderers[0].bounds;foreach(var r in coffeeRenderers)b.Encapsulate(r.bounds);coffee.transform.localScale*=.55f/Mathf.Max(.01f,b.size.y);GroundModel(coffee,1.02f);}'''
new='''            var coffee=Place("prop_coffee_automatic_countertop",new Vector3(-22,1.02f,17.5f),180,folder:"Assets/Models/Environment/");
            GroundModel(coffee,1.02f);'''
assert source.count(old)==1,'Expected coffee placement changed'
updated=source.replace(old,new)
(S/'floor2_countertop.patch').write_text(''.join(difflib.unified_diff(source.splitlines(True),updated.splitlines(True),fromfile='a/'+relative,tofile='b/'+relative)),encoding='utf-8')
model='prop_coffee_automatic_countertop.glb'
report=json.loads((S/'audit_countertop.json').read_text())
assert sha(S/model)==report['sha256']
manifest={'model':model,'sha256':report['sha256'],'sourceModelSHA':sha(S/'prop_coffee_machine.glb'),'runtime':'Assets/Models/Environment/'+model,'mirror':'3D_Handoff_Floor1/04_out_glb_from_3d_chat/Environment/'+model,'sourcePatch':{'path':relative,'baseSHA':sha(P/relative),'old':old,'new':new}}
(S/'manifest_countertop.json').write_text(json.dumps(manifest,indent=2),encoding='utf-8')
print('COUNTERTOP_PACKAGE_READY',report['sha256'])
