from pathlib import Path
import argparse,subprocess,shutil,json,hashlib,os
os.environ['OPENBLAS_NUM_THREADS']='2'
import numpy as np
from scipy.io import wavfile
from scipy.signal import butter,sosfilt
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
ffmpeg = shutil.which('ffmpeg')
if not ffmpeg:
    parser.error("ffmpeg must be installed and available on PATH.")
decoded_dir = out / "work"
decoded_dir.mkdir(exist_ok=True)
rows=[]
for name,file,duration,peak,hp,lp in [('hitmarker','impactWood_light_002.ogg',.075,.25,250,6500),('boss_impact','impactMetal_heavy_001.ogg',.7,.42,45,6500)]:
 p=src/file;decoded=decoded_dir/(name+'-decoded.wav')
 subprocess.run([ffmpeg,'-v','error','-y','-threads','2','-i',str(p),'-ac','1','-ar','48000','-c:a','pcm_s16le',str(decoded)],check=True,timeout=30)
 sr,raw=wavfile.read(decoded);x=raw.astype(float)/32768
 onset=int(np.flatnonzero(abs(x)>abs(x).max()*.04)[0]);start=max(0,onset-96)
 x=x[start:start+int(duration*sr)].copy()
 x=sosfilt(butter(2,hp,btype='highpass',fs=sr,output='sos'),x)
 x=sosfilt(butter(2,lp,btype='lowpass',fs=sr,output='sos'),x)
 n=min(len(x)//3,int(.025*sr));x[-n:]*=np.linspace(1,0,n)**1.5
 x[:48]*=np.linspace(0,1,48);x*=peak/max(abs(x))
 target=out/(name+'.wav');wavfile.write(target,sr,np.rint(x*32767).astype('<i2'))
 rows.append(dict(name=name,source=file,sourceSha256=hashlib.sha256(p.read_bytes()).hexdigest(),startSeconds=start/sr,durationSeconds=len(x)/sr,peak=float(abs(x).max()),rms=float(np.sqrt(np.mean(x*x))),sha256=hashlib.sha256(target.read_bytes()).hexdigest()))
(out/'foley-edit-manifest.json').write_text(json.dumps(rows,indent=2));print(json.dumps(rows,indent=2))
