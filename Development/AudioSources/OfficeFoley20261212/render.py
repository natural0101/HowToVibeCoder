"""Rebuild HTVC Foley stems from CC0 field recordings. No playback and no Asset writes."""
from pathlib import Path
import argparse, hashlib, json, os

for key in ('OPENBLAS_NUM_THREADS', 'OMP_NUM_THREADS', 'MKL_NUM_THREADS'):
    os.environ[key] = '1'
import numpy as np
from scipy import signal, ndimage
import soundfile as sf

ROOT = Path(__file__).resolve().parent
SR = 44100
SOURCES = ROOT / 'sources'
TAKES = {}
# Exact dry asset frame counts; levels in dB relative to full scale (RMS).
TARGETS = {
    'office_ambient_loop': (441000, -20.414),
    'coffee_sip': (23814, -17.935),
    'water_splash': (21168, -15.210),
    'door_slide': (40572, -13.423),
    'reload_clack': (15876, -20.114),
    'radio_chirp': (14112, -12.951),
    'shiny_sparkle': (41895, -13.396),
    'footstep_water': (11466, -15.923),
}

def sha(p):
    return hashlib.sha256(p.read_bytes()).hexdigest()

def gain(db):
    return 10 ** (db / 20)

def rms(x):
    return np.sqrt(np.mean(x ** 2))

def frames(ms):
    return round(ms * SR / 1000)

def source(name, speed, lo, hi):
    path = SOURCES / (name + ('.flac' if name.startswith(('swallow-', 'bottle-')) else '.ogg'))
    TAKES[path.name] = sha(path)
    samples, sr = sf.read(path, always_2d=True)
    # Pad the ends so the rate change does not wrap across unrelated cut points.
    x = np.pad(samples.mean(axis=1), 1024)
    factor = SR / (sr * speed)
    a, b = round(1024 * factor), round((len(x) - 1024) * factor)
    y = signal.resample(x, round(len(x) * factor))[a:b]
    sos = signal.butter(2, (lo, hi), 'bandpass', fs=SR, output='sos')
    return signal.sosfilt(sos, y)

def taper(x, attack, release):
    a, b = min(len(x), frames(attack)), min(len(x), frames(release))
    x[:a] *= np.linspace(0, 1, a) ** 1.25
    x[-b:] *= np.linspace(1, 0, b) ** 1.25
    return x

def put(dst, name, at, speed, db, lo, hi, start, duration, attack=1, release=25):
    """Time (ms) in the mix, speed ratio, relative RMS, band (Hz), clip bounds (ms).
    Source 'start' is before varispeed; 'duration' and fades are after it."""
    x = source(name, speed, lo, hi)
    i = frames(at)
    j = frames(start / speed)
    y = x[j:j + min(frames(duration), len(dst)-i)].copy()
    taper(y, attack, release)
    dst[i:i+len(y)] += y * (gain(db) / rms(y))

def bed(name, speed, db, lo, hi):
    x = source('sfx100v2_loop_' + name, speed, lo, hi)
    n = TARGETS['office_ambient_loop'][0]
    # Wrap the surplus tape over the beginning. Equal power at the overlap;
    # samples n-1 and 0 in the result are consecutive samples of the recording.
    mix = x[:n].copy()
    k = min(len(x) - n, frames(1350))
    assert k > frames(250)
    phase = np.linspace(0, np.pi/2, k)
    mix[:k] = x[n:n+k] * np.cos(phase) + x[:k] * np.sin(phase)
    return mix * gain(db) / rms(mix)

