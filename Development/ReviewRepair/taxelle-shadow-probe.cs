using UnityEngine;
foreach(var r in GameObject.Find("f2_taxelle_felt_arch").GetComponentsInChildren<Renderer>())r.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
return true;
