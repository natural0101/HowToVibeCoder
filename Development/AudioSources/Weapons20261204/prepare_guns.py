"""Deterministic edits of licensed field recordings, no synthesized layers."""
from pathlib import Path
import argparse,hashlib,json,os
os.environ['OMP_NUM_THREADS']='2'
os.environ['OPENBLAS_NUM_THREADS']='2'
import numpy as np
from scipy.io import wavfile
from scipy.signal import butter,sosfilt,resample_poly
root = Path(__file__).resolve().parent
parser = argparse.ArgumentParser(description="Rebuild recorded audio candidates without installing them.")
parser.add_argument("--output", type=Path, default=root / "work" / "candidate", help="Candidate output directory; default: work/candidate beside this script")
args = parser.parse_args()
# Source masters and provenance manifests remain read-only. Asset installation
# is intentionally a separate operation owned by the release workflow.
src = root
out = args.output.resolve()
repo_assets = root.parents[2] / "Assets"
if out == root or out == repo_assets or repo_assets in out.parents:
    parser.error("Choose a separate work/output directory, never the masters or repository Assets.")
out.mkdir(parents=True, exist_ok=True)
specs=[('uzi_shot','Carl Gustav M45/G_31P.wav',.311,.24,.34),
 ('uzi_shot_02','Carl Gustav M45/G_31P.wav',3.502,.24,.34),
 ('uzi_shot_03','Carl Gustav M45/G_31P.wav',6.729,.24,.34),
 ('shotgun_blast','Nova/O_21P.wav',.432,.65,.52),
 ('shotgun_blast_02','Nova/O_21P.wav',3.467,.65,.52),
 ('shotgun_blast_03','Model 12/K_22P.wav',.846,.65,.52)]
rows=[]
for name,file,attack,duration,peak in specs:
 p=src/Path(file).name;sr,raw=wavfile.read(p)
 x=raw.astype(np.float64)/(2147483648 if raw.dtype==np.int32 else 32768)
 # Mono preserves clear centre image for first-person and spatial world playback.
 x=x.mean(axis=1) if x.ndim==2 else x
 # Locate the start of the actual transient in the annotated 30ms vicinity.
 a=max(0,int((attack-.025)*sr));b=int((attack+.01)*sr)
 region=np.abs(x[a:b]);onset=a+int(np.flatnonzero(region>region.max()*.08)[0])
 start=max(0,onset-int(.002*sr));x=x[start:start+int(duration*sr)].copy()
 x=sosfilt(butter(2,65,fs=sr,btype='highpass',output='sos'),x)
 x=sosfilt(butter(2,10500,fs=sr,btype='lowpass',output='sos'),x)
 x=resample_poly(x,1,2) if sr==96000 else x;rate=48000 if sr==96000 else sr
 # Keep the shot attack intact; taper only the end of the field-recorded decay.
 n=int(.001*rate);x[:n]*=np.linspace(0,1,n)
 n=int((.075 if name.startswith('uzi') else .15)*rate);x[-n:]*=np.linspace(1,0,n)**1.5
 x*=peak/np.max(np.abs(x));pcm=np.rint(x*32767).astype('<i2')
 target=out/(name+'.wav');wavfile.write(target,rate,pcm)
 rows.append(dict(name=name,source=file,sourceSha256=hashlib.sha256(p.read_bytes()).hexdigest(),startSeconds=start/sr,
  durationSeconds=len(x)/rate,peak=float(abs(x).max()),rms=float(np.sqrt(np.mean(x*x))),
  sha256=hashlib.sha256(target.read_bytes()).hexdigest(),sampleRate=rate,channels=1))
(out/'gun-edit-manifest.json').write_text(json.dumps(rows,indent=2))
print(json.dumps(rows,indent=2))
