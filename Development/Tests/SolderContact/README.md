# Solder contact regression

`verify.py` extracts `SolderDamageStep`, `SolderEnvironmentStep`, and the DPS
constant from the **current** repository `WeaponSystem.cs`. It compiles those
exact members into two isolated console tests using the selected Unity editor's
bundled .NET runtime and Roslyn compiler. It never starts Unity or a Player.

## Run

Python 3 and a Unity editor with `NetCoreRuntime` and `DotNetSdkRoslyn` are required.
No pip dependencies or machine-specific paths are stored in the harness.

```text
python Development/Tests/SolderContact/verify.py --unity-editor-data "<Unity-editor>/Editor/Data" --output "<external-work>/solder-regression"
```

The repository is inferred from the script location, so the current working
directory does not matter. `--repo` optionally selects an explicit checkout.
The output directory must be outside the repository. Generated sources, response
files, executables, logs, and `verification.json` stay there. Each compiler/test
process uses two managed workers and a 120-second timeout.

## Offline scope

- 42 damage checks: 15/20/30/60/90/120/144/240 FPS, one/two seconds of contact,
  irregular steps, no initial burst, residual reset, and invalid time inputs.
- 23 environment checks: one activation after 100 ms of sustained contact,
  no repetition during a three-second hold, explicit reset/re-contact, and
  invalid or insufficient contact time.

Reset boundaries are simulated in these pure arithmetic tests. They do not prove
that input release, target changes, pause, weapon switching, or downing invoke
the correct Unity lifecycle path. They do not execute physics, NPC behavior,
particles, or rendering. Those are covered by the separate native fixture below.

`verification_20261204.json` records the successful 65-check run at these source
hashes (future runs record their actual current source hashes):

```text
WeaponSystem.cs
ffa4f6ffb0c5ea844778086888d7a9b8eaa15ccc77869d1d8ab1613b38b43e94
SolderContactVFX.cs
e72639dd8ac96a399f8b0cf2fc3afda45a2c929638f3a11ec12acbd18c1c1fde
```

## Native fixture references

QA07 evidence lives under `%TEMP%/teamon-codex-artifacts/htvc-windows-qa/`:

| Run directory | Resolution | Passing checks |
| --- | --- | --- |
| `20261204_011829_5b698ef7` | 1920x1080 | 129 |
| `20261204_011926_b0331602` | 1280x720 | 130 |

Both receipts report `PASS_REVIEW_REQUIRED`, native exit 0, no errors/log findings,
and exact preferences/editor-preferences/save restoration. The compact reference
file records receipt/probe hashes and screenshot filenames; temporary artifacts
may later be removed by the host and are not embedded here.

These are **synthetic InputSystem fixtures**, not OS focus/input or an earned
campaign. The probe starts via `StartNewShift(skipIntroComic:true)`, uses an
existing ordinary NPC with AI frozen and explicitly seeded health/ego, and sets
fixture poses, occluders, and owned-weapon state. It exercises the real contact
input, `NPC.ApplyDamage`, environment activation, release/away/occlusion,
pause/recovery, switching/downing, smoke origin, and FOV behavior.

Root reported visual review of all 16 full-resolution screenshots: smoke visible
at the real tip, no electrical arc or swing, plausible shoulder contact, and
world FOV 60/95 with overlay FOV 74 accepted. This documents that separate review;
re-running the console tests is not a new screenshot or native acceptance.
Campaign, shipping build, and installed-build acceptance remain separate.

After QA07, exactly one Russian text literal and two comments were repaired;
gameplay code stayed unchanged. Shipping will be a separate fresh build with
this text-only delta. Sanitized evidence: `text_repair_evidence_20261204.json`.
Run the portable check with Python 3 (no Unity or dependencies required):
`python Development/Tests/SolderContact/text_repair_check.py`.
It infers the repository from its location; `--repo` selects another checkout.

`text_only_il_evidence_20261204.json` records the QA07-to-current comparison: 2142 methods and 168824 IL instructions, with only the corrected Russian friendly-fire literal changed; shipping acceptance remains separate.
