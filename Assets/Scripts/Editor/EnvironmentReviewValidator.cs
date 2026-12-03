#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace HowToVibeCoder.Editor
{
    /// <summary>Scene geometry/font checks supplement, but never replace, the 1080p review.</summary>
    public static class EnvironmentReviewValidator
    {
        [Serializable] public sealed class SignResult
        {
            public string name,caption;
            public bool overflow,missingGlyph,hasSupport;
            public int clearanceComparisons;
            public List<string> clearanceViolations=new List<string>();
        }
        [Serializable] public sealed class Report
        {
            public string scene;
            public int realtimePointShadows,realtimeSpotShadows,bakedLights;
            public List<string> quadDisplays=new List<string>();
            public List<SignResult> signs=new List<SignResult>();
            public bool mechanicalChecksPassed;
            public string visualAcceptance="Requires fresh in-game 1920x1080 review; this report cannot grant it.";
        }
        public static string Capture(string path)
        {
            var report=new Report {scene=SceneManager.GetActiveScene().name};
            var renderers=UnityEngine.Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None);
            foreach(var light in UnityEngine.Object.FindObjectsByType<Light>(FindObjectsSortMode.None))
            {
                if(light.lightmapBakeType==LightmapBakeType.Baked){report.bakedLights++;continue;}
                if(light.shadows==LightShadows.None)continue;
                if(light.type==LightType.Point)report.realtimePointShadows++;
                if(light.type==LightType.Spot)report.realtimeSpotShadows++;
            }
            foreach(var mesh in UnityEngine.Object.FindObjectsByType<MeshFilter>(FindObjectsSortMode.None))
                if(mesh.sharedMesh && mesh.sharedMesh.name=="Quad" && FullPath(mesh.transform).Contains("Display_"))report.quadDisplays.Add(FullPath(mesh.transform));
            foreach(var text in UnityEngine.Object.FindObjectsByType<TextMeshPro>(FindObjectsSortMode.None))
            {
                if(!text.name.EndsWith("Inscription"))continue;
                text.ForceMeshUpdate();
                var result=new SignResult {name=FullPath(text.transform),caption=text.text,overflow=text.isTextOverflowing,hasSupport=true};
                foreach(char c in text.text)if(!char.IsWhiteSpace(c) && !text.font.HasCharacter(c))result.missingGlyph=true;
                var assembly=text.transform.parent;
                if(assembly.name=="tech_section_gate")result.hasSupport=assembly.Find("GateMullionMount")!=null;
                if(assembly.name=="F2_EntranceTitle")result.hasSupport=assembly.Find("F2_EntranceTitleMachinedStandoff")!=null;
                var plate=assembly.Find(assembly.name+"SatinPlate");
                var plateRenderers=plate?plate.GetComponentsInChildren<Renderer>():Array.Empty<Renderer>();
                var plateBounds=text.GetComponent<Renderer>().bounds;
                if(plateRenderers.Length>0){plateBounds=plateRenderers[0].bounds;foreach(var r in plateRenderers)plateBounds.Encapsulate(r.bounds);}
                bool needsClearance=assembly.name=="ExitBlade" || assembly.name=="arch_entropic_office_w" || assembly.name=="arch_entropic_office_e" || assembly.name=="F4_Archive";
                foreach(var other in renderers)
                {
                    string op=FullPath(other.transform);
                    bool relevant=(assembly.name=="ExitBlade" && op.Contains("CoveLens"))
                        || ((assembly.name=="arch_entropic_office_w" || assembly.name=="arch_entropic_office_e") && op.IndexOf("column",StringComparison.OrdinalIgnoreCase)>=0)
                        || (assembly.name=="F4_Archive" && op.Contains("f4_archive_cabinet"));
                    if(!relevant)continue;
                    result.clearanceComparisons++;
                    var a=plateBounds;var b=other.bounds;
                    var d=Vector3.Max(Vector3.zero,Vector3.Max(a.min-b.max,b.min-a.max));
                    if(d.magnitude<.05f)result.clearanceViolations.Add(op+" clearance="+d.magnitude.ToString("F4"));
                }
                if(needsClearance && result.clearanceComparisons==0)result.clearanceViolations.Add("No obstruction candidates found; audit selector requires inspection.");
                report.signs.Add(result);
            }
            report.mechanicalChecksPassed=report.realtimePointShadows==0 && report.realtimeSpotShadows<=4 && report.quadDisplays.Count==0
                && report.signs.All(s=>!s.overflow && !s.missingGlyph && s.hasSupport && s.clearanceViolations.Count==0);
            string json=JsonUtility.ToJson(report,true);Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path)));File.WriteAllText(path,json);return json;
        }
        static string FullPath(Transform t){string path=t.name;while(t.parent){t=t.parent;path=t.name+"/"+path;}return path;}
    }
}
#endif
