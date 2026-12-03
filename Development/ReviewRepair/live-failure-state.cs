using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;
using HowToVibeCoder.Core;
using HowToVibeCoder.Player;
using HowToVibeCoder.Entities;
var g=GameStateManager.Instance;var w=WeaponSystem.Instance;var p=PlayerFPSController.Instance;
return new {frame=Time.frameCount,time=Time.timeScale,screen=g.CurrentScreen.ToString(),g.OwnedWeaponsMask,
    weapon=w.EquippedWeapon.ToString(),enabled=w.enabled,w.IsReloading,w.UziAmmo,w.SawedOffAmmo,
    playerEnabled=p.enabled,down=p.IsDowned,carried=g.CarriedCoder?.name,
    currentKeyboard=Keyboard.current?.name,currentMouse=Mouse.current?.name,
    behaviours=Object.FindObjectsByType<MonoBehaviour>(FindObjectsSortMode.None).Where(b=>b.GetType().FullName.StartsWith("Script")||b is WeaponSystem).Select(b=>new{type=b.GetType().FullName,b.enabled,name=b.name}).ToArray()};
