"""CPU/offline filesystem tests confined to a fresh staging fixture directory."""
import ast
import hashlib
import importlib.util
import json
from pathlib import Path
import uuid
from unittest.mock import patch

HERE = Path(__file__).resolve().parent
source = HERE / 'verify_installer_v2.py'
ast.parse(source.read_text(encoding='utf-8'))
spec = importlib.util.spec_from_file_location('installer_helper', source)
helper = importlib.util.module_from_spec(spec); spec.loader.exec_module(helper)
fixture = HERE / ('checks_' + uuid.uuid4().hex[:8]); fixture.mkdir()
roots = {name: fixture/name for name in ['programs','common_programs','desktop','common_desktop']}
for path in roots.values(): path.mkdir()
paths, groups = helper.shortcut_scope(roots)
checks = []
def check(condition, name):
    assert condition, name
    checks.append(name)
assert len(paths) == 8
with patch.object(helper.win32process, 'CreateProcess', side_effect=AssertionError('Native launch forbidden')) as launch, patch.object(helper, 'restore_registry', side_effect=AssertionError('Owner registry writes forbidden')):
    # Existing owner shortcuts survive exact content replacement by the installer.
    paths[0].parent.mkdir(); paths[0].write_bytes(b'owner stable game shortcut')
    paths[2].write_bytes(b'owner stable uninstall shortcut')
    paths[6].write_bytes(b'owner desktop shortcut')
    foreign = paths[0].parent/'Foreign.lnk'; foreign.write_bytes(b'Never touch this file')
    baseline = helper.snapshot_shortcuts(paths, groups)
    for path in paths: path.parent.mkdir(parents=True, exist_ok=True); path.write_bytes(b'test installer temp shortcut')
    check(helper.restore_shortcuts(baseline,paths,groups), 'exact restore after all eight game shortcuts changed')
    check(paths[0].read_bytes()==b'owner stable game shortcut', 'game StartMenu restored')
    check(paths[2].read_bytes()==b'owner stable uninstall shortcut', 'localized uninstall shortcut restored')
    check(paths[6].read_bytes()==b'owner desktop shortcut', 'desktop shortcut restored')
    check(not paths[1].exists() and not paths[7].exists(), 'new English/common desktop game links removed')
    check(foreign.read_bytes()==b'Never touch this file', 'foreign file inside product group preserved')
    check(not groups[1].exists(), 'new empty common product group removed without recursion')
    # Missing owner shortcut is recreated; no wildcard matching.
    paths[0].unlink()
    check(helper.restore_shortcuts(baseline,paths,groups) and paths[0].read_bytes()==b'owner stable game shortcut', 'deleted owner game shortcut restored')
    # Corrupted recovery scope must fail before touching existing shortcuts.
    wrong=dict(baseline); wrong['files']={**baseline['files'],str(foreign):None}
    try: helper.restore_shortcuts(wrong,paths,groups)
    except RuntimeError: checks.append('foreign recovery path refused before writes')
    else: raise AssertionError('foreign scope accepted')
    check(foreign.read_bytes()==b'Never touch this file', 'foreign bytes unchanged after rejected recovery')
    try: helper.guard_link(foreign,paths)
    except RuntimeError: checks.append('nonallowlisted direct path refused')
    else: raise AssertionError('foreign direct path accepted')
    # A new group containing a foreign file cannot be recursively deleted.
    groups[1].mkdir(); extra=groups[1]/'Other.txt'; extra.write_bytes(b'preserve')
    check(helper.restore_shortcuts(baseline,paths,groups) and extra.read_bytes()==b'preserve', 'nonempty newly created product group retained')
    payload=fixture/'payload';payload.mkdir();(payload/'HowToVibeCoder.exe').write_bytes(b'fake fixture, never execute')
    (payload/'debug.pdb').write_bytes(b'excluded');(payload/'keep.dat').write_bytes(b'shipping')
    debug=payload/'Build_BurstDebugInformation_DoNotShip';debug.mkdir();(debug/'trace.txt').write_bytes(b'excluded')
    check(set(helper.payload(payload))=={'HowToVibeCoder.exe','keep.dat'}, 'shipping payload exclusions match installer')
    launch.assert_not_called();checks.append('zero native process creation and zero owner registry writes')
report={'status':'OFFLINE_SHORTCUT_RESTORE_CHECKS_PASS','checks':checks,'count':len(checks),
        'helperSha256':hashlib.sha256(source.read_bytes()).hexdigest(),'unityOrInstallerOrPlayerLaunched':False,
        'ownerShortcutOrRegistryMutation':False,'fixture':str(fixture),'liveInstallerVerification':'NOT_RUN_BY_WORKER'}
(HERE/'checks.json').write_text(json.dumps(report,indent=2),encoding='utf-8')
print(json.dumps(report))
