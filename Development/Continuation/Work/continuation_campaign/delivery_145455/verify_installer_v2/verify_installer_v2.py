"""Root-only isolated installer check with exact game shortcut/registry restore.

Default is read-only preflight. --run explicitly starts the installer. Does not
launch the installed game, create a permanent installation, or publish anything.
"""
from __future__ import annotations
import argparse
import base64
import hashlib
import json
import os
from pathlib import Path
import stat
import subprocess
import sys
import time
import uuid
import psutil
import win32api
import win32con
import win32event
import win32job
import win32process
import win32service
from win32com.shell import shell, shellcon

WORK = Path(r'D:/Codex/2026-11-30/x20/work')
sys.path.insert(0, str(WORK))
from smoke_standalone import registry_snapshot, restore_registry, encode_registry

PRODUCT = 'How to Vibe Coder'
LINK_NAMES = [PRODUCT + '.lnk', 'Uninstall ' + PRODUCT + '.lnk', 'Удалить ' + PRODUCT + '.lnk']
KEYS = [r'Software\Microsoft\Windows\CurrentVersion\Uninstall\{7B4E2D91-98C4-4F19-A6E2-1998C0DE0001}_is1',
        r'Software\WOW6432Node\Microsoft\Windows\CurrentVersion\Uninstall\{7B4E2D91-98C4-4F19-A6E2-1998C0DE0001}_is1']

def sha(path):
    h = hashlib.sha256()
    with path.open('rb') as stream:
        for data in iter(lambda: stream.read(1024 * 1024), b''): h.update(data)
    return h.hexdigest()

def shortcut_scope(roots=None):
    if roots is None:
        roots = {name: Path(shell.SHGetFolderPath(0, code, None, 0)) for name, code in
                 [('programs', shellcon.CSIDL_PROGRAMS), ('common_programs', shellcon.CSIDL_COMMON_PROGRAMS),
                  ('desktop', shellcon.CSIDL_DESKTOPDIRECTORY), ('common_desktop', shellcon.CSIDL_COMMON_DESKTOPDIRECTORY)]}
    paths = []
    groups = []
    for key in ('programs', 'common_programs'):
        group = roots[key] / PRODUCT
        groups.append(group)
        paths.extend(group / name for name in LINK_NAMES)
    paths.extend(roots[key] / (PRODUCT + '.lnk') for key in ('desktop', 'common_desktop'))
    # Known Folder redirection may produce aliases; never restore a path twice.
    unique = {os.path.normcase(os.path.abspath(p)): p for p in paths}
    return list(unique.values()), groups

def guard_link(path, allowed):
    if path not in allowed: raise RuntimeError('Shortcut path is outside the exact game allowlist')
    for checked in [path, path.parent]:
        if checked.exists():
            flags = getattr(checked.lstat(), 'st_file_attributes', 0)
            if flags & stat.FILE_ATTRIBUTE_REPARSE_POINT:
                raise RuntimeError('Refusing reparse point at game shortcut or parent: ' + str(checked))
    if path.exists() and not path.is_file(): raise RuntimeError('Game shortcut path is not a regular file')

def snapshot_shortcuts(paths, groups):
    values = {}
    for path in paths:
        guard_link(path, paths)
        if path.exists():
            info = path.stat()
            values[str(path)] = {'data': base64.b64encode(path.read_bytes()).decode(), 'mtime_ns': info.st_mtime_ns, 'atime_ns': info.st_atime_ns}
        else: values[str(path)] = None
    return {'files': values, 'groupsExisted': {str(p): p.exists() for p in groups}}

def restore_shortcuts(snapshot, paths, groups):
    if set(snapshot['files']) != {str(p) for p in paths}: raise RuntimeError('Shortcut recovery scope changed')
    if set(snapshot['groupsExisted']) != {str(p) for p in groups}: raise RuntimeError('Game group recovery scope changed')
    # All paths are validated before the first write.
    for path in paths: guard_link(path, paths)
    for path in paths:
        saved = snapshot['files'][str(path)]
        if saved is None:
            if path.exists(): path.unlink()  # One exact game .lnk only; never recurse.
        else:
            data = base64.b64decode(saved['data'], validate=True)
            if not path.exists() or path.read_bytes() != data:
                path.parent.mkdir(parents=True, exist_ok=True)
                path.write_bytes(data)
            os.utime(path, ns=(saved['atime_ns'], saved['mtime_ns']))
    for group in groups:
        if not snapshot['groupsExisted'][str(group)] and group.is_dir():
            try: group.rmdir()  # Only an empty newly-created game group.
            except OSError: pass  # Foreign/unexpected files are left untouched.
    exact = all((p.read_bytes() if p.exists() else None) == (base64.b64decode(snapshot['files'][str(p)]['data']) if snapshot['files'][str(p)] is not None else None) for p in paths)
    if not exact: raise RuntimeError('Game shortcut byte restoration failed')
    return exact

