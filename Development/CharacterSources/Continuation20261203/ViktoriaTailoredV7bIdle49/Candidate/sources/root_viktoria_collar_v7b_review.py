"""Root-only one-view review using the established v5b lighting/camera contract."""
from pathlib import Path
import sys
S=Path(__file__).parent
args=sys.argv[sys.argv.index('--')+1:] if '--' in sys.argv else []
if len(args)!=4 or args[0]!='--allow-root-render':raise RuntimeError('Root authorization, LOD, frame and view required')
lod=int(args[1]);frame=int(args[2]);view=args[3]
if lod not in [0,1,2] or frame not in [1,10,19,28,37,46,55,64,73] or view not in ['modular_front','modular_profile','modular_full','modular_deform']:raise ValueError(args)
code=(S/'root_viktoria_v5b_lod0_review.py').read_text()
code=code.replace('models/candidates/viktoria_optimized_v5b_20261203/Viktoria_LOD0.blend',f'models/candidates/viktoria_collar_v7b_20261203/Viktoria_LOD{lod}_Idle.blend')
code=code.replace('sc.frame_set(1)',f'sc.frame_set({frame})')
code=code.replace('vibecoder-viktoria-lod0-v5b-20261203',f'vibecoder-viktoria-collar-v7b-lod{lod}-frame{frame}-20261203')
sys.argv=[sys.argv[0],'--','--allow-root-render',view]
exec(compile(code,str(S/'root_viktoria_v5b_lod0_review.py'),'exec'))
