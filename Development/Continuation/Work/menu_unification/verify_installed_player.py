from pathlib import Path
import sys,json
work=Path(__file__).resolve().parents[2]
sys.path.insert(0,str(work))
import smoke_standalone
receipt=json.loads((Path(__file__).parent/'installer_receipt.json').read_text())
assert receipt['status']=='INSTALL_PAYLOAD_PASS' and receipt['uninstall_registry_restored']
smoke_standalone.EXE=Path(receipt['installed_path'])/'HowToVibeCoder.exe'
source=(work/'capture_built_menu.py').read_text()
exec(compile(source,str(work/'capture_built_menu.py'),'exec'))
