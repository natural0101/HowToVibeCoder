"""Blender 5.1 background. Quarter-sawn boards and a bent perimeter around the F2 stage.
The texture is generated at the full size of the 12.2 m platform, not a repeating tile.
"""
from pathlib import Path
import bpy
import numpy as np

side = 2048
diameter = 12.2
step = diameter / side
rng = np.random.default_rng(8151)
out = Path(__file__).resolve().parents[2] / "Assets/Textures/Floor2"
axis = (np.arange(side, dtype=np.float32) + .5)*step - diameter/2
value = np.zeros((side, side), np.float32)
height = np.zeros_like(value)


def fibre(length, across, density):
    # Rays of varying width split and bend round the centre of each cut.
    sweep = rng.uniform(-.011, .011)
    offset = rng.uniform(0, 7)
    a = across + sweep*length + .003*np.sin(length*8 + offset) + .0007*np.sin(length*21)
    a += .0009*np.sin(106*a + offset + length*4)
    line = a*density + .34*np.sin(a*50 + length*.7 + offset)
    grain = .024*np.sin(line) - .057*(.5+.5*np.cos(line*1.69))**7
    rays = rng.normal(0, .024, across.shape).astype('f')
    pores = rng.normal(0, .014, grain.shape).astype('f')
    return grain + rays + pores + .039*np.sin(57*a + offset)


# Stagger joints. Each board has its own drift, pore density and tone.
for ix in range(0, side, 32):
    y = -diameter/2 - rng.uniform(.0,1.42)
    while y < diameter/2:
        end = y + rng.uniform(1.25, 2.15)
        low, high = np.searchsorted(axis, [y, end])
        if high > low:
            u = np.arange(32,dtype='f')[None,:]*step
            v = axis[low:high,None]-y
            grain = fibre(v, u, rng.uniform(190,370))
            edge = np.minimum(np.minimum(u, 31*step-u), np.minimum(v, end-y-v))
            joint = np.clip(1 - edge/.0065, 0, 1)
            k = np.s_[low:high,ix:ix+32]
            value[k] = grain + rng.normal(0,.044) - .27*joint
            height[k] = grain*.0018 - joint*.0013
        y = end

# Narrow brass fillet separates the boards from the curved end cuts.
x,z = np.meshgrid(axis,axis)
r = np.hypot(x,z)
outer = r > 5.72
theta = np.arctan2(x[outer],z[outer])
arc = (theta/np.pi*16) % 1
t = r[outer]-5.72
line = .035*np.cos(t*243 + np.sin(arc*6)*.33) + rng.normal(0,.024,t.shape)
value[outer] = line - .22 - .28*(np.minimum(arc,1-arc)<.003)
height[outer] = line*.0015
rgb = np.array([146,104,75],dtype='f')/255 * (1+value[:,:,None])
rgb[abs(r-5.708)<.018] = [.15,.105,.08]
rgb[abs(r-5.708)<.010] = [.72,.54,.32]
# A tangent-space normal map gives the join a grazing highlight without geometry seams.
dz,dx = np.gradient(height,step)
n = np.stack([-dx,-dz,np.ones_like(dz)],axis=2)
n /= np.linalg.norm(n,axis=2,keepdims=True)


def save(name, pixels):
    image = bpy.data.images.new(name, width=side, height=side, alpha=False)
    image.colorspace_settings.name = 'Non-Color'
    data = np.ones((side,side,4),dtype=np.float32)
    data[:,:,:3] = pixels.clip(0,1)
    image.pixels.foreach_set(data.ravel())
    image.filepath_raw = str(out/(name+'.png'))
    image.file_format = 'PNG'
    image.save()


save('PitchOak', rgb)
save('PitchOakNormal', .5 + .5*n)
