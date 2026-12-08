"""
How to Vibe Coder — Cloud GPU 3D Batch Runner (Google Colab Pro L4 / A100)
Runs 100% in Google Colab Cloud (0% CPU/RAM/GPU load on local Windows PC).
Uses Steam-legal MIT BiRefNet (ZhengPeng7/BiRefNet) for background removal + TRELLIS.2
with real triangle decimation honoring manifest max_tris.

Prerequisite:
    Generate or upload 0-deg white-background (#FFFFFF) reference images into ./refs/<id>.png
    using the `ref_prompt` fields in cloud_3d_batch_manifest.json before running this cell.

Usage in Colab cell:
    !python run_colab_trellis2_batch.py --manifest cloud_3d_batch_manifest.json --refs ./refs --out /content/drive/MyDrive/HTVC_Cloud3D_Out
"""
import argparse
import json
import zipfile
from pathlib import Path


def remove_bg_birefnet_mit(image, birefnet_model, transform, device):
    """MIT-licensed BiRefNet alpha cutout (never uses non-commercial RMBG-2.0)."""
    import torch
    from PIL import Image

    rgb = image.convert("RGB")
    inp = transform(rgb).unsqueeze(0).to(device)
    with torch.no_grad():
        preds = birefnet_model(inp)[-1].sigmoid().cpu()
    mask = preds[0].squeeze().numpy()
    mask_img = Image.fromarray((mask * 255).astype("uint8")).resize(rgb.size)
    rgba = rgb.copy()
    rgba.putalpha(mask_img)
    return rgba


def run_batch(manifest_path: str, refs_dir: str, out_dir: str, decimate_default: int = 5000):
    manifest = json.loads(Path(manifest_path).read_text(encoding="utf-8"))
    out_path = Path(out_dir)
    out_path.mkdir(parents=True, exist_ok=True)
    refs_path = Path(refs_dir)

    print(f"[Cloud3D] Loaded batch '{manifest['batch_name']}' ({len(manifest['items'])} items)")
    print(f"[Cloud3D] License policy: {manifest['license_policy']}")

    import torch
    from PIL import Image
    from torchvision import transforms
    from transformers import AutoModelForImageSegmentation
    import trimesh

    assert torch.cuda.is_available(), "Switch Colab runtime to GPU (L4 / A100)!"
    device = torch.device("cuda")
    vram_mb = torch.cuda.get_device_properties(0).total_memory // (1024 * 1024)
    print(f"[Cloud3D] Cloud GPU: {torch.cuda.get_device_name(0)} ({vram_mb} MiB VRAM)")

    # 1. Load MIT-licensed BiRefNet for clean commercial-safe foreground segmentation
    birefnet = AutoModelForImageSegmentation.from_pretrained("ZhengPeng7/BiRefNet", trust_remote_code=True)
    birefnet.to(device).eval()
    bg_transform = transforms.Compose([
        transforms.Resize((1024, 1024)),
        transforms.ToTensor(),
        transforms.Normalize([0.485, 0.456, 0.406], [0.229, 0.224, 0.225]),
    ])

    # 2. Load TRELLIS.2 pipeline (expects pre-installed trellis2 package in Colab notebook)
    from trellis2.pipelines import Trellis2ImageTo3DPipeline
    pipe = Trellis2ImageTo3DPipeline.from_pretrained("microsoft/TRELLIS.2-4B")
    pipe.cuda()

    exported = []
    missing_refs = []

    for item in manifest["items"]:
        pid = item["id"]
        target_tris = int(item.get("max_tris", decimate_default))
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

        print(f"[Cloud3D] Processing {pid} (target_h={item['target_height_m']}m, max_tris={target_tris})...")
        raw_img = Image.open(ref_img)
        rgba_cutout = remove_bg_birefnet_mit(raw_img, birefnet, bg_transform, device)

        # Pass pre-segmented RGBA cutout to TRELLIS.2 (preprocess_image=False avoids RMBG-2.0)
        outputs = pipe.run(rgba_cutout, seed=42, preprocess_image=False)
        glb_path = out_path / f"{pid}.glb"
        outputs["mesh"][0].export(str(glb_path))

        # Decimate to target_tris, normalize scale to exact real-world Unity meters & center pivot at bottom (Y=0)
        scene = trimesh.load(str(glb_path), force="scene")
        for gname, geom in list(scene.geometry.items()):
            if hasattr(geom, "faces") and len(geom.faces) > target_tris:
                try:
                    scene.geometry[gname] = geom.simplify_quadric_decimation(face_count=target_tris)
                except Exception as ex:
                    print(f"[Cloud3D] WARN decimate {pid}/{gname}: {ex}")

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
