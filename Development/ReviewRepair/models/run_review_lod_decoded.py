"""Isolated character-candidate batch. Run only after GPU/environment verification."""
import argparse, gc, json, os, time, shutil
from pathlib import Path
os.environ.setdefault('OPENCV_IO_ENABLE_OPENEXR', '1')
os.environ.setdefault('PYTORCH_CUDA_ALLOC_CONF', 'expandable_segments:True')
import numpy as np
import torch
from PIL import Image
from trellis2.pipelines import Trellis2ImageTo3DPipeline
import o_voxel

ap = argparse.ArgumentParser()
ap.add_argument('--manifest', required=True)
ap.add_argument('--job')
ap.add_argument('--job-list')
args = ap.parse_args()
manifest = json.loads(Path(args.manifest).read_text())
root = Path(manifest['output_root'])
root.mkdir(parents=True, exist_ok=True)
if not torch.cuda.is_available():
    raise RuntimeError('No CUDA GPU allocated; generation not started')
device = torch.cuda.get_device_properties(0)
vram_gib = device.total_memory / 1024**3
profile = {'gpu': device.name, 'vram_gib': vram_gib, 'torch': torch.__version__,
           'cuda': torch.version.cuda, 'pipeline': '1536_cascade' if vram_gib >= 75 else '1024_cascade',
           'max_num_tokens': 65536 if vram_gib >= 75 else 49152,
           'low_vram': vram_gib < 75}
print('VERIFIED_GPU_PROFILE', json.dumps(profile), flush=True)
(root / 'gpu_profile.json').write_text(json.dumps(profile, indent=2))
model_path = os.environ.get('VIBE_MODEL_DIR', 'microsoft/TRELLIS.2-4B')
pipe = Trellis2ImageTo3DPipeline.from_pretrained(model_path)
pipe.low_vram = profile['low_vram']
try:
    pipe.cuda()
except torch.cuda.OutOfMemoryError:
    pipe.low_vram = False
    pipe.cpu()
    gc.collect()
    torch.cuda.empty_cache()
    pipe.low_vram = True
    profile['low_vram'] = True
    pipe.cuda()
    print('MODEL_RESIDENCY_FALLBACK_CPU_OFFLOAD', flush=True)
if hasattr(pipe.rembg_model, 'model'):
    pipe.rembg_model.model.float()

for job in manifest['jobs']:
    if not job.get('ready') or args.job and job['id'] != args.job:
        continue
    if args.job_list and job['id'] not in args.job_list.split(','):
        continue
    source = Path(manifest['source_root']) / job['image']
    if not source.is_file():
        print('MISSING_INPUT', str(source), flush=True)
        continue
    target = root / job['id']
    target.mkdir(exist_ok=True)
    candidate = target / (job['id'] + '_candidate.glb')
    if candidate.exists() and (target / 'generation.json').exists():
        print('EXISTING_CANDIDATE_SKIP', str(candidate), flush=True)
        continue
    started = time.monotonic()
    torch.cuda.reset_peak_memory_stats()
    # Generated input has a soft alpha halo. Force native TRELLIS rembg instead
    # of trusting its alpha. Keep the original file untouched.
    rgba = Image.open(source).convert('RGBA')
    white = Image.new('RGB', rgba.size, 'white')
    white.paste(rgba, mask=rgba.getchannel('A'))
    cleaned = pipe.preprocess_image(white)
    cleaned.save(target / 'reconstruction_input.png')
    try:
        try:
            mesh = pipe.run(cleaned, seed=job['seed'], preprocess_image=False,
                            pipeline_type=profile['pipeline'],
                            max_num_tokens=profile['max_num_tokens'])[0]
        except torch.cuda.OutOfMemoryError:
            print('INFERENCE_RETRY_SAME_RESOLUTION_WITH_OFFLOAD', job['id'], flush=True)
            pipe.low_vram = False
            pipe.cpu()
            gc.collect()
            torch.cuda.empty_cache()
            pipe.low_vram = True
            profile['low_vram'] = True
            pipe.cuda()
            mesh = pipe.run(cleaned, seed=job['seed'], preprocess_image=False,
                            pipeline_type=profile['pipeline'],
                            max_num_tokens=49152)[0]
        mesh.simplify(16777216)
        # 250k master preserves hands/face; engine LODs are made after QC.
        glb = o_voxel.postprocess.to_glb(
            vertices=mesh.vertices, faces=mesh.faces, attr_volume=mesh.attrs,
            coords=mesh.coords, attr_layout=mesh.layout, voxel_size=mesh.voxel_size,
            aabb=[[-0.5,-0.5,-0.5],[0.5,0.5,0.5]], decimation_target=250000,
            texture_size=1024, remesh=True, remesh_band=1, remesh_project=0,
            verbose=True)
        local_dir = Path('/content/vibe_candidates') / job['id']
        local_dir.mkdir(parents=True, exist_ok=True)
        local_glb = local_dir / candidate.name
        glb.export(str(local_glb), extension_webp=False)
        partial = candidate.with_suffix('.partial')
        shutil.copy2(local_glb, partial)
        partial.replace(candidate)
        evidence = {'job':job, 'profile':profile, 'seconds':time.monotonic()-started,
                    'cuda_peak_allocated_gib':torch.cuda.max_memory_allocated()/1024**3,
                    'cuda_peak_reserved_gib':torch.cuda.max_memory_reserved()/1024**3,
                    'candidate':str(candidate), 'qc_status':'PENDING_VISUAL_AND_TOPOLOGY_REVIEW'}
        (target / 'generation.json').write_text(json.dumps(evidence, indent=2))
        print('CANDIDATE_GENERATED', json.dumps(evidence), flush=True)
        del mesh, glb
    except Exception as exc:
        (target / 'failure.json').write_text(json.dumps({'type':type(exc).__name__,'message':str(exc)}, indent=2))
        raise
    finally:
        gc.collect()
        torch.cuda.empty_cache()
