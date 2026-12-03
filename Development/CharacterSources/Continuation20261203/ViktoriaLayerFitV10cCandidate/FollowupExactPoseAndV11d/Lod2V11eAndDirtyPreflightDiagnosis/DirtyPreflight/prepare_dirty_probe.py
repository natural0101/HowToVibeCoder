from pathlib import Path
import subprocess,sys
s=Path(__file__).parent;t=(s/'DirtyReadProbe.cs').read_text();(s/'dirty_read_probe.cs').write_text(t+'\nreturn ViktoriaDirtyReadProbe.Run();\n');c=(s/'compile_upgrade.py').read_text().replace("sources=[S/'Upgrade.cs',S/'InstalledCapture.cs',S/'InstalledGuard.cs']","sources=[S/'DirtyReadProbe.cs']").replace('upgrade_compile_receipt','dirty_probe_compile_receipt');p=s/'compile_dirty_probe.py';p.write_text(c);subprocess.run([sys.executable,str(p)],check=True,timeout=30)