def payload(folder):
    result = {}
    for path in folder.rglob('*'):
        if not path.is_file() or path.suffix.lower() == '.pdb' or any('BurstDebugInformation_DoNotShip' in s or 'BackUpThisFolder_ButDontShipItWithYourGame' in s for s in path.parts): continue
        result[path.relative_to(folder).as_posix()] = sha(path)
    if 'HowToVibeCoder.exe' not in result: raise RuntimeError('Source is not a HowToVibeCoder player')
    return result

def conflicts(setup_name):
    names = {setup_name.lower(), 'howtovibecoder.exe', 'howtovibecoder_setup.exe', 'howtovibecoder_development_setup.exe', 'unity.exe'}
    return [p.info['pid'] for p in psutil.process_iter(['pid', 'name']) if (p.info['name'] or '').lower() in names]

def main():
    p = argparse.ArgumentParser(description=__doc__)
    p.add_argument('--setup', type=Path, required=True)
    p.add_argument('--source', type=Path, required=True)
    p.add_argument('--setup-sha256', required=True)
    p.add_argument('--assembly-sha256', required=True)
    p.add_argument('--run', action='store_true')
    args = p.parse_args()
    setup = args.setup.resolve(strict=True); source = args.source.resolve(strict=True)
    if sha(setup) != args.setup_sha256.lower(): p.error('Installer fingerprint mismatch')
    assembly = source / 'HowToVibeCoder_Data/Managed/Assembly-CSharp.dll'
    if sha(assembly) != args.assembly_sha256.lower(): p.error('Player assembly fingerprint mismatch')
    if conflicts(setup.name): p.error('Another game, Editor or product installer is active')
    paths, groups = shortcut_scope()
    shortcuts = snapshot_shortcuts(paths, groups)
    if not args.run:
        print(json.dumps({'status': 'READ_ONLY_PREFLIGHT', 'shortcutPaths': [str(p) for p in paths], 'uninstallKeys': KEYS, 'wouldLaunch': False}))
        return 0
    lock = win32event.CreateMutex(None, False, 'Local\\HTVC_InstallerVerification_State')
    if win32api.GetLastError() == 183:
        lock.Close(); p.error('Another installer verification owns the state lock')
    folder = Path(os.environ['TEMP']) / 'teamon-codex-artifacts' / ('vibecoder-install-v2-' + time.strftime('%Y%m%d_%H%M%S') + '_' + uuid.uuid4().hex[:8])
    folder.mkdir(parents=True, exist_ok=False)
    target = folder / 'InstalledGame'
    report = {'status': 'FAIL', 'errors': [], 'installer_sha256': args.setup_sha256.lower(),
              'assembly_sha256': args.assembly_sha256.lower(), 'installed_path': str(target),
              'shortcutScope': [str(p) for p in paths], 'gameLaunched': False, 'maximumSeconds': 180}
    process = thread = job = desktop = registry = None
    state_captured = False
    def active_count():
        return win32job.QueryInformationJobObject(job, win32job.JobObjectBasicAccountingInformation)['ActiveProcesses'] if job is not None else 0
    def alive():
        return process is not None and win32event.WaitForSingleObject(process, 0) == win32con.WAIT_TIMEOUT
    try:
        before = payload(source)
        if conflicts(setup.name): raise RuntimeError('Concurrent product process before snapshot')
        shortcuts = snapshot_shortcuts(paths, groups)
        registry = {key: registry_snapshot(key) for key in KEYS}
        recovery = {'shortcuts': shortcuts, 'registry': {key: encode_registry(value) for key, value in registry.items()}}
        (folder / 'state-before.json').write_text(json.dumps(recovery, indent=2), encoding='utf-8')
        state_captured = True
        job = win32job.CreateJobObject(None, '')
        limits = win32job.QueryInformationJobObject(job, win32job.JobObjectExtendedLimitInformation)
        limits['BasicLimitInformation']['LimitFlags'] = win32job.JOB_OBJECT_LIMIT_KILL_ON_JOB_CLOSE
        win32job.SetInformationJobObject(job, win32job.JobObjectExtendedLimitInformation, limits)
        desktop_name = 'VibeInstallQA_' + uuid.uuid4().hex
        desktop = win32service.CreateDesktop(desktop_name, 0, win32con.GENERIC_ALL, None)
        startup = win32process.STARTUPINFO(); startup.lpDesktop = 'winsta0\\' + desktop_name
        startup.dwFlags = win32con.STARTF_USESHOWWINDOW; startup.wShowWindow = win32con.SW_HIDE
        command = subprocess.list2cmdline([str(setup), '/VERYSILENT', '/SUPPRESSMSGBOXES', '/NORESTART', '/SP-', '/NOICONS', '/TASKS=', '/CURRENTUSER', '/DIR=' + str(target), '/LOG=' + str(folder / 'install.log')])
        process, thread, pid, _ = win32process.CreateProcess(str(setup), command, None, None, False,
            win32con.CREATE_NO_WINDOW | win32con.CREATE_SUSPENDED, os.environ.copy(), str(setup.parent), startup)
        report['pid'] = pid
        win32job.AssignProcessToJobObject(job, process)
        mask, _ = win32process.GetProcessAffinityMask(process)
        win32process.SetProcessAffinityMask(process, sum([1 << i for i in range(64) if mask & (1 << i)][:2]))
        win32process.ResumeThread(thread)
        start = time.monotonic()
        print(json.dumps({'pid': pid, 'receipt': str(folder / 'receipt.json')}), flush=True)
        while alive() or active_count():
            if time.monotonic() - start > 180: raise TimeoutError('Installer tree exceeded180seconds')
            time.sleep(.1)
        report['nativeExitCode'] = win32process.GetExitCodeProcess(process)
        if report['nativeExitCode'] != 0: raise RuntimeError('Installer failed with nonzero exit')
        if sha(setup) != args.setup_sha256.lower() or payload(source) != before: raise RuntimeError('Source/installer changed during test')
        mismatches = [relative for relative, digest in before.items() if not (target / relative).is_file() or sha(target / relative) != digest]
        report.update(checked_files=len(before), mismatches=mismatches, payloadUnchanged=True)
        if mismatches: raise RuntimeError('Installed payload differs from exact source')
        report['payloadMatched'] = True
    except Exception as ex:
        report['errors'].append(type(ex).__name__ + ': ' + str(ex))
    finally:
        try:
            if alive() or active_count():
                report['forcedTermination'] = True
                if job is not None: win32job.TerminateJobObject(job, 124)
                if alive(): win32api.TerminateProcess(process, 124)  # Covers a failed job assignment while suspended.
                deadline = time.monotonic() + 5
                while (alive() or active_count()) and time.monotonic() < deadline: time.sleep(.1)
            report['ownedTreeExited'] = not alive() and active_count() == 0
            if not report['ownedTreeExited']: raise RuntimeError('Refusing restore while installer descendants remain alive')
            if state_captured:
                if conflicts(setup.name): raise RuntimeError('Another product process started; state recovery retained, restore refused')
                # Restoration runs after every pass/failure/timeout, after the entire job is gone.
                restore_errors = []
                for key, value in registry.items():
                    try: restore_registry(value, key)
                    except Exception as ex: restore_errors.append('Registry restore: ' + str(ex))
                try: report['uninstall_registry_restored'] = all(registry_snapshot(key) == value for key, value in registry.items())
                except Exception as ex: restore_errors.append('Registry readback: ' + str(ex))
                try: report['shortcuts_restored_exactly'] = restore_shortcuts(shortcuts, paths, groups)
                except Exception as ex: restore_errors.append('Shortcut restore: ' + str(ex))
                if restore_errors or not report.get('uninstall_registry_restored') or not report.get('shortcuts_restored_exactly'):
                    raise RuntimeError('Exact state restore failed: ' + '; '.join(restore_errors))
                (folder / 'state-before.json').rename(folder / 'state-restored.json')
        except Exception as ex: report['errors'].append('Cleanup: ' + str(ex))
        finally:
            if job is not None: job.Close()
            if thread is not None: thread.Close()
            if process is not None: process.Close()
            if desktop is not None: desktop.CloseDesktop()
            lock.Close()
        if not report['errors'] and report.get('payloadMatched') and report.get('ownedTreeExited') and report.get('uninstall_registry_restored') and report.get('shortcuts_restored_exactly'):
            report['status'] = 'INSTALL_PAYLOAD_AND_OWNER_SHORTCUTS_PASS'
        (folder / 'receipt.json').write_text(json.dumps(report, indent=2), encoding='utf-8')
        print(json.dumps(report), flush=True)
    return 0 if report['status'] == 'INSTALL_PAYLOAD_AND_OWNER_SHORTCUTS_PASS' else 1

if __name__ == '__main__': raise SystemExit(main())
