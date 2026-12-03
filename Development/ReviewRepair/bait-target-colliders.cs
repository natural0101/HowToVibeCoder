using UnityEngine;using System.Linq;
var t=Object.FindObjectsByType<HowToVibeCoder.Entities.InteractableStation>(FindObjectsSortMode.None).First(x=>x.name.Contains("MacBook"));
return string.Join("\n",t.GetComponentsInChildren<Collider>(true).Select(c=>c.name+" trigger="+c.isTrigger+" "+c.bounds));