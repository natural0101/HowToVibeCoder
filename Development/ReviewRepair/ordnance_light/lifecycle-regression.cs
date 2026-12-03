using UnityEngine;
using UnityEngine.Rendering.Universal;
using HowToVibeCoder.Entities;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
if(!Application.isPlaying || Time.timeScale<=0)throw new InvalidOperationException("Lifecycle regression needs ordinary running Play with positive time scale");
var errors=new List<string>();
Application.LogCallback onLog=(message,trace,type)=>{if(type==LogType.Error || type==LogType.Exception || type==LogType.Assert)errors.Add(message);};
Application.logMessageReceived+=onLog;
var roots=new List<GameObject>();
try
{
    for(int i=0;i<4;i++)
    {
        var root=BossOrdnance.Impact(new Vector3(100+i*2,50,100),Vector3.up);roots.Add(root);
        var light=root.GetComponentInChildren<Light>();
        if(!light || light.gameObject==root)throw new InvalidOperationException("Flash must have independent child lifetime");
        light.GetUniversalAdditionalLightData(); // Reproduce the exact RequireComponent relationship.
    }
    float begin=Time.time;
    await Wait.Until(()=>Time.time-begin>.24f,timeoutMs:5000,because:"short flash lifetime");
    if(roots.Any(root=>!root || root.GetComponentInChildren<Light>()))throw new InvalidOperationException("Smoke root vanished too early or short flash remained");
    await Wait.Until(()=>Time.time-begin>1.6f,timeoutMs:5000,because:"smoke cleanup lifetime");
    if(roots.Any(root=>root))throw new InvalidOperationException("Airburst root leaked");
    if(errors.Count>0)throw new InvalidOperationException(string.Join("\n",errors));
    string path="D:/Codex/2026-11-30/x20/work/review_repair/ordnance_light/live-regression.txt";
    File.WriteAllText(path,"PASS: 4 URP-dependent lights removed as child GameObjects; smoke retained at .24s; all roots gone at 1.6s; 0 errors; " + DateTime.UtcNow.ToString("o"));
    return File.ReadAllText(path);
}
finally
{
    Application.logMessageReceived-=onLog;
    foreach(var root in roots)if(root)UnityEngine.Object.Destroy(root);
}
