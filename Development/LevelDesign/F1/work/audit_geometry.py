import json,re,pathlib,math
repo=pathlib.Path(__file__).resolve().parents[4]
scene=(repo/'Assets/Scenes/Floor1_Entropic.unity').read_text(encoding='utf-8-sig')
chunks=re.split(r'^--- !u!',scene,flags=re.M)[1:]
gos={}; trs={}; prefabs=[]
def vec(s,k):
 m=re.search(r'^  '+k+r': \{([^}]+)\}',s,re.M)
 return {a:float(b) for a,b in re.findall(r'(\w+): ([\d.eE+\-]+)',m[1])} if m else None
for c in chunks:
 head=c.split('\n',1)[0]; typ=int(head.split(' ')[0]); fid=int(re.search(r'&(\d+)',head)[1])
 if typ==1:
  name=re.search(r'^  m_Name: (.*)$',c,re.M)
  if name:gos[fid]={'name':name[1],'active':re.search(r'm_IsActive: (\d+)',c)[1]}
 elif typ==4 and ' stripped' not in head:
  go=int(re.search(r'm_GameObject: \{fileID: (\d+)\}',c)[1]); parent=int(re.search(r'm_Father: \{fileID: (\d+)\}',c)[1]); trs[fid]={'go':go,'parent':parent,'position':vec(c,'m_LocalPosition'),'scale':vec(c,'m_LocalScale'),'rotation':vec(c,'m_LocalRotation')}
 elif typ==1001:
  nm=re.search(r'propertyPath: m_Name\n\s+value: (.+)',c)
  if nm and any(a in nm[1] for a in ['MacBook','Arsenal','Bug_Tracker','Coffee','Contract','NorthElevator','Prop_','TechDoor_']):
   vals=dict(re.findall(r'propertyPath: (\S+)\n\s+value: (.*)',c));prefabs.append({'name':nm[1],'modifications':vals})
selected=[]
for fid,t in trs.items():
 go=gos.get(t['go'],{});n=go.get('name','')
 if any(a in n for a in ['WallBay_','ElevatorCoreWall','GalleyDesk','QuarantineGate','GlassLeaf','OfficeWall_','FoyerSideSolid','AtriumPane_','HR_Veronika_TarotBooth','Player_FPS','ElevatorCallStation','ElevatorBoss_AIAgent','Floor1_Architecture','Floor1_Props_And_Stations','DestructibleBossArenaWall','TravertinePillar']):
  if 'OfficeWall_' in n and not n.endswith('SolidWall'):continue
  ancestors=[];p=t['parent']
  while p in trs:
   pt=trs[p]; ancestors.append({'name':gos.get(pt['go'],{}).get('name','?'),'position':pt['position'],'rotation':pt['rotation'],'scale':pt['scale']});p=pt['parent']
  selected.append({'name':n,'active':go.get('active'),**t,'ancestors':ancestors})
out=pathlib.Path(__file__).parent/'fresh_audit'
out.mkdir(exist_ok=True)
(out/'scene_geometry_extracted.json').write_text(json.dumps({'objects':selected,'prefabs':prefabs},ensure_ascii=False,indent=2),encoding='utf-8')
for a in selected:
 if not any(w in a['name'] for w in ['WallBay','AtriumPane','Pillar','ElevatorCoreWall']): print(a['name'],a['position'],a['scale'],a['rotation'],[b['name'] for b in a['ancestors']])
layout=json.loads((repo/'Assets/Config/Floor1_Layout.json').read_text(encoding='utf-8-sig'))
def xyz(v):return [v[k] for k in ['x','y','z']]
def simple(o):return {'name':o['name'],'position':xyz(o['position']),'size':xyz(o['scale']),'rotation':o['rotation'],'parent':o['ancestors'][0]['name'] if o['ancestors'] else None}
prefabmap={p['name']:p['modifications'] for p in prefabs}
furniture=[]
for i,p in enumerate(layout['officeProps']):
 n=f"Prop_{i}_{p['kind']}"; t=next((v for v in trs.values() if gos.get(v['go'],{}).get('name')==n),None)
 if t:furniture.append({'name':n,'kind':p['kind'],'position':xyz(t['position']),'plan_size_from_json':p['size'],'yaw_json':p.get('rotationYawDeg',0),'position_verified':'scene Transform'})
 elif n in prefabmap:
  v=prefabmap[n];pos=[float(v.get('m_LocalPosition.'+a,p['position'][j])) for j,a in enumerate('xyz')]
  furniture.append({'name':n,'kind':p['kind'],'position':pos,'plan_size_from_json':p['size'],'yaw_json':p.get('rotationYawDeg',0),'position_verified':'scene prefab override'})
