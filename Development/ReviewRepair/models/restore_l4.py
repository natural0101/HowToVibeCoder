#@title How to Vibe Coder — восстановление проверенного A100 окружения
import pathlib, subprocess, os
OUT = pathlib.Path('/content/drive/MyDrive/3D_Studio_Colab/HowToVibeCoder_Floors2_4')
OUT.mkdir(parents=True, exist_ok=True)
script = r'''#!/usr/bin/env bash
set -euo pipefail
CACHE_DIR="/content/drive/MyDrive/3D_Studio_Colab/_cache"
ENV_DIR="/root/micromamba/envs/trellis2"
echo "RESTORE_STARTED $(date -u +%FT%TZ)"
if ! command -v zstd >/dev/null 2>&1; then
  apt-get update -qq
  DEBIAN_FRONTEND=noninteractive apt-get install -y -qq zstd libjpeg-dev libgl1 libegl1 libxrender1 gcc-12 g++-12
fi
if [ ! -x "$ENV_DIR/bin/python" ]; then
  echo "EXTRACTING_CACHED_ENV"
  tar --zstd -xf "$CACHE_DIR/trellis2_a100_env.tar.zst" -C /
fi
export CUDA_HOME="$ENV_DIR"
export CUDA_PATH="$ENV_DIR"
export PATH="$ENV_DIR/bin:$PATH"
export LD_LIBRARY_PATH="$ENV_DIR/targets/x86_64-linux/lib:$ENV_DIR/lib:${LD_LIBRARY_PATH:-}"
export PYTHONPATH=/content/TRELLIS.2
export HF_HOME="$CACHE_DIR/hf_home"
export TORCH_CUDA_ARCH_LIST=8.9
if [ ! -d /content/TRELLIS.2 ]; then git clone --recursive --depth 1 https://github.com/microsoft/TRELLIS.2.git /content/TRELLIS.2; fi
cd /content/TRELLIS.2
"$ENV_DIR/bin/python" - <<'PY'
import torch, json
import flash_attn, cumesh, flex_gemm, o_voxel, nvdiffrast
from trellis2.pipelines import Trellis2ImageTo3DPipeline
print('VERIFIED_RESTORED_ENV',json.dumps({'torch':torch.__version__,'cuda':torch.version.cuda,'gpu':torch.cuda.get_device_name(0),'vram_bytes':torch.cuda.get_device_properties(0).total_memory}),flush=True)
print('CUDA_SMOKE', (torch.ones(32,device='cuda')*3).sum().item(), flush=True)
PY
echo "RESTORE_COMPLETE $(date -u +%FT%TZ)"
'''
pathlib.Path('/content/vibe_restore.sh').write_text(script)
log = open(OUT / 'restore.log', 'w')
proc = subprocess.Popen(['bash','/content/vibe_restore.sh'], stdout=log, stderr=subprocess.STDOUT, start_new_session=True)
print('RESTORE_PID', proc.pid, 'LOG', str(OUT / 'restore.log'))

