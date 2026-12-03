using UnityEngine;using HowToVibeCoder.Player;
var a=WeaponSystem.Instance.ViewmodelAnchor;
foreach(var n in new[]{"VM_MicroUzi","VM_SawedOff"}){var t=a.Find(n);t.localPosition += Vector3.right*(n=="VM_MicroUzi"?.10f:.13f);}
var net=a.Find("VM_CaptureNet");net.localPosition+=Vector3.right*.035f;net.Find("fps_hands_net/Left").localPosition+=Vector3.left*.10f;
return "Applied transient framing candidate";