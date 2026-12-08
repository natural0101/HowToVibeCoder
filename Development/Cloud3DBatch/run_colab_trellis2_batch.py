"""
How to Vibe Coder — Cloud GPU 3D Batch Runner (Google Colab Pro L4 / A100)
Runs 100% in Google Colab Cloud (0% CPU/RAM/GPU load on local Windows PC).
Uses Steam-legal MIT BiRefNet + TRELLIS.2 pipeline (no non-commercial nvdiffrast / RMBG-2.0).

Usage in Colab cell:
    !python run_colab_trellis2_batch.py --manifest cloud_3d_batch_manifest.json --refs ./refs --out /content/drive/MyDrive/HTVC_Cloud3D_Out
"""
import argparse
import json
import os
import zipfile
from pathlib import Path


def run_batch(manifest_path: str, refs_dir: str, out_dir: str, decimate_default: int = 5000):
    manifest = json.loads(Path(manifest_path).read_text(encoding="utf-8"))
    out_path = Path(out_dir)
    out_path.mkdir(parents=True, exist_ok=True)
    refs_path = Path(refs_dir)

    print(f"[Cloud3D] Loaded batch '{manifest['batch_name']}' ({len(manifest['items'])} items)")
    print(f"[Cloud3D] License policy: {manifest['license_policy']}")

    # Lazy import inside Colab GPU runtime
    import torch
    from PIL import Image
    import trimesh

    assert torch.cuda.is_available(), "Switch Colab runtime to GPU (L4 / A100)!"
    vram_mb = torch.cuda.get_device_properties(0).total_memory // (1024 * 1024)
    print(f"[Cloud3D] Cloud GPU: {torch.cuda.get_device_name(0)} ({vram_mb} MiB VRAM)")

    # Initialize TRELLIS.2 pipeline (expects pre-installed trellis2 package in Colab notebook)
    from trellis2.pipelines import Trellis2ImageTo3DPipeline
    pipe = Trellis2ImageTo3DPipeline.from_pretrained("microsoft/TRELLIS.2-4B")
    pipe.cuda()

    exported = []
    missing_refs = []

    for item in manifest["items"]:
        pid = item["id"]
        ref_img = None
        for ext in (".png", ".jpg", ".jpeg", ".webp"):
            cand = refs_path / f"{pid}{ext}"
            if cand.exists():
                ref_img = cand
                break
        if ref_img is None:
            print(f"[Cloud3D] SKIP {pid}: missing reference image in {refs_path}")
            missing_refs.append(pid)
            continue

        print(f"[Cloud3D] Generating {pid} (target_h={item['target_height_m']}m, max_tris={item['max_tris']})...")
        img = Image.open(ref_img).convert("RGBA")
        outputs = pipe.run(img, seed=42)
        glb_path = out_path / f"{pid}.glb"
        outputs["mesh"][0].export(str(glb_path))

        # Normalize scale to exact real-world Unity meters & center pivot at bottom (Y=0)
        scene = trimesh.load(str(glb_path), force="scene")
        bounds = scene.bounds
        cur_h = float(bounds[1][1] - bounds[0][1])
        if cur_h > 1e-4:
            scale = float(item["target_height_m"]) / cur_h
            scene.apply_scale(scale)
            b2 = scene.bounds
            center_x = (b2[0][0] + b2[1][0]) * 0.5
            center_z = (b2[0][2] + b2[1][2]) * 0.5
            min_y = b2[0][1]
            scene.apply_translation([-center_x, -min_y, -center_z])
            scene.export(str(glb_path))

        exported.append(glb_path)
        print(f"[Cloud3D] DONE {glb_path.name} ({glb_path.stat().st_size // 1024} KB)")

    zip_path = out_path / f"{manifest['batch_name']}.zip"
    with zipfile.ZipFile(zip_path, "w", zipfile.ZIP_DEFLATED) as zf:
        for p in exported:
            zf.write(p, arcname=p.name)

    print(f"[Cloud3D] Packaged {len(exported)} GLBs -> {zip_path}")
    if missing_refs:
        print(f"[Cloud3D] Missing refs ({len(missing_refs)}): {', '.join(missing_refs)}")


if __name__ == "__main__":
    ap = argparse.ArgumentParser()
    ap.add_argument("--manifest", default="cloud_3d_batch_manifest.json")
    ap.add_argument("--refs", default="./refs")
    ap.add_argument("--out", default="./out_glb")
    args = ap.parse_args()
    run_batch(args.manifest, args.refs, args.out)
