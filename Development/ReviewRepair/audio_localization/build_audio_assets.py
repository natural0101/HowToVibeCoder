from pathlib import Path
import urllib.request, json, hashlib, wave
import numpy as np
from scipy.signal import resample_poly
base=Path(__file__).parent
out=base/'Audio'/'SFX';out.mkdir(parents=True,exist_ok=True)
source=Path(r'C:/Users/se-20/.gemini/antigravity/scratch/HowToVibeCoder_Unity/Assets/Audio/SFX')
sr=44100;length=20;n=sr*length;t=np.arange(n)/sr
rng=np.random.default_rng(20261201)
def load(name):
    with wave.open(str(source/(name+'.wav'))) as f:
        assert f.getsampwidth()==2
        data=np.frombuffer(f.readframes(f.getnframes()),dtype='<i2').astype(float)/32768
        data=data.reshape(-1,f.getnchannels()).mean(axis=1)
        if f.getframerate()!=sr:data=resample_poly(data,sr,f.getframerate())
        return data
def write(name,data):
    assert np.isfinite(data).all()
    data=np.clip(data,-.98,.98)
    with wave.open(str(out/(name+'.wav')),'wb') as f:
        f.setnchannels(1);f.setsampwidth(2);f.setframerate(sr)
        f.writeframes((data*32767).astype('<i2').tobytes())
def bed(low,high,level):
    spectrum=np.fft.rfft(rng.normal(size=n));freq=np.fft.rfftfreq(n,1/sr)
    # Periodic noise has no artificial crossfade seam at the loop boundary.
    weight=(1-np.exp(-(freq/max(low,1))**4))*np.exp(-(freq/high)**4)
    data=np.fft.irfft(spectrum*weight,n)
    return data/(np.sqrt(np.mean(data*data))+1e-12)*level
def event(dst,clip,second,level):
    start=int(second*sr);indices=(start+np.arange(len(clip)))%n
    dst[indices]+=clip*level
office=load('office_ambient_loop');office=np.tile(office,int(np.ceil(n/len(office))))[:n]
design=office*.34+bed(140,650,.012)
for at in [1.2,6.6,13.7,18.3]:event(design,load('comic_page_turn'),at,.105)
for at in [2.4,2.7,9.3,9.5,15.2,15.45]:event(design,load('case_tick'),at,.16)
write('department_design_ambient',design)
gpu=bed(80,1250,.036)*(1+.12*np.sin(2*np.pi*.15*t))
gpu+=.012*np.sin(2*np.pi*100*t)+.004*np.sin(2*np.pi*200*t)
gpu+=bed(600,2800,.007)*(1+.25*np.sin(2*np.pi*.2*t))
write('department_gpu_ambient',gpu)
security=bed(130,900,.012)+.009*np.sin(2*np.pi*50*t)
for at in [1,5.5,10,14.5,18.8]:event(security,load('reload_clack'),at,.055)
for at in [3.7,3.85,12.7,12.85]:event(security,load('case_tick'),at,.09)
write('department_security_ambient',security)
url='https://opengameart.org/sites/default/files/glass_breaking.wav'
glass=out/'glass_break.wav'
if not glass.exists():glass.write_bytes(urllib.request.urlopen(url,timeout=30).read())
report=[]
for p in sorted(out.glob('*.wav')):
    with wave.open(str(p)) as f:
        params=f.getparams();assert params.sampwidth==2
        d=np.frombuffer(f.readframes(params.nframes),dtype='<i2').astype(float)/32768
        assert np.isfinite(d).all() and len(d)>1000 and np.max(np.abs(d))>.01
        report.append({'file':p.name,'sha256':hashlib.sha256(p.read_bytes()).hexdigest(),'seconds':params.nframes/params.framerate,'channels':params.nchannels,'sampleRate':params.framerate,'peak':float(np.max(np.abs(d))),'rms':float(np.sqrt(np.mean(d*d))),'clippedSamples':int(np.sum(np.abs(d)>=.999))})
(base/'audio_asset_report.json').write_text(json.dumps(report,indent=2),encoding='utf-8')
(base/'Audio'/'THIRD_PARTY_AUDIO.md').write_text('''# Glass Break

Asset: `SFX/glass_break.wav`, original `glass_breaking.wav`, unmodified.
Author: Till Behrend; uploaded with author permission by TinyWorlds.
Source: https://opengameart.org/content/glass-break
File: https://opengameart.org/sites/default/files/glass_breaking.wav
License: Creative Commons Zero 1.0 (CC0), https://creativecommons.org/publicdomain/zero/1.0/
Source page and licensing checked 2026-12-01. Made for Duckstruction.

# Department ambience

New offline sound design, built with `build_audio_assets.py` from deterministic
filtered ventilation noise, electrical hum and the project's existing authored
`office_ambient_loop`, `comic_page_turn`, `case_tick`, and `reload_clack` assets.
No external samples used in these three loops. No original music asset changed.
F2: paper handling and quiet typing; F3: cooling fans, transformer and coolant;
F4: restrained security-room ventilation and relay activity.
''',encoding='utf-8')
print(json.dumps(report,indent=2))
