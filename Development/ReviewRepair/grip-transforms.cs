using UnityEngine;using HowToVibeCoder.Player;
var w=WeaponSystem.Instance;
var s=w.ViewmodelAnchor.Find("VM_SawedOff");
var b=new System.Text.StringBuilder();
foreach(var t in s.GetComponentsInChildren<Transform>(true))b.AppendLine(t.name+" pos="+t.localPosition+" rot="+t.localEulerAngles+" scale="+t.localScale);
return b.ToString();