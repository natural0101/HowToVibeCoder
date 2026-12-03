import json, subprocess
from pathlib import Path
PROJECT = Path(r'C:\Users\se-20\.gemini\antigravity\scratch\HowToVibeCoder_Unity')
ROOT = Path(__file__).parent

def command(*args, timeout=90):
    args = list(map(str, args))
    if '--timeout' in args:
        timeout = max(timeout, float(args[args.index('--timeout') + 1]) + 15)
    result = subprocess.run(['unity','command',*map(str,args),'--caller','plugin','--skill','unity-cli',
        '--project-path',str(PROJECT),'--format','json'], capture_output=True, text=True, encoding='utf-8', timeout=timeout)
    if result.returncode:
        raise RuntimeError(result.stdout + '\n' + result.stderr)
    return json.loads(result.stdout) if result.stdout.strip() else {'exit_code': result.returncode, 'stdout': result.stdout, 'stderr': result.stderr}

def evaluate(code, name='current-eval', timeout=90):
    path = ROOT / (name + '.cs')
    path.write_text(code, encoding='utf-8')
    return command('script','eval','--file',path,'--timeout',timeout,timeout=timeout+15)

if __name__ == '__main__':
    import sys
    print(json.dumps(command(*sys.argv[1:]), ensure_ascii=False))
