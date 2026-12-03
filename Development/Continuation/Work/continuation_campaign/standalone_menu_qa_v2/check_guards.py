"""Exercise launcher rejection paths with native process creation forbidden."""
import contextlib
import importlib.util
import io
import json
from pathlib import Path
import sys
from unittest.mock import patch, Mock

HERE = Path(__file__).resolve().parent
spec = importlib.util.spec_from_file_location('driver', HERE / 'run_menu_review.py')
driver = importlib.util.module_from_spec(spec); spec.loader.exec_module(driver)
fixture = HERE / 'guard-fixture'
fixture.mkdir(exist_ok=True)
exe = fixture / 'HowToVibeCoder.exe'
exe.write_bytes(b'Not an executable. CPU-only guard fixture. Never launch.')
wrong_exe = fixture / 'wrong-name.exe'; wrong_exe.write_bytes(b'Never launch.')
args = ['driver', '--exe', str(exe), '--assembly-sha256', 'a' * 64, '--resolution', '1920x1080']
results = []

def reject(name, expected, argv, patches):
    with contextlib.ExitStack() as stack:
        stack.enter_context(patch.object(sys, 'argv', argv))
        sentinel = stack.enter_context(patch.object(driver.win32process, 'CreateProcess', side_effect=AssertionError('Forbidden process creation')))
        for item in patches: stack.enter_context(item)
        error = io.StringIO(); stack.enter_context(contextlib.redirect_stderr(error))
        try: driver.main()
        except SystemExit as ex: assert ex.code == 2, (name, ex.code)
        else: raise AssertionError('Guard failed to reject: ' + name)
        assert expected in error.getvalue(), error.getvalue()
        sentinel.assert_not_called()
        results.append({'name': name, 'rejected': True, 'processCreated': False})

reject('wrong_product', 'Only this product', [*args[:2], str(wrong_exe), *args[3:]], [])
reject('wrong_assembly', 'differs from requested build', args, [patch.object(driver, 'sha', return_value='b' * 64)])
reject('active_editor_or_player', 'is active', args, [patch.object(driver, 'sha', return_value='a' * 64), patch.object(driver, 'players_or_editors', return_value=[123])])
real_exists = Path.exists
root_snapshot = driver.WORK / 'qa-session-state.pickle'
reject('unrestored_snapshot', 'un-restored root', args, [patch.object(driver, 'sha', return_value='a' * 64), patch.object(driver, 'players_or_editors', return_value=[]),
       patch.object(Path, 'exists', lambda p: True if p == root_snapshot else real_exists(p))])
lock = Mock()
reject('existing_driver_lock', 'owns the state lock', args, [patch.object(driver, 'sha', return_value='a' * 64), patch.object(driver, 'players_or_editors', return_value=[]),
       patch.object(Path, 'exists', lambda p: False if p == root_snapshot else real_exists(p)),
       patch.object(driver.win32event, 'CreateMutex', return_value=lock), patch.object(driver.win32api, 'GetLastError', return_value=183)])
lock.Close.assert_called_once()
report = {'status': 'GUARD_REJECTIONS_PASS', 'cases': results, 'stateWrites': False, 'nativeLaunches': 0}
(HERE / 'guard-checks.json').write_text(json.dumps(report, indent=2), encoding='utf-8')
print(json.dumps(report))
