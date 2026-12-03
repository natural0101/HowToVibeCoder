using System;
using System.Linq;
using System.Reflection;
using System.Diagnostics;
using System.Collections;
using UnityEngine;
using HowToVibeCoder.Floor2;
public static class CostProbeCompileOnly { public static object Run(){
// OPTIONAL ROOT-ONLY probe. Prepared, NOT executed. One Find only; no movement/state/path assignment.
// Set roleIndex to0 for reception->coffee or3 for cat rest->meeting table. Never loops over all NPCs.

const int roleIndex=0;
if(!Application.isPlaying || UnityEngine.SceneManagement.SceneManager.GetActiveScene().name!="Floor2_HR")throw new Exception("F2 Play required");
var employee=UnityEngine.Object.FindObjectsByType<Floor2Employee>(FindObjectsSortMode.None).Single(e=>(int)e.Role==roleIndex);
var assembly=typeof(Floor2Employee).Assembly;
var pointType=assembly.GetType("HowToVibeCoder.Floor2.OfficePoint",true);
var planType=assembly.GetType("HowToVibeCoder.Floor2.Floor2OfficeRoutine",true);
var routeType=assembly.GetType("HowToVibeCoder.Floor2.Floor2OfficeRoute",true);
var plan=planType.GetMethod("ForRole").Invoke(null,new object[]{roleIndex});
var stops=(Array)planType.GetField("Stops").GetValue(plan);if(stops.Length<2)throw new Exception("Stationary role has no route");
var first=stops.GetValue(0);var second=stops.GetValue(1);
var start=first.GetType().GetField("Position").GetValue(first);var goal=second.GetType().GetField("Position").GetValue(second);
var area=planType.GetField("Area").GetValue(plan);area=area.GetType().GetMethod("Include").Invoke(area,new[]{start});
var flags=BindingFlags.Instance|BindingFlags.NonPublic;
var clear=Delegate.CreateDelegate(typeof(Func<,>).MakeGenericType(pointType,typeof(bool)),employee,typeof(Floor2Employee).GetMethod("ClearFoot",flags));
var edge=Delegate.CreateDelegate(typeof(Func<,,>).MakeGenericType(pointType,pointType,typeof(bool)),employee,typeof(Floor2Employee).GetMethod("ClearEdge",flags));
string before=JsonUtility.ToJson(employee.CaptureState());int frame=Time.frameCount;
var watch=Stopwatch.StartNew();var path=(ICollection)routeType.GetMethod("Find").Invoke(null,new[]{start,goal,area,clear,edge});watch.Stop();
if(before!=JsonUtility.ToJson(employee.CaptureState()) || frame!=Time.frameCount)throw new Exception("Unexpected actor/frame mutation");
return new{role=employee.Role.ToString(),elapsedMsIncludingOneReflectionInvoke=watch.Elapsed.TotalMilliseconds,waypoints=path.Count,
    actualUnityPhysics=true,actorStateUnchanged=true,routeAssigned=false,frame,firstCallMayIncludeJit=true};
}}
