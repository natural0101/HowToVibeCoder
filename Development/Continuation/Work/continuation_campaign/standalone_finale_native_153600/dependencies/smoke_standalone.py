"""Smoke the exact Win64 build on a private desktop; never start Unity Editor.

No input, new game, save/load, settings, publication, -noaudio or resolution override.
Unity can persist Screenmanager preferences on quit, so snapshot/restore only this
product's own prefs and three save files after the owned process has exited.
"""
from __future__ import annotations

import argparse
import base64
import hashlib
import json
import math
import os
from pathlib import Path
import re
import subprocess
import sys
import time
import uuid
import winreg

import psutil
import win32api
import win32con
import win32event
import win32gui
import win32process
import win32service

PROJECT = Path(r'C:\Users\se-20\.gemini\antigravity\scratch\HowToVibeCoder_Unity')
EXE = PROJECT / 'Builds/Win64/HowToVibeCoder.exe'
WORK = Path(__file__).resolve().parent
PREF_KEY = r'Software\EntropicStudio\How to Vibe Coder'
SAVE_DIR = Path(os.environ['USERPROFILE']) / 'AppData/LocalLow/EntropicStudio/How to Vibe Coder'
SAVE_FILES = [SAVE_DIR / ('htvc_floor1_save.json' + suffix) for suffix in ('', '.bak', '.tmp')]
CRASH = re.compile(r'(?im)^.*(?:crash!!!|fatal error|a crash has been intercepted|unhandled\s+(?:managed\s+)?exception|EXCEPTION_ACCESS_VIOLATION|SIGSEGV).*$')
EXCEPTION = re.compile(r'(?m)^\s*(?:[A-Za-z_][\w]*\.)*[A-Za-z_][\w]*Exception\s*:.*$')


def sha(path: Path):
    return hashlib.sha256(path.read_bytes()).hexdigest() if path.exists() else None


def registry_snapshot(path=PREF_KEY):
    try:
        key = winreg.OpenKey(winreg.HKEY_CURRENT_USER, path, 0, winreg.KEY_READ)
    except FileNotFoundError:
        return None
    with key:
        subkeys, count, _ = winreg.QueryInfoKey(key)
        values = {}
        for i in range(count):
            name, value, kind = winreg.EnumValue(key, i)
            values[name] = (kind, value)
        children = {winreg.EnumKey(key, i): registry_snapshot(path + '\\' + winreg.EnumKey(key, i)) for i in range(subkeys)}
    return {'values': values, 'children': children}


def delete_owned_registry(path):
    current = registry_snapshot(path)
    if current is None:
        return
    for child in current['children']:
        delete_owned_registry(path + '\\' + child)
    winreg.DeleteKey(winreg.HKEY_CURRENT_USER, path)


def restore_registry(snapshot, path=PREF_KEY):
    current = registry_snapshot(path)
    if current == snapshot:
        return
    if snapshot is None:
        delete_owned_registry(path)
        return
    with winreg.CreateKeyEx(winreg.HKEY_CURRENT_USER, path, 0, winreg.KEY_SET_VALUE | winreg.KEY_QUERY_VALUE) as key:
        for name in (current or {'values': {}})['values']:
            if name not in snapshot['values']:
                winreg.DeleteValue(key, name)
        for name, (kind, value) in snapshot['values'].items():
            winreg.SetValueEx(key, name, 0, kind, value)
    for child in (current or {'children': {}})['children']:
        if child not in snapshot['children']:
            delete_owned_registry(path + '\\' + child)
    for child, state in snapshot['children'].items():
        restore_registry(state, path + '\\' + child)


def encode_registry(state):
    if state is None:
        return None
    return {'values': {name: {'kind': kind, 'value': base64.b64encode(value).decode() if isinstance(value, bytes) else value, 'binary': isinstance(value, bytes)} for name, (kind, value) in state['values'].items()},
            'children': {name: encode_registry(child) for name, child in state['children'].items()}}


def existing_players():
    result = []
    for process in psutil.process_iter(['pid', 'exe', 'name']):
        try:
            path = process.info['exe']
            if path and os.path.normcase(os.path.abspath(path)) == os.path.normcase(str(EXE.resolve())):
                result.append(process.info['pid'])
            elif process.info['name'] and process.info['name'].lower() == EXE.name.lower() and not path:
                # Do not risk restoring prefs concurrently with an uninspectable player.
                result.append(process.info['pid'])
        except (psutil.NoSuchProcess, psutil.AccessDenied):
            continue
    return result


