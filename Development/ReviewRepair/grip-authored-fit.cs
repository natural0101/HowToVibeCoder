using UnityEngine;using HowToVibeCoder.Player;
var t=WeaponSystem.Instance.ViewmodelAnchor.Find("VM_SawedOff/weapon_shotgun_90s");
t.localPosition=new Vector3(.18f,-.12f,.66f);t.localRotation=Quaternion.Euler(0,180,0);
return t.localToWorldMatrix.ToString();