def render(name):
    y = np.zeros(TARGETS[name][0])
    if name == 'office_ambient_loop':
        # F1: ventilation, fans behind glass and a street filtered through the facade.
        # Avoid speech, periodic phone rings or other attention-catching loop markers.
        y += bed('machine_01', .51, 0, 27, 320)
        y += bed('machine_02', .920, -12, 135, 3400)
        y += bed('highway', 1.045, -15, 150, 1000)
        # Diffuse keystrokes behind the reception desk. Vary rhythm and timbre.
        for n, t in enumerate((1055, 1169, 1272, 1563, 1672, 4550, 4720, 4794, 7731, 7917)):
            put(y, 'sfx100v2_switch_0' + str(1+n%2), t, .88+.04*(n%5),
                -19-n%4, 250, 2300, 5, 150, 4, 35)
        # Pick a quiet cut in a continuous part of the recording. No fades to silence.
        seam = frames(7770)
        i = min(range(seam-2205, seam+2205), key=lambda k: abs(y[k])+abs(y[k-1]))
        return np.roll(y, -i)
    if name == 'coffee_sip':
        # Cup against saucer, short draw, real swallow and cup landing.
        put(y,'dishes_04',0,.92,-8,700,7800,98,107,2,65)
        put(y,'bottle-shake-05',75,.82,-3,260,6500,28,277,25,48)
        put(y,'swallow-04',99,1.14,0,155,5500,0,338,18,55)
        put(y,'swallow-01',333,.99,-5,115,3000,0,156,9,65)
        put(y,'sfx100v2_wood_hit_03',391,.9,-10,110,2200,7,148,1,55)
    if name == 'water_splash':
        # Low water mass, air bubbles and the high skirt of scattered drops.
        put(y,'splash_01',0,1.15,0,170,11500,1,470,1,255)
        put(y,'splash_02',4,.48,-2,125,3250,18,426,2,317)
        put(y,'bottle-shake-04',2,.75,-2,140,1150,18,238,3,167)
        put(y,'plop_02',16,1.04,-6,350,4800,75,142,2,65)
    if name == 'door_slide':
        # Release, sliding carriage on a powered track, pressure hiss, rubber stop.
        put(y,'sfx100v2_door_04',0,.84,-4,120,6800,4,126,1,62)
        put(y,'machine_01',54,.65,0,125,3700,0,790,175,223)
        put(y,'sfx100v2_loop_machine_04',48,1.12,-4,100,1220,310,792,107,198)
        put(y,'sfx100v2_air_02',84,.65,-7,1200,8200,16,683,170,159)
        put(y,'door_close_04',727,1.24,-3,70,4800,44,193,2,68)
    if name == 'reload_clack':
        # Two tightly spaced office hardware catches with a sliding tool between.
        put(y,'sfx100v2_door_04',1,.69,-1,425,9100,4,73,1,27)
        put(y,'sfx100v2_metal_02',53,1.12,-5,375,7800,0,137,19,29)
        put(y,'sfx100v2_switch_01',136,1.04,-1,695,6800,4,187,1,77)
        put(y,'metal_04',162,1.64,-5,520,5300,5,185,1,104)
    if name == 'radio_chirp':
        # Push-to-talk contact and narrowband squelch. Two short, tuned glass pings.
        put(y,'sfx100v2_switch_01',0,1.18,-5,660,4500,4,112,1,22)
        put(y,'sfx100v2_air_03',1,.57,-6,760,3650,13,310,6,46)
        put(y,'glass_02',132,.55,-1,680,3850,4,75,3,26)
        put(y,'sfx100v2_glass_01',201,.60,0,690,3750,9,113,3,52)
    if name == 'shiny_sparkle':
        # Bright five-note reward. Pitch actual glass and bell strikes, not oscillators.
        for t, hz, db in [(0,988,-1),(68,1245,-2),(151,1480,0),(216,1976,-1),(288,2489,0)]:
            put(y,'glass_02',t,hz/2259,db,520,7600,4,630,3,128)
            put(y,'bell_01',t+8,hz/4708,db-8,520,8400,11,649,8,278)
    if name == 'footstep_water':
        # Heel on hard tile, damp shoe contact, small release of droplets.
        put(y,'sfx100v2_wood_hit_02',0,1.17,-2,83,670,8,163,1,89)
        put(y,'sfx100v2_footstep_wet_03',0,1.12,0,190,11400,21,257,2,72)
        put(y,'sfx100v2_footstep_01',2,.94,-5,180,4200,122,218,3,113)
    return taper(y, .65, 16)

def master(y, target):
    # Feed-forward lookahead gain reduction only on peaks. Meter 4x oversampled
    # output and leave at least 1.25 dBTP of margin through sample-rate changes.
    x = y * (gain(target) / rms(y))
    for _ in range(9):
        peak = ndimage.maximum_filter1d(abs(x), frames(6))
        profile = np.minimum(1, gain(-1.85)/np.maximum(peak,1.e-9))
        x *= ndimage.gaussian_filter1d(profile, frames(.85))
        x *= gain(target)/rms(x)
        if abs(signal.resample_poly(x,4,1)).max() <= gain(-1.25):
            break
    x *= min(1,gain(-1.3)/abs(signal.resample_poly(x,4,1)).max())
    return np.rint(x * 32768).astype('<i2')

def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('output', type=Path)
    args = parser.parse_args()
    out = args.output.resolve()
    if 'assets' in {part.lower() for part in out.parts} or out in (ROOT,SOURCES):
        parser.error('Choose an external scratch directory.')
    out.mkdir(parents=True, exist_ok=True)
    manifest = {}
    for name,(length,target) in TARGETS.items():
        TAKES.clear()
        y = master(render(name),target)
        path = out / (name + '.wav')
        sf.write(path,y,SR,subtype='PCM_16')
        manifest[path.name] = dict(frames=length, sha256=sha(path), inputs=dict(TAKES))
    payload = json.dumps(manifest, indent=2, sort_keys=True) + '\n'
    (out / 'hashes.json').write_text(payload,encoding='utf-8')
    expected = ROOT / 'hashes.json'
    if expected.exists() and json.loads(expected.read_text(encoding='utf-8')) != manifest:
        raise SystemExit('Mismatch: verify master hashes and Python environment.')

if __name__ == '__main__':
    main()
