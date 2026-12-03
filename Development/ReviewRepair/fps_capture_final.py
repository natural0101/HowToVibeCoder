import argparse,json,os,subprocess,time
from pathlib import Path

p=argparse.ArgumentParser();p.add_argument('stage');p.add_argument('--wall-only',action='store_true');args=p.parse_args()
repo=Path(r'C:\Users\se-20\.gemini\antigravity\scratch\HowToVibeCoder_Unity')
base=Path(__file__).parent
folder=Path(os.environ['TEMP'])/'teamon-codex-artifacts/vibecoder-review-fps'/args.stage
folder.mkdir(parents=True,exist_ok=True)
def command(*bits):
 run=subprocess.run(['unity','command',*bits,'--caller','plugin','--skill','unity-cli','--project-path',str(repo),'--format','json'],text=True,encoding='utf-8',capture_output=True,timeout=60)
 if run.returncode:raise RuntimeError(run.stdout+'\n'+run.stderr)
 return run.stdout.strip()
def evalcode(code):
 path=base/'fps-current.cs';path.write_text(code,encoding='utf-8')
 return command('script','eval','--file',str(path))
setup='''using UnityEngine;
using HowToVibeCoder.Core;
using HowToVibeCoder.Player;
var g=GameStateManager.Instance;var p=PlayerFPSController.Instance;
if(!Application.isPlaying || !g || !p)throw new System.Exception("Live floor required");
g.SetScreen(GameScreen.Playing);p.RestoreSavedPose(new Vector3(-2.1f,.05f,1.85f),90f,0f,100,100);p.enabled=false;
foreach(WeaponType kind in System.Enum.GetValues(typeof(WeaponType)))g.OwnedWeaponsMask|=1<<(int)kind;
Time.timeScale=0;Application.runInBackground=true;
var wall=GameObject.Find("ReviewTemporaryWall");if(wall)Object.DestroyImmediate(wall);
return new{frame=Time.frameCount,position=p.PlayerCamera.transform.position};'''
print(evalcode(setup),flush=True)
records=[]
for weapon in ['Belt','CaptureNet','SolderingIron','MicroUzi','SawedOff']:
 cases=[(74,True)] if args.wall_only else [(60,False),(74,False),(95,False),(74,True)]
 for fov,wall in cases:
  code='''using UnityEngine;using HowToVibeCoder.Core;using HowToVibeCoder.Player;
var p=PlayerFPSController.Instance;var w=WeaponSystem.Instance;
var wall=GameObject.Find("ReviewTemporaryWall");if(wall)Object.DestroyImmediate(wall);
p.SetFov(FOV);w.Equip(WeaponType.WEAPON);w.SetSwingAnimForShowcase(0f);
if(w.EquippedWeapon!=WeaponType.WEAPON)throw new System.Exception("Requested weapon not equipped");
if(WALL){wall=GameObject.CreatePrimitive(PrimitiveType.Cube);wall.name="ReviewTemporaryWall";wall.transform.SetPositionAndRotation(p.PlayerCamera.transform.position+p.PlayerCamera.transform.forward*.38f,p.PlayerCamera.transform.rotation);wall.transform.localScale=new Vector3(3,3,.1f);}
Physics.SyncTransforms();return new{frame=Time.frameCount,weapon=w.EquippedWeapon.ToString(),fov=p.PlayerCamera.fieldOfView};'''.replace('FOV',str(fov)).replace('WEAPON',weapon).replace('WALL',str(wall).lower())
  state=evalcode(code);time.sleep(.12)
  for width,height in [(1920,1080),(1920,1200)]:
   shot=folder/f'{weapon.lower()}_fov{fov}_{"wall" if wall else "clear"}_{width}x{height}.png'
   command('capture','game_view','--source','screen','--width',str(width),'--height',str(height),'--output-path',str(shot))
   records.append({'weapon':weapon,'fov':fov,'wall':wall,'width':width,'height':height,'shot':str(shot),'state':state})
   print(shot.name,flush=True)
(folder/'index.json').write_text(json.dumps(records,indent=2),encoding='utf-8')
print(evalcode('using UnityEngine;var wall=GameObject.Find("ReviewTemporaryWall");if(wall)Object.DestroyImmediate(wall);HowToVibeCoder.Player.PlayerFPSController.Instance.enabled=true;Time.timeScale=1;return Time.frameCount;'),flush=True)
print(json.dumps({'folder':str(folder),'count':len(records)}),flush=True)
