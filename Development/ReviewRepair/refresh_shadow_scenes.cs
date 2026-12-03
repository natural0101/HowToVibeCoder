using System;
using System.Linq;
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using HowToVibeCoder.Editor;

if (EditorApplication.isPlaying) throw new InvalidOperationException("Stop Play Mode before scene edits.");
SceneFixesUtility.ApplyAllSceneFixes();
var paths = new[] {Floor1SceneBuilder.ScenePath, Floor2SceneBuilder.ScenePath, UpperFloorSceneBuilder.Floor3Path, UpperFloorSceneBuilder.Floor4Path};
var reports = new System.Collections.Generic.List<object>();
for (int i=0;i<paths.Length;i++) {
    var scene=EditorSceneManager.OpenScene(paths[i]);
    SceneShadowBudget.Apply(i+1);
    var lights=UnityEngine.Object.FindObjectsByType<Light>(FindObjectsInactive.Include,FindObjectsSortMode.None)
        .Where(l=>l.type!=LightType.Directional && l.lightmapBakeType!=LightmapBakeType.Baked && l.shadows!=LightShadows.None).ToArray();
    if(lights.Length>4 || lights.Any(l=>l.type!=LightType.Spot || (int)l.shadowResolution!=512)) throw new InvalidOperationException("Incorrect shadow allocation.");
    reports.Add(new {scene=scene.name,count=lights.Length,resolution=lights.Select(l=>(int)l.shadowResolution).ToArray()});
    EditorSceneManager.MarkSceneDirty(scene);
    if(!EditorSceneManager.SaveScene(scene))throw new InvalidOperationException("Scene save failed.");
}
AssetDatabase.SaveAssets();
EditorSceneManager.OpenScene(paths[0]);
return new {scenes=reports};
