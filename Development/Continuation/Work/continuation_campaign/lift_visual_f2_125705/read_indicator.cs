// Root: execute only during a genuine native lift transition. Read-only; no scene save or label edits.
var root = UnityEngine.GameObject.Find("CampaignLiftTransition");
if (!root) throw new System.InvalidOperationException("No native CampaignLiftTransition is active; do not construct a fixture");
var label = root.GetComponentsInChildren<TMPro.TextMeshPro>(true).Single(t => t.name == "CabinFloorIndicator");
var camera = root.GetComponentsInChildren<UnityEngine.Camera>(true).Single(t => t.name == "LiftPassengerCamera");
float[] V(UnityEngine.Vector3 v) => new[] { v.x, v.y, v.z };
float[] Q(UnityEngine.Quaternion q) => new[] { q.x, q.y, q.z, q.w };
var glyphs = new System.Collections.Generic.List<object>();
for (int i = 0; i < label.textInfo.characterCount; i++)
{
    var ch = label.textInfo.characterInfo[i];
    if (!ch.isVisible) continue;
    var local = new[] { ch.bottomLeft, ch.topLeft, ch.topRight, ch.bottomRight };
    glyphs.Add(new { character = ch.character.ToString(), local = local.Select(V).ToArray(),
        screen = local.Select(v => V(camera.WorldToScreenPoint(label.transform.TransformPoint(v)))).ToArray() });
}
if (glyphs.Count == 0) throw new System.InvalidOperationException("TMP geometry not populated yet; retry next native frame");
return new {
    status = "READ_ONLY_NATIVE_LIFT_SNAPSHOT", frame = UnityEngine.Time.frameCount,
    width = UnityEngine.Screen.width, height = UnityEngine.Screen.height,
    text = label.text, labelLocal = V(label.transform.localPosition), labelRotation = Q(label.transform.localRotation),
    fontSize = label.fontSize, rect = new[] { label.rectTransform.sizeDelta.x, label.rectTransform.sizeDelta.y },
    cameraLocal = V(camera.transform.localPosition), fov = camera.fieldOfView, glyphs,
    anchors = root.GetComponentsInChildren<UnityEngine.Transform>(true).Where(t => t.parent == root.transform)
        .Select(t => new { name = t.name, local = V(t.localPosition), rotation = Q(t.localRotation), scale = V(t.localScale) }).ToArray(),
    colliders = root.GetComponentsInChildren<UnityEngine.Collider>(true)
        .Select(c => new { name = c.name, type = c.GetType().Name, enabled = c.enabled, trigger = c.isTrigger,
            center = V(c.bounds.center), size = V(c.bounds.size) }).ToArray()
};
