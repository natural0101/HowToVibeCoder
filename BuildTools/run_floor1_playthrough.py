"""Run on the owner's Windows machine: python BuildTools/run_floor1_playthrough.py"""
import ctypes
import json
import os
from pathlib import Path
import subprocess
import uuid
import time

import pywintypes
import psutil
import win32api
import win32con
import win32event
import win32gui
import win32process
import win32service


def desktop_name(handle):
    name = ctypes.create_unicode_buffer(256)
    size = ctypes.c_ulong()
    if not ctypes.windll.user32.GetUserObjectInformationW(
        ctypes.c_void_p(int(handle)), win32con.UOI_NAME, name,
        ctypes.sizeof(name), ctypes.byref(size)
    ):
        raise ctypes.WinError()
    return name.value


def main():
    root = Path(__file__).resolve().parents[1]
    os.chdir(root)
    editor = Path(os.environ.get("UNITY_EDITOR_PATH", Path.home() /
                                 "UnityEditors/6000.3.29f1/Editor/Unity.exe"))
    if not editor.is_file():
        raise FileNotFoundError(editor)
    logs = root / "Logs"
    logs.mkdir(exist_ok=True)
    log = logs / "playthrough-batch.log"
    report_path = logs / "playthrough-report.json"
    old_time = report_path.stat().st_mtime_ns if report_path.exists() else None
    private_name = "VibeCampaign_" + uuid.uuid4().hex
    desktop = win32service.CreateDesktop(private_name, 0, win32con.GENERIC_ALL, None)
    startup = win32process.STARTUPINFO()
    startup.lpDesktop = "winsta0\\" + private_name
    startup.dwFlags = win32con.STARTF_USESHOWWINDOW
    startup.wShowWindow = win32con.SW_HIDE
    args = subprocess.list2cmdline([str(editor), "-batchmode", "-noaudio", "-quit", "-force-d3d11",
        "-disableManagedDebugger", "-projectPath", str(root), "-executeMethod",
        "HowToVibeCoder.Editor.PlaythroughValidator.RunFullCampaignSimulation",
        "-logFile", str(log)])
    env = os.environ.copy()
    env["HTVC_AGENT_REVIEW"] = "1"
    env.setdefault("VIBE_PLAYTHROUGH_PROOF_DIR", str(Path.home() / ".gemini/antigravity/brain" /
                                                     "50fc13b9-24ea-4541-8bcc-1ae74f353f5a"))
    process, thread, pid, _ = win32process.CreateProcess(
        str(editor), args,
        None, None, False, win32con.CREATE_NO_WINDOW, env, str(root), startup)
    visible, unity_pids, desktops = set(), {pid}, set()
    samples = 0
    parent = psutil.Process(pid)
    try:
        deadline = time.monotonic() + 180
        while True:
            if time.monotonic() >= deadline:
                parent.kill()
                raise TimeoutError('Floor 1 validator exceeded 180 seconds')
            samples += 1
            try:
                children = parent.children(recursive=True)
                for child in children:
                    if child.name().lower() == "unity.exe":
                        unity_pids.add(child.pid)
            except psutil.NoSuchProcess:
                pass
            user32 = ctypes.windll.user32
            hwnd = user32.GetTopWindow(None)
            scanned = set()
            while hwnd and hwnd not in scanned:
                scanned.add(hwnd)
                owner = ctypes.c_ulong()
                user32.GetWindowThreadProcessId(hwnd, ctypes.byref(owner))
                if owner.value in unity_pids and user32.IsWindowVisible(hwnd):
                    visible.add(hwnd)
                hwnd = user32.GetWindow(hwnd, win32con.GW_HWNDNEXT)
            user32 = ctypes.windll.user32
            user32.OpenInputDesktop.restype = ctypes.c_void_p
            active = user32.OpenInputDesktop(0, False, win32con.DESKTOP_READOBJECTS)
            if active:
                try:
                    desktops.add(desktop_name(active))
                finally:
                    user32.CloseDesktop(ctypes.c_void_p(active))
            if win32event.WaitForSingleObject(process, 200) == 0:
                break
        code = win32process.GetExitCodeProcess(process)
    finally:
        desktop.CloseDesktop()
        thread.Close()
        process.Close()
    audit = dict(privateDesktop=private_name, sampledInputDesktops=sorted(desktops),
                 nativeExitCode=code, samples=samples, unityPids=sorted(unity_pids),
                 visibleUnityWindows=sorted(visible), privateDesktopDisplayed=private_name in desktops)
    (logs / "playthrough-windows.json").write_text(json.dumps(audit, indent=2), encoding="utf-8")
    if not report_path.exists() or report_path.stat().st_mtime_ns == old_time:
        raise RuntimeError("Unity did not produce a fresh campaign report: " + str(log))
    report = json.loads(report_path.read_text(encoding="utf-8-sig"))
    report["windows"] = audit
    report_path.write_text(json.dumps(report, ensure_ascii=False, indent=2), encoding="utf-8")
    print(report["status"], f'{report["passed"]}/10', audit, flush=True)
    return int(bool(code or visible or not unity_pids or audit["privateDesktopDisplayed"] or report["status"] != "PASS"))


if __name__ == "__main__":
    raise SystemExit(main())
