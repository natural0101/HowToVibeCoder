from google.colab import files
from pathlib import Path
import os,shutil
os.chdir('/content/vibe_inputs')
items=files.upload()
for name,data in items.items():
 p=Path(name)
 if p.name!='designer_head_reference.png':raise RuntimeError('Unexpected task upload')
 dst=Path('/content/drive/MyDrive/3D_Studio_Colab/HowToVibeCoder_Floors2_4/inputs')/p.name
 shutil.copy2(p,dst)
 print('HEAD_REFERENCE_UPLOADED',p.name,len(data))

