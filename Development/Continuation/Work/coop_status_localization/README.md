# Cooperative status localization candidate

Root integrates. This directory contains staging only; owning files are unchanged. No Unity, game or network connection launched by the worker.

Cause: SteamCoopTransport.LastStatus stores raw English text; GameUIManager.RefreshCoopLobbyScreen directly displays it when LAN StatusText is empty. LAN's existing translated strings are stored in the old language and do not update on a later language switch.

## Proposed integration

- Replace Assets/Scripts/Runtime/Coop/SteamCoopTransport.cs and LanCoopSession.cs with the staged copies, or apply the sibling diffs after checking owning hashes in patch_manifest.json.
- Add CoopStatusMessage.cs beside them. Unity generates its meta on import.
- No UI, localization JSON or networking branch changes needed.

CoopStatusMessage stores RU/EN/ZH templates and unchanged arguments. Text is formatted in the current language when read; empty default LAN status remains empty so the existing Steam fallback still works. All33 replacements concern status declarations/assignments only. Steam diagnostic logs remain byte-for-byte unchanged after newline normalization. Exception messages/types, Steam result codes, player names, IP addresses, ports and room counts remain available in the displayed message where they were previously exposed. Backend terms such as Packsize and DllCheck stay in the unchanged warning log; the player sees a short translated explanation.

## Narrow root checks

Open lobby without Steam: RU says Steam is not connected and LAN is available; switch EN/ZH and return without reinitializing transport, observe translated status. Show invalid IP and one retained diagnostic containing braces/punctuation; the explanation changes language while details stay intact. Check host/guest counts and a Steam nickname if already available; do not create external sessions just to validate copy. Inspect long error text bounds in the existing status line. Compile/formatter receipts do not certify live networking or final release pixels.

For Git retain the three .cs files, two .diff files, prepare.py, check_staging.py, patch_manifest.json, checks_receipt.json and this README if desired. Exclude checks/ (generated sources, DLLs, PDBs, response files).
