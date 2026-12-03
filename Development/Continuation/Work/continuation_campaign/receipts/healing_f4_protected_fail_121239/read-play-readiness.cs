using System.Linq;
var g = HowToVibeCoder.Core.GameStateManager.Instance;
var p = HowToVibeCoder.Player.PlayerFPSController.Instance;
var scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
var pending = typeof(HowToVibeCoder.Core.GameSaveSystem).GetField("_pendingLoad", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static);
if (pending == null) throw new System.InvalidOperationException("Pending-load lifecycle field unavailable");
return new {
    pid = System.Diagnostics.Process.GetCurrentProcess().Id,
    playing = UnityEditor.EditorApplication.isPlaying,
    compiling = UnityEditor.EditorApplication.isCompiling,
    updating = UnityEditor.EditorApplication.isUpdating,
    frame = UnityEngine.Time.frameCount, realtime = UnityEngine.Time.realtimeSinceStartupAsDouble,
    scene = scene.name, scenePath = scene.path, sceneHandle = (int)scene.handle,
    gameInstance = g ? g.GetInstanceID() : 0, playerInstance = p ? p.GetInstanceID() : 0,
    screen = g ? g.CurrentScreen.ToString() : "missing", floor = g ? g.CurrentFloor : 0,
    started = g && g.HasStartedShift, pendingLoad = pending.GetValue(null) != null,
    drivers = UnityEngine.Resources.FindObjectsOfTypeAll<UnityEngine.MonoBehaviour>().Count(b => b && b.GetType().Name == "FullCampaignInputDriver"),
    driverObjects = UnityEngine.Resources.FindObjectsOfTypeAll<UnityEngine.GameObject>().Count(o => o && o.name == "FullCampaignInputQA")
};
