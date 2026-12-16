#!/usr/bin/env python3
"""Prune redundant intermediate PNG/JPG captures after a sprint milestone.

Normalizes trailing numeric/timestamp/attempt suffixes (e.g. before_m1_01,
before_m1_20261216_1744, scene_F3_v2 -> before_m1, scene_f3) so only the single
newest image per logical shot is kept, plus at most 6 newest ad-hoc shots.
"""
import argparse
import os
import re
from pathlib import Path

CANONICAL_PREFIXES = (
    "scene_menu",
    "f1_spawn",
    "scene_f1",
    "scene_f2",
    "scene_f3",
    "scene_f4",
    "before_",
    "after_",
    "final_",
)
IMG_EXTS = {".png", ".jpg", ".jpeg", ".bmp", ".tga"}

# Strip trailing timestamps, attempt/frame numbers, resolution tags, or copy indices
SUFFIX_RE = re.compile(
    r"(?:[-_\s]+(?:\d{4,}|v?\d+|try\d+|pass\d+|iter\d+|shot\d+|frame\d+|1920x1080|1280x720|1080p|720p|\(\d+\)))+$",
    re.IGNORECASE,
)


def canonical_key(stem: str) -> str | None:
    low = stem.lower()
    for pref in CANONICAL_PREFIXES:
        if low.startswith(pref):
            if pref.endswith("_"):
                # e.g. before_m1_02 -> before_m1
                norm = SUFFIX_RE.sub("", low)
                return norm if len(norm) > len(pref) else pref.rstrip("_")
            # Fixed canonical scene names (scene_f1, f1_spawn, scene_menu): collapse all variants
            return pref
    return None


def prune_dir(target: Path, dry_run: bool = False) -> tuple[int, int, int]:
    if not target.exists() or not target.is_dir():
        print(f"Directory not found: {target}")
        return 0, 0, 0

    by_key: dict[str, list[Path]] = {}
    others: list[Path] = []
    for root, _, files in os.walk(target, followlinks=False):
        for fn in files:
            p = Path(root) / fn
            if p.suffix.lower() not in IMG_EXTS:
                continue
            key = canonical_key(p.stem)
            if key:
                by_key.setdefault(key, []).append(p)
            else:
                others.append(p)

    to_delete: list[Path] = []
    kept = 0
    for key, paths in sorted(by_key.items()):
        paths.sort(key=lambda x: (x.stat().st_mtime, x.name), reverse=True)
        kept += 1
        to_delete.extend(paths[1:])

    others.sort(key=lambda x: (x.stat().st_mtime, x.name), reverse=True)
    kept += min(6, len(others))
    to_delete.extend(others[6:])

    freed = 0
    removed = 0
    for p in to_delete:
        try:
            sz = p.stat().st_size
            if not dry_run:
                p.unlink()
            freed += sz
            removed += 1
        except OSError:
            pass

    mode = "DRY-RUN" if dry_run else "PRUNED"
    print(f"[{mode}] groups={len(by_key)} kept={kept} removed={removed} freed_mb={freed / 1048576:.2f}")
    return kept, removed, freed


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("capture_dir", type=Path)
    ap.add_argument("--dry-run", action="store_true")
    args = ap.parse_args()
    prune_dir(args.capture_dir, dry_run=args.dry_run)


if __name__ == "__main__":
    main()
