from pathlib import Path
import shutil
s=Path(__file__).parent;source=s.parent/'viktoria_hem_collar_review'
t=(source/'compile_v11d_preview.py').read_text().replace("sources=[S/'CandidateCaptureV11d.cs',S/'ScopedV11dPreview.cs']","sources=[S/'Upgrade.cs',S/'InstalledCapture.cs',S/'InstalledGuard.cs']").replace('v11d_compile_receipt','upgrade_compile_receipt');(s/'compile_upgrade.py').write_text(t)
t=(s/'Upgrade.cs').read_text();(s/'preflight.cs').write_text(t+'\nreturn ViktoriaV11dUpgrade.Check();\n');(s/'install.cs').write_text(t+'\nreturn ViktoriaV11dUpgrade.Install();\n')
old=s.parent/'viktoria_v7b_install_v4'
for name in ['post_exit_recovery.py','restore_closed_editor.py','verify_post_exit.py']:shutil.copy2(old/name,s/name)
t=(old/'run_root_editor.py').read_text().replace("atomic_*_install/transaction_backup","upgrade_*/transaction_backup");(s/'run_root_editor.py').write_text(t)
print('ENTRYPOINTS_READY')
