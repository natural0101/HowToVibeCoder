"""ROOT ONLY. Attaches to the existing bounded Editor; never launches or extends it."""
from pathlib import Path
import argparse, hashlib, json, os, subprocess, time
import psutil
from prepare import HERE, PROJECT, generate

def main():
    parser=argparse.ArgumentParser(description=__doc__)
    parser.add_argument('phase',choices=('registry','wardrobe','runtime','hardware','neck','headmesh','cleanup'))
    parser.add_argument('--root-owned-session',action='store_true',required=True)
    parser.add_argument('--run-id',required=True)
    args=parser.parse_args()
    owner=json.loads((HERE.parents[2]/'live-editor-process.json').read_text(encoding='utf-8'))
    process=psutil.Process(owner['pid'])
    assert process.name().lower()=='unity.exe' and owner['desktop'].startswith('VibeReview_'),'Not bounded root Editor'
    cmd=process.cmdline();assert '-projectPath' in cmd and Path(cmd[cmd.index('-projectPath')+1]).resolve()==PROJECT.resolve(),'Wrong Unity project'
    assert '-logFile' in cmd and Path(cmd[cmd.index('-logFile')+1]).resolve()==Path(owner['log']).resolve(),'Owned log mismatch'
    remaining=180-(time.time()-process.create_time())
    required=95 if args.phase=='runtime' else 75 if args.phase in ('neck','wardrobe') else 3 if args.phase=='cleanup' else 25
    assert remaining>required,f'Only{remaining:.1f}s left; use a fresh bounded session, do not extend limit'
    manifest=json.loads((HERE.parent/'candidate_manifest.json').read_text(encoding='utf-8'))
    if args.phase!='cleanup':
        for row in manifest['payload']:
            actual=hashlib.sha256((PROJECT/row['target']).read_bytes()).hexdigest()
            assert actual==row['sha256'],'Installed payload differs: '+row['target']
    generated=generate(args.run_id)
    output=Path(os.environ['TEMP'])/'teamon-codex-artifacts'/'hero-runtime-v1'/args.run_id
    if args.phase!='cleanup':assert not output.exists() or not any(output.iterdir()),'Use fresh run-id; preserve all failed/successful evidence'
    output.mkdir(parents=True,exist_ok=True)
    def command(parts,timeout=25):
        result=subprocess.run(['unity','command',*parts,'--caller','plugin','--skill','unity-cli',
            '--project-path',str(PROJECT),'--format','json'],text=True,encoding='utf-8',capture_output=True,timeout=timeout,
            creationflags=subprocess.CREATE_NO_WINDOW)
        if result.returncode:raise RuntimeError(result.stdout+'\n'+result.stderr)
        lines=[json.loads(line) for line in result.stdout.splitlines() if line.strip()] if result.stdout.lstrip().startswith('{') and '\n{' in result.stdout else [json.loads(result.stdout)]
        if any(isinstance(row,dict) and row.get('success') is False for row in lines):raise RuntimeError(result.stdout)
        return lines[0] if len(lines)==1 else lines
    def evaluate(phase):return command(['script','eval','--file',str(generated/f'{phase}.cs'),'--timeout','20'],timeout=25)
    try:
        result=evaluate(args.phase)
        (output/f'{args.phase}-cli.json').write_text(json.dumps(result,ensure_ascii=False,indent=2),encoding='utf-8')
        if args.phase in ('runtime','neck','wardrobe'):
            limit=80 if args.phase=='runtime' else 70
            end=time.monotonic()+limit
            while not (output/f'{args.phase}.json').exists():
                if time.monotonic()>end:raise TimeoutError(f'No {args.phase} receipt within{limit}s')
                if not process.is_running():raise RuntimeError('Bounded Editor exited before phase receipt')
                time.sleep(.5)
        receipt=output/f'{args.phase}.json'
        if receipt.exists():
            data=json.loads(receipt.read_text(encoding='utf-8'))
            print(json.dumps({'phase':args.phase,'status':data.get('status'),'output':str(output)},ensure_ascii=False))
            if data.get('status')=='FAIL':raise RuntimeError(data.get('error','Runtime gate failed'))
            if args.phase=='registry':
                path=PROJECT/'Assets/Resources/GameAssetRegistry.asset'
                (HERE.parent/'registry-post.json').write_text(json.dumps({'sha256':hashlib.sha256(path.read_bytes()).hexdigest(),'rootReceipt':str(receipt)},indent=2))
        elif args.phase!='cleanup':raise RuntimeError('No phase receipt produced; inspect CLI result, do not accept')
        else:print(json.dumps({'phase':args.phase,'output':str(output),'cli':result},ensure_ascii=False))
    finally:
        if args.phase in ('runtime','neck','wardrobe') and process.is_running():
            evaluate('cleanup')

if __name__=='__main__':main()
