from pathlib import Path
import re,json,csv,math
base=Path(__file__).parent
root=Path('C:/Users/se-20/.gemini/antigravity/scratch/HowToVibeCoder_Unity')
proof=Path('C:/Users/se-20/AppData/Local/Temp/teamon-codex-artifacts/vibecoder-continuation-campaign/20261203_103634')
scene=(root/'Assets/Scenes/Floor3_Fintech.unity').read_text(encoding='utf-8-sig')
blocks=re.split(r'(?=--- !u!)',scene)
matches=[]
for block in blocks:
    if 'value: f3_trading_terminal_0\n' not in block:continue
    def prop(name):return float(re.search(r'propertyPath: '+re.escape(name)+r'\s+value: (\S+)',block)[1])
    xyz=[prop('m_LocalPosition.'+a) for a in 'xyz']
    if xyz!=[0,0,-7]:continue
    cid=re.search(r'addedObject: \{fileID: (\d+)\}',block)[1]
    collider=next(b for b in blocks if b.startswith('--- !u!65 &'+cid+'\n'))
    def vec(name):return [float(x) for x in re.search(name+r': \{x: ([^,]+), y: ([^,]+), z: ([^}]+)',collider).groups()]
    matches.append({'position':xyz,'rotation':[prop('m_LocalRotation.'+a) for a in 'xyzw'],'size':vec('m_Size'),'center':vec('m_Center'),'collider_id':cid})
assert len(matches)==1
b=matches[0];assert b['rotation']==[0,0,0,1]
rows=list(csv.DictReader((proof/'frames.csv').open()))
p=[float(rows[-1][a]) for a in 'xyz'];c=[a+v for a,v in zip(b['position'],b['center'])]
d=[max(0,abs(p[i]-c[i])-b['size'][i]/2) for i in [0,2]]
distance=math.hypot(*d);uncertainty=math.sqrt(2)*.0005
assert distance-uncertainty>.4 and distance+uncertainty<.415
receipt={'status':'DIAGNOSED_STATIC_SCENE_AND_FRAME_TRACE','terminal':b,'last_position_rounded_1mm':p,'horizontal_distance_to_box':distance,'rounding_distance_uncertainty':uncertainty,'controller_radius':.4,'edge_padding_radius':.415,'actual_body_clear_even_with_rounding':True,'padded_body_overlaps_even_with_rounding':True,'root_cause':'QA Edge treats a start overlap of the 15mm safety margin as blocked in every direction; recovery calls the same strict Edge, so cannot escape even though actual capsule fits. Static box corner, not crowd.','candidate':'Only recovery invokes existing CombatEdge proof (actual body overlap/sweep clear, padded endpoint clear, reverse padded sweep restricted to original start contact in last45mm). Endpoint/intermediate Clear, floor/hazards and normal navigation Edge remain unchanged.','requires_live':'Runtime Physics proof and actual keyboard escape to valve; no scene/collider change.'}
(base/'f3_terminal_diagnosis.json').write_text(json.dumps(receipt,indent=2),encoding='utf-8')
print(json.dumps(receipt,indent=2))
