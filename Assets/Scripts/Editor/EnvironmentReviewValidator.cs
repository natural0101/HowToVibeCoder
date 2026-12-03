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
            public int clearanceComparisons,sightlineComparisons;
            public List<string> sightlineViolations=new List<string>();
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
                var plate=assembly.Find(assembly.name+"SatinPlate");
                if(assembly.name=="F2_EntranceTitle")
                {
                    // StandoffPlate builds four separate spacers, not the retired single mount.
                    var spacers=assembly.Cast<Transform>().Where(t=>t.name==assembly.name+"TurnedSpacer").ToArray();
                    result.hasSupport=HasPhysicalMesh(plate) && spacers.Length==4 && spacers.All(HasPhysicalMesh);
                }
                var plateRenderers=plate?plate.GetComponentsInChildren<Renderer>():Array.Empty<Renderer>();
                var plateBounds=text.GetComponent<Renderer>().bounds;
                if(plateRenderers.Length>0){plateBounds=plateRenderers[0].bounds;foreach(var r in plateRenderers)plateBounds.Encapsulate(r.bounds);}
                bool needsClearance=assembly.name=="ExitBlade" || assembly.name=="arch_entropic_office_w" || assembly.name=="arch_entropic_office_e" || assembly.name=="F4_Archive";
                foreach(var other in renderers)
                {
                    string op=FullPath(other.transform);
                    bool relevant=(assembly.name=="ExitBlade" && op.Contains("CoveLens"))
                        || ((assembly.name=="arch_entropic_office_w" || assembly.name=="arch_entropic_office_e") && IsAtriumPillar(op))
                        || (assembly.name=="F4_Archive" && op.Contains("f4_archive_cabinet"));
                    if(!relevant)continue;
                    result.clearanceComparisons++;
                    var a=plateBounds;var b=other.bounds;
                    var d=Vector3.Max(Vector3.zero,Vector3.Max(a.min-b.max,b.min-a.max));
                    if(d.magnitude<.05f)result.clearanceViolations.Add(op+" clearance="+d.magnitude.ToString("F4"));
                }
                if(needsClearance && result.clearanceComparisons==0)result.clearanceViolations.Add("No obstruction candidates found; audit selector requires inspection.");
                if(assembly.name=="arch_entropic_office_w" || assembly.name=="arch_entropic_office_e")
                {
                    int side=assembly.name=="arch_entropic_office_e"?1:-1;
                    bool inner=Vector3.Dot(assembly.forward,Vector3.right*side)>.9f;
                    var eye=inner?new Vector3(side*8f,1.66f,7.5f):new Vector3(side*11.2f,1.66f,assembly.position.z);
                    var mounts=assembly.Cast<Transform>().Where(t=>t.name=="ConcealedWingWallMount").ToArray();
                    result.hasSupport=mounts.Length==2&&mounts.All(HasPhysicalMesh);
                    var pillars=renderers.Where(r=>IsAtriumPillar(FullPath(r.transform))).ToArray();
                    if(pillars.Length==0)result.sightlineViolations.Add("No actual atrium pillar geometry found.");
                    foreach(float x in new[]{-.79f,0,.79f})foreach(float y in new[]{-.115f,0,.115f})
                    {
                        var target=assembly.TransformPoint(new Vector3(x,y,-.021f));var delta=target-eye;
                        var ray=new Ray(eye,delta.normalized);result.sightlineComparisons++;
                        foreach(var obstruction in pillars)
                            if(obstruction.bounds.IntersectRay(ray,out float distance)&&distance<delta.magnitude-.01f)
                                result.sightlineViolations.Add(FullPath(obstruction.transform)+" hides edge "+target);
                    }
                }
                report.signs.Add(result);
            }
            report.mechanicalChecksPassed=report.realtimePointShadows==0 && report.realtimeSpotShadows<=4 && report.quadDisplays.Count==0
                && report.signs.All(s=>!s.overflow && !s.missingGlyph && s.hasSupport && s.clearanceViolations.Count==0 && s.sightlineViolations.Count==0);
            string json=JsonUtility.ToJson(report,true);Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path)));File.WriteAllText(path,json);return json;
        }
        static bool IsAtriumPillar(string path)
        {
            return path.Split('/').Any(part=>part.StartsWith("TravertinePillar_",StringComparison.Ordinal)||part.StartsWith("PillarBronze",StringComparison.Ordinal));
        }
        static bool HasPhysicalMesh(Transform part)
        {
            if(!part || !part.gameObject.activeInHierarchy)return false;
            return part.GetComponentsInChildren<MeshRenderer>().Any(renderer=>
            {
                var filter=renderer.GetComponent<MeshFilter>();
                return renderer.enabled && filter && filter.sharedMesh && filter.sharedMesh.vertexCount>0;
            });
        }
        static string FullPath(Transform t){string path=t.name;while(t.parent){t=t.parent;path=t.name+"/"+path;}return path;}
    }
}
#endif
