# Resource limits and exact local workflow

These are owner-approved ceilings for this machine, not universal hardware recommendations. Revalidate `work/review_repair/resource_budget/README.md` if they change.

## Local machine

- No local GPU generation or Blender GPU rendering. The owner explicitly objected to background GPU saturation; older requests to consume 96 GB do not override the later restriction.
- Asset workers: CPU geometry only, two threads, hard 120-second timeout; no Unity launch.
- Root Blender visual review: Cycles CPU, two threads, eight samples, one view per invocation, hard 90-second timeout. Stop after the needed visual evidence.
- Root Unity: only `D:/Codex/2026-11-30/x20/work/review_repair/live_editor.py`. It uses a private desktop, `HTVC_AGENT_REVIEW=1`, 20 FPS, a 180-second watchdog and Windows kill-on-close Job Object. Do not extend or bypass the watchdog.
- Snapshot first with `python work/qa_session_state.py snapshot` from task staging parent. The launcher restores exact saved preferences and saves after its owned Editor exits; confirm its receipt.
- Enable auto-tick with `editor set_auto_tick --enabled true --interval-ms 50 --persist false`. Private desktop requires ticking for meaningful movement observations.
- Schedule `UnityEditor.EditorApplication.Exit(0)` through `delayCall` while auto-tick is still enabled. Disabling ticking first can leave the exit queued forever.
- Do not leave an Editor running during unrelated long research or cloud work. Check exact owned processes rather than terminating all Python/Unity/browser processes on the user's PC.
- The QA medium-quality preview is not full-quality release acceptance. Frame caps are not performance headroom measurements.

## Tools and pitfalls

Unity 6000.3.29f1; uGUI 2.0.0; URP 17.3.0; glTFast 6.21.0 were present. Read current manifests. Blender was `C:/Program Files/Blender Foundation/Blender 5.1/blender.exe`.

`work/review_repair/cli.py` wraps `unity command` with the exact Unity project path. `--file` resolves relative to the project, NOT the shell cwd: pass absolute paths for external QA snippets. Read installed command help if a flag fails. Use `unity status --until-ready` after startup/import; don't restart an Editor because it is compiling.

`work/review_repair/resource_budget/compile_staged.py` compiles Runtime and Editor against existing Unity response files without launching Unity. It is not a player build. Keep verification scripts outside `Assets` except deliberately versioned editor helpers.

Serialize Vector3 as numeric arrays in anonymous live diagnostic data; Newtonsoft's Vector3 properties can self-reference. Some list returns are JSONL; don't assume one JSON object. Preserve actual errors rather than replacing failed readbacks with empty results.

Save visual evidence under `%TEMP%/teamon-codex-artifacts/<task>/`. Never use temporary screenshot existence as proof without viewing the pixels.

Scene save can migrate embedded materials and add `UniversalAdditionalLightData` to existing lights. Inspect the YAML diff by object ID; restore unrelated original blocks only after identifying them. Do not run broad slow textual normalization across a whole Unity scene. Reopen after serialized edits. Preserve prefab `.meta` GUIDs and material bindings after reimport.

## Cloud

The last verified GPU was NVIDIA L4, 23034 MiB, not the A100 label shown in a saved notebook profile and not 96 GB. Probe `nvidia-smi` and torch CUDA in the CURRENT runtime before naming the GPU. Use low-VRAM/offload appropriate to the actual GPU, not maximal allocation as a goal.

Colab notebook: `00_GIGAMONSTER_3D_PIPELINE`; known URL and current job handles belong in the dated transfer note. Drive mounting may need normal Google authorization. A successful OAuth response is not a mounted Drive; verify the mount and cache files. Do not alter billing or buy upgrades.

TRELLIS.2 consumes one Image.Image for this pipeline; a three-view sheet is a review reference, not supported multiview conditioning. Use a single transparent three-quarter object input, then assemble separate objects in Unity. Preserve decoded mesh/voxel intermediates before expensive export so export failures do not force repeated inference.

Before a new run, inspect the exact existing PID and OS state plus its checkpoint. Quiet CPU/GPU utilization or an observation timeout is not terminal. Zombie state is terminal, not a running export. Never send SIGCONT to an old PID without verifying its command and stopped state. Resume from a retained checkpoint after an export OOM; do not silently relaunch inference or move the job to the local GPU.
