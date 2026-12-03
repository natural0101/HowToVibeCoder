# Cloud office prop source

The chair source was generated with microsoft/TRELLIS.2-4B on an actual NVIDIA L4 (23034 MiB), using the single three-quarter input preserved in ../OfficePropsInputs. See generation.json for the observed runtime and peak CUDA memory. No local GPU generation was used.

office_boucle_chair_candidate.glb is the unmodified high-density source, not a shipping asset. It has 229775 triangles and normalized dimensions. Keep it outside Assets; visual review, physical scale, topology cleanup and reduced LODs are required before scene integration. The current saved reception uses the separately authored CAD chair.

The wider four-floor product goal remains open. This source checkpoint is not a release or standalone acceptance.
