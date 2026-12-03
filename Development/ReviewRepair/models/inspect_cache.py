import pathlib,subprocess,time
root=pathlib.Path('/content/drive/MyDrive/3D_Studio_Colab')
print('CACHE',[(p.name,p.stat().st_size) for p in (root/'_cache').iterdir()])
print('INPUTS',[p.name for p in (root/'HowToVibeCoder_Floors2_4'/'inputs').iterdir()][:30])
print('TREE',subprocess.getoutput('ls /content/TRELLIS.2'))
print('HF_CACHE',subprocess.getoutput('du -sh /content/drive/MyDrive/3D_Studio_Colab/_cache/hf_home/* 2>/dev/null'))
