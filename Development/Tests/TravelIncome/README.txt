Travel income and shift rank: portable offline regression

Files to retain together under Development/Tests/TravelIncome:
  run.py
  RankTests.cs
  README.txt

No installed packages are required beyond Python3 and a .NET6+ compiler/runtime.
The runner never starts Unity/Player, edits source, uses Library/Bee response
files, or loads a staged candidate. It reads the current repository on every run.

From a repository checkout with a .NET SDK on PATH:
  python Development/Tests/TravelIncome/run.py --out <new-external-output-folder>

Using the compiler/runtime shipped with the installed Unity Editor:
  python Development/Tests/TravelIncome/run.py --unity-data <Editor/Data> --out <new-external-output-folder>

When run outside a checkout, add --repo <Unity-repository>.
An explicit SDK host can be selected with --dotnet <path-to-dotnet>.
Output must be a new directory outside the repository. No existing artifact is
deleted or overwritten. The runner caps itself at two allowed CPU cores where
the platform supports affinity, uses two managed workers and a total120s budget.

Production ownership:
  GameSaveSystem.QueueTravelToFloor: exactly one data.Contracts assignment,
    extracted only from that method's current body, with comments/strings masked.
  GameStateManager.ContractSaveState: actual nested declaration, fields/defaults.
  ShiftResultRank.cs: actual unmodified owning production source compiled directly.

RED deliberately replaces only the extracted assignment with the historical bug
data.Contracts = null; in external generated test code. This must compile and
fail specifically at floor2 cumulative-income preservation.
GREEN compiles the current production assignment and must report exactly48
passing checks. It covers rank thresholds/overflow, serialization, cash spending,
transient seat/time independence, and earned8000/cash1000 through F2/F3/F4 with
cash subsequently spent to0, persistent rank B/80 and reset floor-local contracts.

verification.json records SHA256 of every production input and the test source,
the actual extracted assignment, both phases, return codes and exact output.
Success is RED_GREEN_PASS. Production inputs must remain unchanged during tests.

Scope boundary:
SavedShift is a test projection of the owning save fields. Serialization here is
System.Text.Json IncludeFields, not Unity JsonUtility. The gsm input supplies
the cumulative income from the departure snapshot. This proves the isolated
travel assignment/state/rank regression; it does not execute SaveNow, restore
callbacks, native saves, scene loading, lift interaction or the earned campaign.
Those remain distinct root-owned live acceptance gates.
