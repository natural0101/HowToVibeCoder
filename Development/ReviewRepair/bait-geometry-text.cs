using UnityEngine; using System.Linq;
var t=Object.FindObjectsByType<HowToVibeCoder.Entities.InteractableStation>(FindObjectsSortMode.None).First(x=>x.name.Contains("MacBook"));
return t.name+" "+t.transform.position+"\n"+string.Join("\n",Physics.OverlapSphere(t.transform.position,4).Where(c=>!c.isTrigger).Select(c=>c.name+" "+c.GetType().Name+" "+c.bounds));