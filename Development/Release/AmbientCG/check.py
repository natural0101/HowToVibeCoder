"""Verify ambientCG sources offline. This does not inspect a player build."""
import argparse
import hashlib
import json
from pathlib import Path
from zipfile import ZipFile

HERE = Path(__file__).resolve().parent


def sha(path):
    with path.open("rb") as stream:
        return hashlib.file_digest(stream, "sha256").hexdigest()


def verify(project, archives=None):
    info = json.loads((HERE / "sources.json").read_text(encoding="utf-8"))
    folder = project / "Assets/Textures/PBR_2026"
    expected = set()
    seen = set()
    for pack in info["packs"]:
        asset = pack["id"]
        filename = asset + "_2K-JPG.zip"
        if asset in seen or not asset.isalnum() or pack["download"] != "https://ambientcg.com/get?file=" + filename:
            raise ValueError(f"{asset}: invalid or duplicate source")
        seen.add(asset)
        for entry in pack["files"]:
            src = project / entry["path"]
            if src.parent.parent != folder or src in expected:
                raise ValueError(f"{src}: duplicate or unexpected texture")
            expected.add(src)
            channel = src.stem.split("_")[-1]
            channel = "AmbientOcclusion" if channel == "AO" else channel
            if entry["original"] != f"{asset}_2K-JPG_{channel}.jpg":
                raise ValueError(f"{src}: check the archived map name")
            if src.stat().st_size != entry["bytes"] or sha(src) != entry["sha256"]:
                raise ValueError(f"{src}: content differs from ambientCG")
        if archives is not None:
            archive = archives / filename
            if archive.stat().st_size != pack["bytes"] or sha(archive) != pack["sha256"]:
                raise ValueError(f"{archive}: changed archive; inspect before refreshing evidence")
            with ZipFile(archive) as z:
                for entry in pack["files"]:
                    with z.open(entry["original"]) as stream:
                        if hashlib.file_digest(stream, "sha256").hexdigest() != entry["sha256"]:
                            raise ValueError(f"{archive}: changed {entry['original']}")
    if len(seen) != 6 or len(expected) != 20:
        raise ValueError("Expected 6 packages and 20 JPEGs")
    extra = {p for parent in {f.parent for f in expected} for p in parent.glob("*.jpg")} - expected
    if extra:
        raise ValueError(f"Unmapped JPEGs: {sorted(map(str, extra))}")
    print("ambientCG: 20 JPEGs matched across 6 materials." +
          (" Original ZIPs verified." if archives is not None else " Local manifest check only."))


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--project", type=Path, default=HERE.parents[2], help="Unity project root")
    parser.add_argument("--archives", type=Path, help="Optional directory of 6 original 2K-JPG ZIPs")
    args = parser.parse_args()
    verify(args.project, args.archives)
