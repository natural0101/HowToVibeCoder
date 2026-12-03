using System;
using System.Linq;
using System.Reflection;
using System.Collections;
using UnityEngine;
using HowToVibeCoder.Core;
using HowToVibeCoder.Floor2;
using HowToVibeCoder.Player;
public static class ReadbackCompileOnly { public static object Run(){
// ROOT ONLY read-only live observation. No pose/state edits, rendering, save or interaction calls.

if(!Application.isPlaying)throw new Exception("Play required");
var player=PlayerFPSController.Instance;
var flags=BindingFlags.Instance|BindingFlags.NonPublic;
object Field(Floor2Employee e,string key)=>typeof(Floor2Employee).GetField(key,flags)?.GetValue(e);
float[] V(Vector3 v)=>new[]{v.x,v.y,v.z};
return new {
    frame=Time.frameCount,screen=GameStateManager.Instance?.CurrentScreen.ToString(),player=player?V(player.transform.position):null,
    employees=UnityEngine.Object.FindObjectsByType<Floor2Employee>(FindObjectsSortMode.None).OrderBy(e=>(int)e.Role).Select(e=>new {
        role=e.Role.ToString(),position=V(e.transform.position),home=V((Vector3)Field(e,"_home")),
        activity=typeof(Floor2Employee).GetProperty("OfficeActivity")?.GetValue(e),
        routePoints=(Field(e,"_route")as ICollection)?.Count??0,routeStep=Field(e,"_routeStep"),
        dutyStop=Field(e,"_officeStop"),dwellSeconds=Field(e,"_officeWait"),repathWait=Field(e,"_repathWait"),
        windup=Field(e,"_windup"),attackCooldown=Field(e,"_attack"),e.Health,e.Ego,e.Subdued,e.Resolved,
        clearPlayerSight=player?(bool?)typeof(Floor2Employee).GetMethod("ClearSight",flags)?.Invoke(e,new object[]{player.transform.position+Vector3.up,player.transform}):null,
        snapshot=JsonUtility.ToJson(e.CaptureState())
    }).ToArray(),projectiles=UnityEngine.Object.FindObjectsByType<Floor2Projectile>(FindObjectsSortMode.None).Length
};
}}
