from pathlib import Path
import subprocess,sys
b=Path(__file__).parent/'hero_runtime_v5_qa1'
subprocess.run([sys.executable,str(b/'run_review_phase.py'),'wardrobe','--run-id','hero-v5-wardrobe-live02'],check=True,timeout=75)
subprocess.run([sys.executable,str(b/'root_acceptance/run_root.py'),'headmesh','--root-owned-session','--run-id','hero-v5-headmesh-live01'],check=True,timeout=12)
