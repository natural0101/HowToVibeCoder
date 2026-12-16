#!/usr/bin/env python3
"""Prune redundant intermediate PNG/JPG captures after a sprint milestone.

Keeps only the latest 1 file per canonical scene/shot stem (scene_menu, f1_spawn,
scene_F1..F4, before_*, after_*, final_*) and removes older intermediate bursts
so 12-24h autonomous runs never explode to 10+ GB / 40,000 images.
"""
import argparse
import os
import sys
from pathlib import Path

KEEP_PREFIXES = ("scene_menu", "f1_spawn", "scene_f1", "scene_f2", "scene_f3", "scene_f4", "before_", "after_", "final_")
IMG_EXTS = {".png", ".jpg", ".jpeg", ".bmp", ".tga"}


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
            low = p.stem.lower()
            matched = next((pref for pref in KEEP_PREFIXES if low.startswith(pref)), None)
            if matched:
                by_key.setdefault(f"{matched}_{low}", []).append(p)
            else:
                others.append(p)

    to_delete: list[Path] = []
    kept = 0
    for key, paths in by_key.items():
        paths.sort(key=lambda x: x.stat().st_mtime, reverse=True)
        kept += 1
        to_delete.extend(paths[1:])

    # For non-canonical burst shots, keep only the 6 newest
    others.sort(key=lambda x: x.stat().st_mtime, reverse=True)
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
    print(f"[{mode}] kept={kept} removed={removed} freed_mb={freed / 1048576:.1f}")
    return kept, removed, freed


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("capture_dir", type=Path)
    ap.add_argument("--dry-run", action="store_true")
    args = ap.parse_args()
    prune_dir(args.capture_dir, dry_run=args.dry_run)


if __name__ == "__main__":
    main()
