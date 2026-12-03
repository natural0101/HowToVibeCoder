"""Decide completed vs failed transaction only after root has established Editor exit."""
from pathlib import Path
import hashlib,json,subprocess,sys
def recover(package,project,backups,runner=subprocess.run):
    package=Path(package).resolve();project=Path(project).resolve();results=[]
    for backup in sorted(map(Path,backups)):
        backup=backup.resolve();assert backup.is_relative_to(package),'Backup leaves package'
        if not (backup/'before-files.json').is_file():raise RuntimeError('Transaction backup manifest missing: '+str(backup))
        success=(backup/'install-receipt.json').is_file() and (backup/'installed-files.json').is_file() and not (backup/'closed-editor-restore-required.json').exists();mismatch=[];installed={}
        if success:
            installed=json.loads((backup/'installed-files.json').read_text())
            for rel,expected in installed.items():
                target=(project/rel).resolve();assert target.is_relative_to(project)
                actual=hashlib.sha256(target.read_bytes()).hexdigest() if target.is_file() else None
                if actual!=expected:mismatch.append(rel)
        if not success or mismatch:
            runner([sys.executable,str(package/'restore_closed_editor.py'),str(backup)],check=True,timeout=30)
            runner([sys.executable,str(package/'verify_post_exit.py'),str(backup)],check=True,timeout=30)
            row={'status':'FAILED_INSTALL_CLOSED_EDITOR_RESTORED','backup':str(backup),'installedPostExitMismatches':mismatch}
        else:row={'status':'POST_EXIT_INSTALL_FILES_VERIFIED_VISUAL_PENDING','backup':str(backup),'checked':len(installed)}
        (backup/'root-wrapper-result.json').write_text(json.dumps(row,indent=2));results.append(row)
    return results
