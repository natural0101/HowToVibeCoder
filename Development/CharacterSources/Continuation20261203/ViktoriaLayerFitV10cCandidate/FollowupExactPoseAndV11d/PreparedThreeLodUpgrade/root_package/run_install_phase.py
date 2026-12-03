"""ROOT ONLY. Run inside owned live_editor, after far visual review and strict preflight."""
from pathlib import Path
import sys,time,json
s=Path(__file__).parent;sys.path.insert(0,str(s.parents[1]))
from cli import command
print(command('editor','set_auto_tick','--enabled','true','--interval-ms','50','--persist','false'),flush=True)
guard=s/'open_clean_scene.cs';guard.write_text('if(UnityEditor.EditorApplication.isPlayingOrWillChangePlaymode || UnityEditor.EditorApplication.isCompiling || UnityEditor.EditorApplication.isUpdating) throw new System.Exception("Stable Edit required"); for(int i=0;i<UnityEngine.SceneManagement.SceneManager.sceneCount;i++) if(UnityEngine.SceneManagement.SceneManager.GetSceneAt(i).isDirty) throw new System.Exception("Dirty scene"); UnityEditor.SceneManagement.EditorSceneManager.OpenScene("Assets/Scenes/Floor4_Security.unity"); return true;')
print(command('script','eval','--file',guard,'--timeout','12',timeout=25),flush=True)
start=time.monotonic();result=command('script','eval','--file',s/'install.cs','--timeout','60',timeout=75);print(result,flush=True)
receipt={'status':'INSTALL_PHASE_RETURNED_ROOT_EXIT_RECOVERY_AND_VISUAL_PENDING','seconds':time.monotonic()-start,'result':result};(s/'last_install_phase_receipt.json').write_text(json.dumps(receipt,indent=2));assert isinstance(result,dict) and result.get('status')=='V11D_THREE_GLB_IN_PLACE_UPGRADE_VERIFIED_VISUAL_PENDING',result
