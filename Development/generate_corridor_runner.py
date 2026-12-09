from pathlib import Path
import numpy as np
from PIL import Image

# Full-runner UV: x is 6.6 m across, y is 28 m along. Fixed seed for reproducibility.
root = Path(__file__).resolve().parents[1]
out = root / 'Assets/Textures/PBR_2026'
n = 2048
x = (np.arange(n, dtype=np.float32)[None, :] + .5) / n
y = (np.arange(n, dtype=np.float32)[:, None] + .5) / n
rng = np.random.default_rng(42)
rib = np.cos(2*np.pi*128*x + .18*np.sin(2*np.pi*7*y))
weft = np.cos(2*np.pi*540*y + .8*np.sin(2*np.pi*128*x))
noise = rng.normal(0, 1, (n,n)).astype(np.float32)
wear = np.exp(-((x-.5)/.19)**4) * (.8 + .2*np.cos(2*np.pi*y*3))
height = .50 + .18*rib*(1-.35*wear) + .045*weft + .025*noise
shade = .91 + .075*rib + .022*weft + .025*noise + .045*wear
color = np.stack([shade*116, shade*107, shade*94],axis=-1).clip(0,255).astype('uint8')
dx = (np.roll(height,-1,axis=1)-np.roll(height,1,axis=1))*1.6
dy = (np.roll(height,-1,axis=0)-np.roll(height,1,axis=0))*.65
normal = np.stack([-dx,-dy,np.ones_like(dx)],axis=-1)
normal /= np.linalg.norm(normal,axis=-1,keepdims=True)
normal = ((normal*.5+.5)*255).clip(0,255).astype('uint8')
# URP metallic map: black metal, alpha is smoothness (inverse roughness).
metal = np.zeros((n,n,4),dtype=np.uint8)
metal[:,:,3] = np.clip(25 + 9*wear + 4*rib + 2*noise,0,255).astype('uint8')
for name, data in [('CorridorRunner_Color.png',color),('CorridorRunner_Normal.png',normal),('CorridorRunner_MetallicSmoothness.png',metal)]:
    Image.fromarray(data).save(out/name, optimize=True)
