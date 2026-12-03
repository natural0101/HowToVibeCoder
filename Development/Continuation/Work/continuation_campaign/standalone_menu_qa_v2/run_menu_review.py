"""Root-only private-desktop menu callback QA. No Editor, native input or build.

One invocation = one resolution. A distinct fresh evidence folder and complete
product/editor prefs + save/character snapshot are made before each launch.
"""
from __future__ import annotations
import argparse
import hashlib
import json
import os
from pathlib import Path
import pickle
import sys
import subprocess
import time
import uuid
import psutil
import win32api
import win32con
import win32event
import win32job
import win32process
import win32service
from PIL import Image, ImageStat

WORK = Path(r'D:/Codex/2026-11-30/x20/work')
sys.path.insert(0, str(WORK))
from smoke_standalone import registry_snapshot, restore_registry, SAVE_FILES, CRASH, EXCEPTION

EDITOR_KEY = r'Software\Unity\UnityEditor\EntropicStudio\How to Vibe Coder'
SAVES = [*SAVE_FILES, SAVE_FILES[0].parent / 'character.json']

def sha(path):
    h = hashlib.sha256()
    with path.open('rb') as stream:
        for block in iter(lambda: stream.read(1024 * 1024), b''): h.update(block)
    return h.hexdigest()

def players_or_editors():
    return [p.info['pid'] for p in psutil.process_iter(['pid', 'name'])
            if (p.info['name'] or '').lower() in ('unity.exe', 'howtovibecoder.exe')]

def fingerprint(exe):
    # Hash the complete player payload, not the launcher stub alone.
    paths = [exe, exe.parent / 'UnityPlayer.dll']
    data = exe.parent / (exe.stem + '_Data')
    paths.extend(p for p in data.rglob('*') if p.is_file())
    if not data.is_dir(): raise RuntimeError('Player data directory missing')
    return {str(p.relative_to(exe.parent)).replace('\\', '/'): {'bytes': p.stat().st_size, 'sha256': sha(p)} for p in sorted(paths)}

def expected_names():
    result = ['main_menu']
    for prefix in ('main', 'pause'):
        if prefix == 'pause': result.extend(['play_callback', 'playing_fixture', 'pause_fixture'])
        result.extend([prefix + '_settings_' + s for s in ('audio', '1', '2', '3', 'return')])
        result.extend([prefix + '_wardrobe_' + s for s in ('open', 'look', 'skins', 'return')])
    return result + ['resume_callback', 'pause_again_fixture', 'back_to_main']

