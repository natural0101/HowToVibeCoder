using UnityEngine;using HowToVibeCoder.Core;using HowToVibeCoder.Player;
var p=PlayerFPSController.Instance;p.RestoreSavedPose(new Vector3(-2.1f,.05f,1.85f),90f,0f,100,100);p.enabled=false;p.SetFov(74);Time.timeScale=0;
var w=WeaponSystem.Instance;w.Equip(WeaponType.SawedOff);w.SetSwingAnimForShowcase(0);w.ViewmodelAnchor.Find("VM_SawedOff").localPosition=new Vector3(.19f,0,0);
return Time.frameCount;