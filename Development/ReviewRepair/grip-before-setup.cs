using UnityEngine;using HowToVibeCoder.Core;using HowToVibeCoder.Player;
var g=GameStateManager.Instance;var p=PlayerFPSController.Instance;
g.SetScreen(GameScreen.Playing);p.RestoreSavedPose(new Vector3(-2.1f,.05f,1.85f),90f,0f,100,100);p.enabled=false;
foreach(WeaponType kind in System.Enum.GetValues(typeof(WeaponType)))g.OwnedWeaponsMask|=1<<(int)kind;
p.SetFov(74);var w=WeaponSystem.Instance;w.Equip(WeaponType.SawedOff);w.SetSwingAnimForShowcase(0);Time.timeScale=0;
return "frame="+Time.frameCount+" anchor="+w.ViewmodelAnchor.localPosition;