"""Build the local Windows installer from the same verified files as the depot."""
import os
from pathlib import Path
import shutil
import subprocess
import tempfile

from stage_steam_win64 import stage, verify_current, file_hash


def compile_setup(root, compiler):
    builds = root / "Builds"
    current = stage(builds)
    manifest = file_hash(current / "manifest.sha256")
    dest = builds / "Installer"
    dest.mkdir(exist_ok=True)
    if dest.is_symlink() or dest.resolve().parent != builds.resolve():
        raise ValueError("Installer output must be inside Builds")
    target = dest / "HowToVibeCoder_Setup.exe"
    # Never leave a partial installer in place of a successful earlier build.
    with tempfile.TemporaryDirectory(dir=dest) as scratch:
        subprocess.run([compiler, "/Qp", "/O" + scratch,
                        root / "BuildTools" / "HowToVibeCoder_Unity.iss"],
                       check=True, cwd=root)
        verify_current(current)
        if file_hash(current / "manifest.sha256") != manifest:
            raise RuntimeError("The package changed during installation media creation")
        produced = Path(scratch) / target.name
        with produced.open("rb") as stream:
            if stream.read(2) != b"MZ":
                raise ValueError("Not a Windows installer")
        produced.replace(target)
    return target


if __name__ == "__main__":
    iscc = shutil.which("ISCC.exe") or (
        Path(os.environ["LOCALAPPDATA"]) / "Programs" / "Inno Setup 6" / "ISCC.exe")
    if not Path(iscc).is_file():
        raise SystemExit("Install Inno Setup 6 or add its directory to PATH.")
    result = compile_setup(Path(__file__).resolve().parents[2], iscc)
    print(f"{file_hash(result)}  {result}")
