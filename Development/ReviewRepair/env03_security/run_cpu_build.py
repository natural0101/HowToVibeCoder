from pathlib import Path
import subprocess,time,json,sys
root=Path(__file__).parent
script=root/(sys.argv[1]if len(sys.argv)>1 else'build_cpu_modules.py')
cmd=[r'C:\Program Files\Blender Foundation\Blender 5.1\blender.exe','--background','--factory-startup','--threads','2','--python-exit-code','1','--python',str(script)]
started=time.monotonic()
try:
    result=subprocess.run(cmd,capture_output=True,text=True,encoding='utf-8',errors='replace',timeout=120)
    (root/(script.stem+'.log')).write_text(result.stdout+result.stderr,encoding='utf-8')
    print(json.dumps(dict(exitCode=result.returncode,elapsedSeconds=round(time.monotonic()-started,2),threads=2,hardTimeout=120,render=False)))
    if result.returncode:print((result.stdout+result.stderr)[-3000:])
    raise SystemExit(result.returncode)
except subprocess.TimeoutExpired as e:
    print('FAIL: Blender exceeded120s and was terminated');raise