def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--exe', type=Path, required=True)
    parser.add_argument('--assembly-sha256', required=True)
    parser.add_argument('--resolution', choices=('1920x1080', '1280x720'), required=True)
    args = parser.parse_args()
    exe = args.exe.resolve(strict=True)
    if exe.name.lower() != 'howtovibecoder.exe': parser.error('Only this product executable is permitted')
    dll = exe.parent / (exe.stem + '_Data') / 'Managed/Assembly-CSharp.dll'
    if sha(dll) != args.assembly_sha256.lower(): parser.error('Current Assembly-CSharp differs from requested build')
    if players_or_editors(): parser.error('An Editor/player is active; root must serialize sessions')
    if (WORK / 'qa-session-state.pickle').exists(): parser.error('An un-restored root QA state snapshot exists')
    lock = win32event.CreateMutex(None, False, 'Local\\HTVC_StandaloneMenuReview_State')
    if win32api.GetLastError() == 183:
        lock.Close(); parser.error('Another menu QA driver owns the state lock')
    folder = Path(os.environ['TEMP']) / 'teamon-codex-artifacts/vibecoder-standalone-menu-suite' / (time.strftime('%Y%m%d_%H%M%S') + '_' + uuid.uuid4().hex[:8])
    folder.mkdir(parents=True, exist_ok=False)
    report = {'status': 'FAIL', 'errors': [], 'privateDesktop': True, 'nativeInputTested': False,
              'resolution': args.resolution, 'exe': str(exe), 'visualReview': 'PENDING', 'folder': str(folder)}
    process = thread = job = desktop = state = None
    native_exit = None
    started = time.monotonic()
    log = folder / 'Player.log'
    def alive():
        return process is not None and win32event.WaitForSingleObject(process, 0) == win32con.WAIT_TIMEOUT
    try:
        report['payloadBefore'] = fingerprint(exe)
        if players_or_editors(): raise RuntimeError('Concurrent Editor/player started before snapshot')
        state = (registry_snapshot(), registry_snapshot(EDITOR_KEY), {p: p.read_bytes() if p.exists() else None for p in SAVES})
        (folder / 'state-before.pickle').write_bytes(pickle.dumps(state))
        desktop_name = 'VibeMenuSuite_' + uuid.uuid4().hex
        desktop = win32service.CreateDesktop(desktop_name, 0, win32con.GENERIC_ALL, None)
        startup = win32process.STARTUPINFO()
        startup.lpDesktop = 'winsta0\\' + desktop_name
        startup.dwFlags = win32con.STARTF_USESHOWWINDOW
        startup.wShowWindow = win32con.SW_SHOWNOACTIVATE
        env = os.environ.copy(); env['HTVC_AGENT_REVIEW'] = '1'
        for name in ('OMP_NUM_THREADS', 'OPENBLAS_NUM_THREADS', 'MKL_NUM_THREADS'): env[name] = '2'
        width, height = args.resolution.split('x')
        command = subprocess.list2cmdline([str(exe), '-screen-width', width, '-screen-height', height,
                                          '-screen-fullscreen', '0', '-job-worker-count', '2',
                                          '-logFile', str(log), '-reviewMenuSuite', str(folder)])
        job = win32job.CreateJobObject(None, '')
        limits = win32job.QueryInformationJobObject(job, win32job.JobObjectExtendedLimitInformation)
        limits['BasicLimitInformation']['LimitFlags'] = win32job.JOB_OBJECT_LIMIT_KILL_ON_JOB_CLOSE
        win32job.SetInformationJobObject(job, win32job.JobObjectExtendedLimitInformation, limits)
        process, thread, pid, _ = win32process.CreateProcess(str(exe), command, None, None, False,
            win32con.CREATE_NO_WINDOW | win32con.CREATE_SUSPENDED, env, str(exe.parent), startup)
        report['pid'] = pid
        win32job.AssignProcessToJobObject(job, process)
        allowed, _ = win32process.GetProcessAffinityMask(process)
        bits = [1 << i for i in range(64) if allowed & (1 << i)]
        win32process.SetProcessAffinityMask(process, sum(bits[:2]))
        win32process.ResumeThread(thread)
        print(json.dumps({'pid': pid, 'folder': str(folder), 'deadlineSeconds': 110}), flush=True)
        launch_time = time.monotonic()
        while alive():
            if time.monotonic() - launch_time >= 110: raise TimeoutError('Hard 110-second player deadline')
            win32event.WaitForSingleObject(process, 250)
        native_exit = win32process.GetExitCodeProcess(process)
        report['nativeExitCode'] = native_exit
        if native_exit != 0: raise RuntimeError('Nonzero player exit: ' + str(native_exit))
        receipt = json.loads((folder / 'menu-review.json').read_text(encoding='utf-8-sig'))
        report['callbackReceipt'] = receipt
        if receipt['status'] != 'CALLBACK_CAPTURE_PASS_VISUAL_REVIEW_PENDING': raise RuntimeError('Callback route failed')
        if [r['name'] for r in receipt['rows']] != expected_names(): raise RuntimeError('Incomplete or unexpected route')
        shots = []
        for row in receipt['rows']:
            path = Path(row['screenshot']).resolve(strict=True)
            if path.parent != folder.resolve() or path.name != row['name'] + '.png': raise RuntimeError('Unexpected screenshot path')
            with Image.open(path) as im:
                if im.size != (int(width), int(height)): raise RuntimeError('Actual screenshot dimensions differ')
                deviation = max(ImageStat.Stat(im.convert('RGB')).stddev)
                if deviation <= 10: raise RuntimeError('Empty/flat screenshot: ' + row['name'])
            shots.append({'name': row['name'], 'sha256': sha(path), 'bytes': path.stat().st_size, 'stddev': deviation})
        report['screenshots'] = shots
        content = log.read_text(encoding='utf-8-sig', errors='replace')
        report['crashMarkers'] = CRASH.findall(content)
        report['exceptionMarkers'] = EXCEPTION.findall(content)
        if report['crashMarkers'] or report['exceptionMarkers']: raise RuntimeError('Crash/exception in player log')
        if '[MenuReview] CALLBACK_CAPTURE_PASS_VISUAL_REVIEW_PENDING' not in content: raise RuntimeError('Missing completion marker')
        report['payloadUnchanged'] = fingerprint(exe) == report['payloadBefore']
        if not report['payloadUnchanged']: raise RuntimeError('Player payload changed during QA')
    except Exception as ex:
        report['errors'].append(type(ex).__name__ + ': ' + str(ex))
    finally:
        try:
            if alive():
                report['forcedTermination'] = True
                if job is not None: win32job.TerminateJobObject(job, 124)
                # AssignProcessToJobObject can fail while process is still suspended.
                if win32event.WaitForSingleObject(process, 3000) == win32con.WAIT_TIMEOUT:
                    win32api.TerminateProcess(process, 124)
                if win32event.WaitForSingleObject(process, 5000) == win32con.WAIT_TIMEOUT: raise RuntimeError('Owned player remains alive')
            if job is not None: job.Close(); job = None
            report['ownedProcessExited'] = not alive()
            if state is not None:
                if players_or_editors(): raise RuntimeError('Concurrent Editor/player prevents safe restore; backup retained')
                prefs, editor_prefs, saves = state
                restore_registry(prefs); restore_registry(editor_prefs, EDITOR_KEY)
                for path, data in saves.items():
                    if data is None: path.unlink(missing_ok=True)
                    elif not path.exists() or path.read_bytes() != data:
                        path.parent.mkdir(parents=True, exist_ok=True); path.write_bytes(data)
                report['prefsRestored'] = registry_snapshot() == prefs
                report['editorPrefsRestored'] = registry_snapshot(EDITOR_KEY) == editor_prefs
                report['savesAndCharacterRestored'] = all((p.read_bytes() if p.exists() else None) == data for p, data in saves.items())
                if not all(report.get(k) for k in ('prefsRestored', 'editorPrefsRestored', 'savesAndCharacterRestored')): raise RuntimeError('Exact state restore failed')
                (folder / 'state-before.pickle').rename(folder / 'state-restored.pickle')
        except Exception as ex: report['errors'].append('Cleanup: ' + str(ex))
        finally:
            if job is not None: job.Close()
            if thread is not None: thread.Close()
            if process is not None: process.Close()
            if desktop is not None: desktop.CloseDesktop()
            lock.Close()
        report['elapsedSeconds'] = time.monotonic() - started
        if not report['errors'] and native_exit == 0 and report.get('savesAndCharacterRestored'):
            report['status'] = 'CALLBACK_CAPTURE_PASS_VISUAL_REVIEW_PENDING'
        (folder / 'driver-receipt.json').write_text(json.dumps(report, indent=2), encoding='utf-8')
        print(json.dumps({'status': report['status'], 'folder': str(folder), 'errors': report['errors']}), flush=True)
    return 0 if report['status'] == 'CALLBACK_CAPTURE_PASS_VISUAL_REVIEW_PENDING' else 1

if __name__ == '__main__': raise SystemExit(main())
