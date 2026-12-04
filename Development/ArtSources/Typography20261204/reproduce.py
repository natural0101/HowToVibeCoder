"""Reproduce the world typography raster set; never writes product Assets."""
from pathlib import Path
import argparse,subprocess,sys,json,hashlib,os
for key in ['OMP_NUM_THREADS','OPENBLAS_NUM_THREADS','MKL_NUM_THREADS','NUMEXPR_NUM_THREADS']:os.environ[key]='2'
parser=argparse.ArgumentParser(description=__doc__)
parser.add_argument('--project',type=Path,required=True)
parser.add_argument('--output',type=Path,required=True)
parser.add_argument('--work',type=Path,required=True)
args=parser.parse_args();here=Path(__file__).parent
flags=['--project',str(args.project),'--output',str(args.output),'--work',str(args.work)]
for group in ['upper','world','props','lift','print','legacy','hr','upper_dial','extra']:
    subprocess.run([sys.executable,str(here/'generate_rasters.py'),group]+flags,check=True,timeout=120)
for script in ['finish_lift_digits.py','finish_quarantine.py']:
    subprocess.run([sys.executable,str(here/script)]+flags,check=True,timeout=120)
expected=json.loads((here/'expected_outputs.json').read_text(encoding='utf-8'))
actual={p.name:hashlib.sha256(p.read_bytes()).hexdigest() for p in args.output.glob('*.png')}
if actual!=expected:raise RuntimeError('Output count/hash mismatch: '+str(sorted(set(actual)^set(expected)))+' changed='+str([k for k in actual.keys()&expected.keys() if actual[k]!=expected[k]]))
print('PASS: all',len(actual),'PNG files reproduced exactly.')
