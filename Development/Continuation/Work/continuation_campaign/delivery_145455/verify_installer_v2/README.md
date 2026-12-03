# Installer verification helper v2

Staging-only sibling. It has not been run against the owner's installer or state. Root's stable delivery acceptance is separate evidence; offline checks of this helper do not replace it.

The old verifier restored only two uninstall registry branches. A prior test left game/uninstall Start Menu shortcuts pointing into TEMP. Root repaired the actual delivery by installing into LocalAppData/Programs/HowToVibeCoderDevelopment and checking its current shortcuts/payload/player.

This helper additionally snapshots/restores exactly eight allowed shortcut paths: three game/uninstall names in user and common Programs/How to Vibe Coder, and one How to Vibe Coder.lnk on user/common desktops. Names are the exact game name plus English and Russian uninstall names from the Inno spec. Known Folder APIs honor OneDrive desktop redirection. No foreign shortcut enumeration, recursive deletion, broad wildcard or all-StartMenu backup is used. New empty game folders may be removed; other files in them are preserved. Reparse-point game paths are refused.

The same two HKCU uninstall keys are restored, independently from shortcut restoration so a registry failure cannot suppress the shortcut attempt. Recovery remains in TEMP on failure. The helper does not repair pre-existing bad shortcuts: it restores exactly its own baseline, so root must first establish the desired stable baseline.

Install launch requires --run plus exact installer and Assembly-CSharp fingerprints. Without --run it is read-only preflight. The private-desktop installer and children belong to a kill-on-close Job Object, two CPU cores and180second timeout. Restore waits for the entire owned process tree to exit, including timeout cleanup. Concurrent product/Editor/installer processes cause refusal. All source shipping-file hashes are compared against the isolated installation, and source/installer changes reject acceptance. The installed game is never launched automatically.

Root invocation example (fresh fingerprints required):

```powershell
python verify_installer_v2.py --setup 'D:/Codex/2026-12-03/how-to-vibe-coder-continuation/outputs/HowToVibeCoder_Development_Setup.exe' --source 'C:/Users/se-20/.gemini/antigravity/scratch/HowToVibeCoder_Unity/Builds/Win64' --setup-sha256 <freshSHA> --assembly-sha256 <freshAssemblySHA> --run
```

Accept only INSTALL_PAYLOAD_AND_OWNER_SHORTCUTS_PASS with nativeExitCode0, ownedTreeExited, payloadMatched, uninstall_registry_restored and shortcuts_restored_exactly all true and errors empty. Check_helper exercises actual filesystem snapshot/restore functions on staging-only fixture bytes while native process creation and owner registry writes are prohibited. No live helper acceptance is claimed. Do not archive fixture fakeEXEs, any .lnk bytes or state-before/state-restored recovery files.
