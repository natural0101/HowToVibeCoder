"""Bake the 22.5-second lift speaker excerpt. Writes only the chosen scratch file."""
import argparse, os, hashlib, json
from pathlib import Path
for k in ('OMP_NUM_THREADS','MKL_NUM_THREADS','OPENBLAS_NUM_THREADS'):
    os.environ[k] = '1'
import numpy as np
from scipy import signal, ndimage
import soundfile as sf

root = Path(__file__).resolve().parent
src = root / 'Aria.ogg'
parser = argparse.ArgumentParser(description=__doc__)
parser.add_argument('output', type=Path)
dst = parser.parse_args().output.resolve()
if 'assets' in {x.lower() for x in dst.parts} or dst.suffix.lower() != '.wav':
    parser.error('Choose an external scratch .wav file.')
assert hashlib.sha1(src.read_bytes()).hexdigest() == '7fed0e367a65ffd22703fbaac9473677c8bb7fc5'
a, rate = sf.read(src, frames=25 * 96000)
assert rate == 96000 and a.shape == (25 * rate, 2)
sr = 44100
# The cabinet is one point source. Keep a little room either side of the
# piano's range and bring out its midrange without distortion or added hiss.
x = signal.resample_poly(a.mean(axis=1),147,320)
x = signal.sosfilt(signal.butter(2,[155,6150],fs=sr,btype='bandpass',output='sos'),x)
x += .17 * signal.sosfilt(signal.butter(1,[850,2550],fs=sr,btype='bandpass',output='sos'),x)
start = round(1.663 * sr)
x = x[start:start+round(22.5 * sr)]
# Level the quiet opening and louder answer without flattening key attacks.
power = x * x
for window in (.50, .26, .12):
    power = ndimage.uniform_filter1d(power, round(window*sr))
db = 10*np.log10(np.maximum(power,1.e-10))
x *= 10**(np.clip((-33 - db)*.48,-6,4)/20)
x *= (10**(-18/20))/np.sqrt(np.mean(x*x))
# Opening pre-roll + 175 ms raised cosine. Ride gain and final 2 s fade
# belong to the game; only de-click the last 12 ms of the raw asset.
for section in (x[:round(.175*sr)],x[::-1][:round(.012*sr)]):
    section *= .5-.5*np.cos(np.linspace(0,np.pi,len(section)))
# Smooth envelope for short hammer peaks, followed by a true-peak check.
peak = ndimage.maximum_filter1d(abs(x),round(.032*sr))
control = np.minimum(1,10**(-2.2/20)/np.maximum(peak,1.e-12))
for window in (.012,.008,.006):
    control = ndimage.uniform_filter1d(control, round(window*sr))
x *= control
x *= min(1,10**(-2/20)/abs(signal.resample_poly(x,4,1)).max())
sf.write(dst,np.rint(x*32768).astype('<i2'),sr,subtype='PCM_16')
digest = hashlib.sha256(dst.read_bytes()).hexdigest()
print(digest)
if (root/'source.json').exists():
    assert digest == json.loads((root/'source.json').read_text())['output_sha256']
