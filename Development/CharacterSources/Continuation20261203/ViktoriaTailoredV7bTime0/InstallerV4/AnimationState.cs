// Read-only pretransaction animation snapshot; no unload, import or restore operations.
using System;
using System.Linq;
using System.Collections.Generic;
using System.Security.Cryptography;
using UnityEngine;
using UnityEditor;
using UnityEngine.SceneManagement;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
public static class ViktoriaAnimationState
{
    static void Need(bool condition,string message){if(!condition)throw new InvalidOperationException(message);}
    static void Paths(string[] paths){Need(paths.Length==2 && paths.Distinct().Count()==2 && paths.All(p=>p.StartsWith("Assets/Generated/CharacterAnimation/f4_hr_viktoria_2c3c0d88_Idle",StringComparison.Ordinal) && (p.EndsWith(".anim",StringComparison.Ordinal)||p.EndsWith(".controller",StringComparison.Ordinal))),"Only the two canonical Viktoria animation assets allowed");}
    static string Id(UnityEngine.Object o)=>o?GlobalObjectId.GetGlobalObjectIdSlow(o).ToString():"null";
    static string Stable(UnityEngine.Object obj){
        var j=JObject.Parse(EditorJsonUtility.ToJson(obj));
        foreach(var reference in j.DescendantsAndSelf().OfType<JObject>().Where(o=>o["instanceID"]!=null).ToArray()){
            var value=EditorUtility.InstanceIDToObject((int)reference["instanceID"]);reference.RemoveAll();reference["stableObject"]=Id(value);
        }
        return j.ToString(Formatting.None);
    }
    static string Sha(string value){using(var h=SHA256.Create())return BitConverter.ToString(h.ComputeHash(System.Text.Encoding.UTF8.GetBytes(value))).Replace("-","").ToLowerInvariant();}
    public static JObject Capture(string[] paths){
        Paths(paths);var rows=new SortedDictionary<string,object>();
        foreach(var path in paths)foreach(var asset in AssetDatabase.LoadAllAssetsAtPath(path).Where(a=>a)){
            string stable=Stable(asset);rows[path+"|"+Id(asset)]=new{type=asset.GetType().FullName,asset.name,dirty=EditorUtility.IsDirty(asset),sha256=Sha(stable),serialized=JObject.Parse(stable)};
        }
        Need(rows.Count>=2,"Canonical animation assets missing");return JObject.FromObject(rows);
    }
}
