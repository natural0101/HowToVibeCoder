if (UnityEditor.EditorApplication.isPlayingOrWillChangePlaymode) throw new System.InvalidOperationException("Expected Edit Mode before saved Floor1 open");
for (int i = 0; i < UnityEngine.SceneManagement.SceneManager.sceneCount; i++)
    if (UnityEngine.SceneManagement.SceneManager.GetSceneAt(i).isDirty) throw new System.InvalidOperationException("Dirty edit scene; root must save/review explicitly before campaign");
var opened = UnityEditor.SceneManagement.EditorSceneManager.OpenScene("Assets/Scenes/Floor1_Entropic.unity", UnityEditor.SceneManagement.OpenSceneMode.Single);
if (opened.path != "Assets/Scenes/Floor1_Entropic.unity" || opened.isDirty) throw new System.InvalidOperationException("Saved Floor1 did not open cleanly");
return "Saved Floor1 open in Edit Mode; no scene save performed";
