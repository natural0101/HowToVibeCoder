"""CPU evidence from actual scene; does not launch Unity or claim live ray acceptance."""
from pathlib import Path
import re,json,hashlib
R=Path('C:/Users/se-20/.gemini/antigravity/scratch/HowToVibeCoder_Unity')
B=Path(__file__).parent
path=R/'Assets/Scenes/Floor4_Security.unity'
text=path.read_text(encoding='utf-8-sig')
blocks={int(re.match(r'--- !u!\d+ &(\d+)',b)[1]):b for b in re.split(r'(?=^--- !u!)',text,flags=re.M) if b.startswith('--- !u!')}
instance=blocks[2056247860]
values=dict(re.findall(r'propertyPath: ([^\n]+)\n\s+value: ([^\n]*)',instance))
assert values['m_Name']=='f4_glass_rail'
assert [float(values['m_LocalPosition.'+a]) for a in 'xyz']==[8,3.2,-19]
assert abs(float(values['m_LocalRotation.y'])-.7071068)<1e-8
box=blocks[2056247863]
def vec(b,key):
 return [float(v) for v in re.search(key+r': \{x: ([^,]+), y: ([^,]+), z: ([^}]+)',b).groups()]
size=vec(box,'m_Size');center=vec(box,'m_Center')
# The prefab parent is identity in this actual scene.
parent=blocks[1327239530]
assert vec(parent,'m_LocalPosition')==[0,0,0] and vec(parent,'m_LocalScale')==[1,1,1]
assert 'm_LocalRotation: {x: 0, y: 0, z: 0, w: 1}' in parent
assert 'm_Father: {fileID: 0}' in parent
worldcenter=[8+center[2],3.2+center[1],-19-center[0]]
worldsize=[size[2],size[1],size[0]]
origin=vec(blocks[1500654788],'m_LocalPosition')
assert origin==[5,4.3,-22]
def intersect(target):
 low,high=0.,1.
 for i in range(3):
  a=worldcenter[i]-worldsize[i]/2;b=worldcenter[i]+worldsize[i]/2;d=target[i]-origin[i]
  if abs(d)<1e-9:
   if not a<=origin[i]<=b:return None
  else:
   u,v=sorted(((a-origin[i])/d,(b-origin[i])/d));low=max(low,u);high=min(high,v)
   if low>high:return None
 return [origin[i]+low*(target[i]-origin[i]) for i in range(3)]
prior=[10.0268478,4.27999973,-16.916935];candidate=[10,4.28,-22]
hit=intersect(prior);assert hit is not None and intersect(candidate) is None
receipt={'status':'PASS_CPU_SERIALIZED_RAIL_INTERSECTION','scene_sha256':hashlib.sha256(path.read_bytes()).hexdigest(),'collider_file_id':2056247863,'collider_world_center':worldcenter,'collider_world_size':worldsize,'drone_origin':origin,'prior_stationary_torso':prior,'prior_segment_hit':hit,'candidate_torso':candidate,'candidate_same_rail_hit':None,'scope':'One actual obstructing box proved. Runtime healingLines must still check every current collider before damage wait. No live acceptance.'}
(B/'geometry_receipt.json').write_text(json.dumps(receipt,indent=2)+'\n',encoding='utf-8')
print(json.dumps(receipt,indent=2))
