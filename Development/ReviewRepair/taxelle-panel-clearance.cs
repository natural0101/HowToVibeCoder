using UnityEngine;
var panel=GameObject.Find("f2_taxelle_felt_arch");
panel.transform.position+=Vector3.forward*.10f;
foreach(var r in panel.GetComponentsInChildren<Renderer>())r.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.On;
return true;
