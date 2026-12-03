"""ROOT ONLY: existing bounded live_editor launch plus guaranteed closed-Editor transaction recovery."""
from pathlib import Path
import argparse,runpy,subprocess,sys,json,hashlib,psutil,os,time
from post_exit_recovery import recover
p=argparse.ArgumentParser();p.add_argument('--allow-root-install',action='store_true');args=p.parse_args();assert args.allow_root_install,'Explicit root launcher flag required'
s=Path(__file__).parent;live=s.parent.parent/'live_editor.py';qa=live.parent.parent/'qa-session-state.pickle'
assert live.is_file() and qa.is_file(),'Existing bounded launcher and fresh QA snapshot required'
assert not any((p.info['name'] or '').lower() in ['unity.exe','howtovibecoder.exe'] for p in psutil.process_iter(['name'])),'Another Unity/Player is active'
before=set(s.glob('upgrade_*/transaction_backup'))
project=Path('C:/Users/se-20/.gemini/antigravity/scratch/HowToVibeCoder_Unity').resolve()
launch_failure=None;results=[]
marker=s/'active_root_wrapper.json'
marker.write_text(json.dumps({'pid':os.getpid(),'started':time.time(),'status':'ACTIVE','package':str(s.resolve())}))
try:
    # This file owns no Unity process itself. The unmodified approved launcher owns desktop,
    # Job Object, 180-second watchdog and exact QA state restoration.
    runpy.run_path(str(live),run_name='__main__')
except BaseException as e:
    launch_failure=e
finally:
    assert not any((p.info['name'] or '').lower()=='unity.exe' for p in psutil.process_iter(['name'])),'Editor still present; closed-Editor restoration refused'
    results=recover(s,project,set(s.glob('upgrade_*/transaction_backup'))-before)
    print(json.dumps({'rootWrapperResults':results},indent=2),flush=True)
    marker.write_text(json.dumps({'pid':os.getpid(),'status':'EXITED','results':results}))
if launch_failure:raise launch_failure
if any(r['status']=='FAILED_INSTALL_CLOSED_EDITOR_RESTORED' for r in results):raise SystemExit(2)
