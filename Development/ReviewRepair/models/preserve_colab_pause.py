from pathlib import Path
import shutil
src=Path('/content/vibe_inputs')
dst=Path('/content/drive/MyDrive/3D_Studio_Colab/HowToVibeCoder_Floors2_4/ReviewRepair/paused_vibe_inputs')
dst.mkdir(exist_ok=True)
saved=[]
for p in src.iterdir():
 if p.is_file() and p.suffix.lower() in ['.py','.json','.png','.log']:
  shutil.copy2(p,dst/p.name)
  saved.append((p.name,p.stat().st_size))
print('PAUSE_BACKUP_SAVED',saved)
