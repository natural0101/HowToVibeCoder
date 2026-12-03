using System.Linq;
using UnityEngine;
var lights=Object.FindObjectsByType<Light>(FindObjectsSortMode.None);
var fill=lights.Single(l=>Vector3.Distance(l.transform.position,new Vector3(-6,2.6f,6))<.05f);
fill.intensity=1.2f;fill.color=Color.white;fill.range=8;fill.shadows=LightShadows.None;
return new {fill.name,fill.intensity,fill.range};