def windows_for(desktop, pid):
    rows = []
    def collect(hwnd, _):
        try:
            _, owner = win32process.GetWindowThreadProcessId(hwnd)
            if owner == pid:
                left, top, right, bottom = win32gui.GetWindowRect(hwnd)
                rows.append({'hwnd': hwnd, 'title': win32gui.GetWindowText(hwnd), 'class': win32gui.GetClassName(hwnd), 'width': right-left, 'height': bottom-top})
        except win32gui.error:
            pass
        return True
    try:
        win32gui.EnumDesktopWindows(desktop, collect, None)
    except win32gui.error as error:
        # A fresh private desktop has no windows until Unity finishes startup.
        # Windows reports ERROR_FILE_NOT_FOUND for that empty enumeration.
        if error.winerror != 2:
            raise
    return rows


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--seconds', type=float, default=8, help='Observation AFTER readiness; minimum 8')
    parser.add_argument('--startup-timeout', type=float, default=90)
    args = parser.parse_args()
    observation = max(8., args.seconds)
    if not math.isfinite(args.seconds) or not math.isfinite(args.startup_timeout) or args.startup_timeout <= 0 or args.startup_timeout > 300 or observation > 300:
        parser.error('Use bounded startup/observation durations (0..300 seconds)')
    stamp = time.strftime('%Y%m%d_%H%M%S', time.gmtime()) + '_' + uuid.uuid4().hex[:8]
    folder = WORK / 'standalone-smoke' / stamp
    folder.mkdir(parents=True, exist_ok=False)
    log = folder / 'Player.log'
    output = folder / 'smoke.json'
    result = {'status': 'RUNNING', 'utc': stamp, 'executable': str(EXE), 'log': str(log), 'report': str(output), 'pid': None,
              'SMOKE_LAUNCH_ALIVE': False, 'requestedObservationSeconds': observation, 'observedAfterReadySeconds': 0,
              'privateDesktop': True, 'audioEnabled': True, 'crashMarkers': [], 'exceptionMarkers': [], 'errors': []}
    process = thread = desktop = None
    pref_before = None
    save_before = None
    state_captured = False
    started = time.monotonic()
    def alive():
        return process is not None and win32event.WaitForSingleObject(process, 0) == win32con.WAIT_TIMEOUT
    def read_log():
        return log.read_text(encoding='utf-8-sig', errors='replace') if log.exists() else ''
    try:
        if not EXE.is_file():
            raise RuntimeError('Exact Win64 executable does not exist')
        duplicates = existing_players()
        if duplicates:
            raise RuntimeError('Another instance of the same player is already running: ' + str(duplicates))
        result['exeSha256'] = sha(EXE)
        result['exeBytes'] = EXE.stat().st_size
        result['managedDllCount'] = len(list((EXE.parent / 'HowToVibeCoder_Data/Managed').glob('*.dll')))
        pref_before = registry_snapshot()
        save_before = {path: path.read_bytes() if path.exists() else None for path in SAVE_FILES}
        state_captured = True
        (folder / 'prefs-before.json').write_text(json.dumps(encode_registry(pref_before), ensure_ascii=False, indent=2), encoding='utf-8')
        for path, data in save_before.items():
            if data is not None:
                (folder / (path.name + '.before')).write_bytes(data)
        (folder / 'saves-before.json').write_text(json.dumps({str(path): {'present': data is not None, 'sha256': hashlib.sha256(data).hexdigest() if data is not None else None} for path, data in save_before.items()}, indent=2), encoding='utf-8')
        desktop_name = 'VibeSmoke_' + uuid.uuid4().hex
        desktop = win32service.CreateDesktop(desktop_name, 0, win32con.GENERIC_ALL, None)
        startup = win32process.STARTUPINFO()
        startup.lpDesktop = 'winsta0\\' + desktop_name
        startup.dwFlags = win32con.STARTF_USESHOWWINDOW
        startup.wShowWindow = win32con.SW_HIDE
        command = subprocess.list2cmdline([str(EXE), '-logFile', str(log)])
        process, thread, pid, _ = win32process.CreateProcess(str(EXE), command, None, None, False,
            win32con.CREATE_NO_WINDOW, os.environ.copy(), str(EXE.parent), startup)
        result['pid'] = pid
        result['command'] = command
        print(json.dumps({'phase': 'started', 'pid': pid, 'log': str(log), 'report': str(output)}), flush=True)
        ready = None
        while alive():
            now = time.monotonic()
            windows = windows_for(desktop, pid)
            main_windows = [w for w in windows if w['class'] == 'UnityWndClass' and w['width'] >= 200 and w['height'] >= 100]
            content = read_log()
            if ready is None:
                initial_logs = 'Initialize engine version:' in content and ('GfxDevice:' in content or 'Direct3D:' in content)
                if main_windows or initial_logs:
                    ready = now
                    result['readyReason'] = 'Unity main window' if main_windows else 'Engine and graphics initialization logs'
                    result['readyAfterSeconds'] = now-started
                    result['mainWindows'] = main_windows
                    print(json.dumps({'phase': 'ready', 'pid': pid, 'reason': result['readyReason'], 'observationSeconds': observation}), flush=True)
                elif now-started > args.startup_timeout:
                    raise TimeoutError('No Unity main window or engine+graphics startup logs before deadline')
            elif now-ready >= observation:
                result['observedAfterReadySeconds'] = now-ready
                result['mainWindows'] = main_windows or result.get('mainWindows', [])
                result['SMOKE_LAUNCH_ALIVE'] = alive()
                break
            if CRASH.search(content) or EXCEPTION.search(content):
                raise RuntimeError('Crash or exception marker appeared in player log')
            win32event.WaitForSingleObject(process, 100)
        if not result['SMOKE_LAUNCH_ALIVE']:
            raise RuntimeError('Player exited before completing smoke observation')
        if not read_log().strip():
            raise RuntimeError('Player produced no log; crash check cannot be verified')
    except Exception as error:
        result['errors'].append(type(error).__name__ + ': ' + str(error))
    finally:
        # A WM_CLOSE targets only a window owned by the process handle created above.
        if process is not None:
            try:
                result['aliveBeforeCleanup'] = alive()
                result['forcedTermination'] = False
                if alive():
                    for window in windows_for(desktop, result['pid']):
                        try:
                            _, owner = win32process.GetWindowThreadProcessId(window['hwnd'])
                            if owner == result['pid']:
                                win32gui.PostMessage(window['hwnd'], win32con.WM_CLOSE, 0, 0)
                        except win32gui.error:
                            pass
                    if win32event.WaitForSingleObject(process, 10000) == win32con.WAIT_TIMEOUT:
                        result['forcedTermination'] = True
                        win32api.TerminateProcess(process, 124)
                        if win32event.WaitForSingleObject(process, 5000) == win32con.WAIT_TIMEOUT:
                            raise RuntimeError('Owned player did not exit after bounded termination')
                result['nativeExitCode'] = win32process.GetExitCodeProcess(process)
                result['ownedProcessExited'] = not alive()
                if result['forcedTermination']:
                    result['errors'].append('Player ignored WM_CLOSE; bounded fallback termination used')
                elif result['nativeExitCode'] != 0:
                    result['errors'].append('Player exited with nonzero native code: ' + str(result['nativeExitCode']))
            except Exception as error:
                result['errors'].append('Cleanup: ' + str(error))
        try:
            content = read_log()
            result['crashMarkers'] = CRASH.findall(content)
            result['exceptionMarkers'] = EXCEPTION.findall(content)
            result['logBytes'] = log.stat().st_size if log.exists() else 0
            result['logSha256'] = sha(log)
            if state_captured:
                if process is not None and alive():
                    raise RuntimeError('Refusing to restore state while owned player is alive')
                if existing_players():
                    raise RuntimeError('Another player started during smoke; state backup retained, no concurrent overwrite')
                result['prefsChangedByPlayer'] = registry_snapshot() != pref_before
                result['saveFilesChangedByPlayer'] = [str(path) for path, data in save_before.items() if (path.read_bytes() if path.exists() else None) != data]
                restore_registry(pref_before)
                for path, data in save_before.items():
                    current = path.read_bytes() if path.exists() else None
                    if current == data:
                        continue
                    if data is None:
                        path.unlink(missing_ok=True)
                    else:
                        path.parent.mkdir(parents=True, exist_ok=True)
                        path.write_bytes(data)
                result['prefsRestored'] = registry_snapshot() == pref_before
                result['savesRestored'] = all((path.read_bytes() if path.exists() else None) == data for path, data in save_before.items())
        except Exception as error:
            result['errors'].append('State/log verification: ' + str(error))
        finally:
            # Keep desktop alive through process shutdown. Never switch user desktops.
            if process is not None and alive():
                win32api.TerminateProcess(process, 125)
                win32event.WaitForSingleObject(process, 5000)
            if thread is not None:
                thread.Close()
            if process is not None:
                process.Close()
            if desktop is not None:
                desktop.CloseDesktop()
        result['elapsedSeconds'] = time.monotonic()-started
        result['status'] = 'PASS' if (result['SMOKE_LAUNCH_ALIVE'] and not result['errors'] and not result['crashMarkers'] and not result['exceptionMarkers'] and result.get('prefsRestored') and result.get('savesRestored') and result.get('ownedProcessExited')) else 'FAIL'
        output.write_text(json.dumps(result, ensure_ascii=False, indent=2), encoding='utf-8')
        (WORK / 'smoke-standalone-latest.json').write_text(json.dumps(result, ensure_ascii=False, indent=2), encoding='utf-8')
        print(json.dumps(result, ensure_ascii=False), flush=True)
    return 0 if result['status'] == 'PASS' else 1


if __name__ == '__main__':
    sys.exit(main())