gates=[simple(o) for o in selected if o['name']=='GlassLeaf']
core_walls=[simple(o) for o in selected if o['name'].startswith('ElevatorCoreWall') and 'lintel' not in o['name']]
audit={
 'status':'Read-only source reconstruction; not a runtime survey; no Unity launch or repo edits',
 'provenance':{'json':'Assets/Config/Floor1_Layout.json','scene':'Assets/Scenes/Floor1_Entropic.unity','builder':'Assets/Scripts/Editor/Floor1SceneBuilder.cs','parity':'Assets/Scripts/Editor/Floor1SceneBuilder.Parity.cs','coordinates':'Unity world X/Z in metres; north is -Z; ToV3 copies without flip; scene architecture/props roots identity'},
 'bounds':layout['bounds'], 'zones_json_not_walls':layout['zones'],
 'walls_json_verified_centres':layout['interiorWallBays'],
 'core_walls_scene':core_walls,
 'additional_solid_walls_scene':[simple(o) for o in selected if 'SolidWall' in o['name']],
 'north_glazing':{'z':-7.4,'x_intervals':[[-38,-14.4],[14.4,38]],'height':4.48,'description':'16 installed glass panes, eight each flank; not an empty corridor'},
 'gates_scene':gates,
 'boss_wall':{'center':[0,2.1,-15.8],'size':[8.2,4.2,.24],'destructible':True},
 'pillars':layout['pillars'],
 'galley_desks':[simple(o) for o in selected if o['name'].startswith('GalleyDesk')],
 'important_points':{
 'spawn':[-8.4,-3.75,-2],'stairs_opening_xz':[-6.8,.6,-3.2,4.8],'stairs_exit':[-3.2,0,1.4],
 'office_entry_portal':{'center':[0,0,5.2],'width':3.7,'open':True},
 'HR':[0,.025,14.03],'shop':[-6.1,0,14.7],'bug_terminal':[-3.1,0,10.85],'coffee':[2.96,0,12.22],'contracts':[-3.16,0,14.38],
 'WiFi_actual':[-12.4,0,7.7],'WiFi_JSON_outdated':[3.6,0,10.2],
 'north_repair_panel':[-1.82,1.38,-8.874],'north_cabin_escape':[1.52,1.38,-8.166],
 'Guru_spawn_runtime':[-15,0,7],'boss_initial':[0,.05,-6.4]},
 'stair_guardrails_builder':[
 {'center':[-5,.55,4.82],'size':[3.75,1.1,.12]},
 {'center':[-6.82,.55,2.7],'size':[.12,1.1,4.3]},
 {'center':[-3.18,.55,3.45],'size':[.12,1.1,2.8]}],
 'basement_hall_builder':{'floor_y':-3.8,'xz_bounds':[-10,-5.4,2,5.4],'stairs_flight1_x':-5.9,'stairs_flight2_x':-4.1,'stairs_z_span':[.8,3.8],'stair_width':1.62,'landing_y':-1.9,'stairs_exit_xz':[-3.2,1.4]},
 'furniture_scene_verified_positions':furniture,
 'room_doors_json':layout['roomDoors'],
 'recommendations':[
 'Use current scene positions, not JSON alone. MacBook is in west wing; opening West after bait activation requires moving bait into base as explicit proposal, otherwise keep West after net.',
 'Show stairs/ground hall as separate inset or dashed below-floor outline; spawn is not on F1 floor surface.',
 'Draw real z=5.2 entrance wall with 3.7m central portal and open door leaves, plus stair rail walls.',
 'Draw all twelve gate leaves as 3 control groups: West three, East three, North six. North line z=-7.4 closes whole northern area, not merely two z=-15.8 doors.',
 'Zones are semantic bounds, not enclosed rooms. Do not invent meeting-suite walls from zones: builder explicitly skips outboard MeetingDesk/MeetingGlass.',
 'Main map can focus functional core z=-24..20 but show whole 76x76 outline in overview; do not pretend z=20 is full building perimeter.',
 'Furniture symbols may be simplified. JSON size values are not exact mesh extents after atomic workstation replacements; label diagram as source-derived schematic, not collision survey.',
 'Path to repair panel must pass North gate at x=-7.05 or +7.05, z=-7.4 and go around side of elevator core; never draw straight through core from foyer.',
 'HR and four playable desks are reachable from west via gates at z=14.5 or z=5.2; nearest first-seating desk (-14.5,5.5) does not need east.'
 ]}
(out/'geometry_audit.json').write_text(json.dumps(audit,ensure_ascii=False,indent=2),encoding='utf-8')
print('AUDIT',out/'geometry_audit.json','furniture',len(furniture),'gate leaves',len(gates))
