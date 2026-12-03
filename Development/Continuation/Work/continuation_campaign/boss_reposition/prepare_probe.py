from pathlib import Path
p=Path(r'C:/Users/se-20/AppData/Local/Temp/teamon-codex-artifacts/vibecoder-continuation-campaign/20261203_082710/launch.cs')
s=p.read_text()
needle='else yield return Stage("F1 start and basement stairs",90,StartFloor1());'
assert needle in s
s=s.replace(needle,needle+'\n        yield return Press(Key.Escape);\n        yield return Wait(120); // Diagnostic-only paused geometry probe, no campaign acceptance.\n')
q=p.with_name('diagnostic-paused-launch.cs');q.write_text(s);print(q)
