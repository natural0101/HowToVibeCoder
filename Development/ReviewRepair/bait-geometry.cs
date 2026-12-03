using UnityEngine; using System.Linq;
var t=Object.FindObjectsByType<HowToVibeCoder.Entities.InteractableStation>(FindObjectsSortMode.None).First(x=>x.name.Contains("MacBook"));
var colliders=Physics.OverlapSphere(t.transform.position,4).Where(c=>!c.isTrigger).Select(c=>new {name=c.name,bounds=c.bounds,type=c.GetType().Name}).ToArray();
return new {name=t.name,pos=t.transform.position,colliders=colliders};