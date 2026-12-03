# Shipping assembly filter regression

The production `ShippingPipelineAttributeFilter` implements Unity's supported
`IFilterBuildAssemblies` callback. Release builds exclude exactly
`Unity.Pipeline.Attributes.dll` only when every retained assembly has no incoming
reference to it. Development builds preserve the original input array. No DLL is
deleted from a built payload and no Pipeline package files are modified.

`verify.py` compiles the **current production filter** with minimal Editor API
stubs and the selected editor's real Cecil library. The ten checks cover release
filtering, the production build-option combination, unchanged development/absent
cases, incoming dependencies, duplicate inputs, a misnamed assembly, a corrupt
assembly and null input. The metadata reader never loads product assemblies or
runs their constructors.

```text
python Development/Tests/ShippingAssemblyFilter/verify.py --unity-editor-data "<Unity-editor>/Editor/Data" --output "<external-work>/shipping-filter-tests"
```

The output directory must be fresh and outside the repository. Default inputs
are synthetic PE assemblies, so historical builds are not needed. An optional
`--managed "<preserved-rejected-build>/HowToVibeCoder_Data/Managed"` checks a real
payload containing the Attributes assembly as well; do not point that option at
a corrected shipping build where the assembly should be absent.

Run only after the root-owned Unity/Player session exits. The runner refuses an
active session, applies two-CPU affinity and two managed workers, and bounds each
compiler/test process to 40 seconds within a 120-second overall budget. Python 3
and Unity's bundled .NET compiler/runtime/Cecil are required; no pip package is
needed. Sources and payloads stay read-only; generated files remain external.

`verification_20261204.json` records the already executed candidate checks and
the exact rejected shipping01 audit: 144 assemblies, zero incoming references,
and only the Attributes DLL violating the strict shipping exclusion rule. The
portable wrapper was prepared later during shipping02 and had not been executed
at the time that historical proof was saved. That distinction is intentional.
This test does not replace a fresh native build, clean payload validation,
installation or Player smoke checks.
