#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using HowToVibeCoder.Entities;
using HowToVibeCoder.Floor2;
using HowToVibeCoder.Player;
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
            public int doorwaysChecked;
            public List<string> doorwayViolations=new List<string>();
            public bool mechanicalChecksPassed;
            public string visualAcceptance="Requires fresh in-game 1920x1080 review; this report cannot grant it.";
        }
        public static string Capture(string path)
        {
            AudioListener.volume = 0f;
            var scene = SceneManager.GetActiveScene();
            var report=new Report {scene=scene.name};
            if (scene.name == "Floor2_HR") CheckGlazedDoorways(scene, report);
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
                && report.doorwayViolations.Count == 0
                && report.signs.All(s=>!s.overflow && !s.missingGlyph && s.hasSupport && s.clearanceViolations.Count==0 && s.sightlineViolations.Count==0);
            string json=JsonUtility.ToJson(report,true);Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path)));File.WriteAllText(path,json);return json;
        }
        static void CheckGlazedDoorways(Scene scene, Report report)
        {
            var roots = scene.GetRootGameObjects();
            var glazing = roots.FirstOrDefault(root => root.name == "F2_ArchGlazing_Overhaul");
            var player = roots.SelectMany(root => root.GetComponentsInChildren<PlayerFPSController>()).FirstOrDefault();
            if (!glazing || !player || !player.TryGetComponent(out CharacterController controller))
            {
                report.doorwayViolations.Add("Cannot measure F2 corridor doors: glazing root or player capsule missing.");
                return;
            }

            Physics.SyncTransforms();
            foreach (string name in new[] { "Door_Archive", "Door_Meeting", "Door_Reception", "Door_Lounge" })
            {
                var door = glazing.transform.Find(name);
                if (!door || !door.gameObject.activeInHierarchy)
                {
                    report.doorwayViolations.Add(name + ": missing or inactive doorway");
                    continue;
                }

                report.doorwaysChecked++;
                float radius = controller.radius;
                // World-up standing capsule at the sill. Keep its bottom above the floor finish.
                Vector3 foot = door.position + Vector3.up * .05f;
                Vector3 lower = foot + Vector3.up * radius;
                Vector3 upper = foot + Vector3.up * (player.StandHeight - radius);
                foreach (var hit in Physics.OverlapCapsule(lower, upper, radius, ~0, QueryTriggerInteraction.Ignore))
                {
                    if (hit.gameObject.scene != scene || hit.transform.IsChildOf(player.transform) ||
                        hit.GetComponentInParent<Floor2Employee>() || hit.GetComponentInParent<BugFrogNPC>()) continue;
                    report.doorwayViolations.Add(name + ": threshold blocked by " + FullPath(hit.transform));
                }

                // F2 traffic runs along door.right. Cover the full 1.04 m leaf swing on
                // either side of the sill, at standing height and one player diameter wide.
                Vector3 passageExtents = new Vector3(1.2f, player.StandHeight * .5f, radius);
                Matrix4x4 worldToPassage = Matrix4x4.TRS((lower + upper) * .5f, door.rotation, Vector3.one).inverse;
                foreach (string leaf in new[] { "GlassLeafPivot_S/GlassPane", "GlassLeafPivot_N/GlassPane" })
                {
                    var pane = door.Find(leaf);
                    if (!pane || !pane.gameObject.activeInHierarchy ||
                        !pane.TryGetComponent(out MeshRenderer renderer) || !renderer.enabled ||
                        !pane.TryGetComponent(out MeshFilter mesh) || !mesh.sharedMesh || mesh.sharedMesh.vertexCount == 0)
                    {
                        report.doorwayViolations.Add(name + ": missing glass panel " + leaf);
                        continue;
                    }
                    if (PaneOverlapsPassage(mesh.sharedMesh.bounds, worldToPassage * pane.localToWorldMatrix, passageExtents))
                        report.doorwayViolations.Add(name + ": glass obstructs the standing passage at " + leaf);
                }
            }
        }
        static bool PaneOverlapsPassage(Bounds meshBounds, Matrix4x4 paneToPassage, Vector3 passageExtents)
        {
            Vector3 center = paneToPassage.MultiplyPoint3x4(meshBounds.center);
            Vector3 x = paneToPassage.MultiplyVector(Vector3.right * meshBounds.extents.x);
            Vector3 y = paneToPassage.MultiplyVector(Vector3.up * meshBounds.extents.y);
            Vector3 z = paneToPassage.MultiplyVector(Vector3.forward * meshBounds.extents.z);

            bool SeparatedOn(Vector3 axis)
            {
                float passageRadius = Mathf.Abs(axis.x) * passageExtents.x + Mathf.Abs(axis.y) * passageExtents.y
                    + Mathf.Abs(axis.z) * passageExtents.z;
                float paneRadius = Mathf.Abs(Vector3.Dot(axis, x)) + Mathf.Abs(Vector3.Dot(axis, y)) + Mathf.Abs(Vector3.Dot(axis, z));
                return Mathf.Abs(Vector3.Dot(axis, center)) > passageRadius + paneRadius;
            }

            // Box separation: test both sets of face normals and all nine edge pairs.
            // Parallel edges produce a zero axis, which cannot separate the volumes.
            foreach (Vector3 axis in new[] { Vector3.right, Vector3.up, Vector3.forward })
            {
                if (SeparatedOn(axis) || SeparatedOn(Vector3.Cross(axis, x)) ||
                    SeparatedOn(Vector3.Cross(axis, y)) || SeparatedOn(Vector3.Cross(axis, z))) return false;
            }
            return !SeparatedOn(Vector3.Cross(x, y)) && !SeparatedOn(Vector3.Cross(y, z)) && !SeparatedOn(Vector3.Cross(z, x));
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
