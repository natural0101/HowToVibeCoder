#if UNITY_EDITOR
using System.IO;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace HowToVibeCoder.Editor
{
    public static class OvernightVisualAudit
    {
        public static void PolishAndCaptureF1()
        {
            var scene = EditorSceneManager.OpenScene("Assets/Scenes/Floor1_Entropic.unity", OpenSceneMode.Single);

            // 1. Move any potted plant standing directly in front of LobbyFloorDirectory_2026
            var dirStand = GameObject.Find("LobbyFloorDirectory_2026");
            if (dirStand != null)
            {
                Vector3 dirPos = dirStand.transform.position;
                foreach (var tmp in dirStand.GetComponentsInChildren<TextMeshPro>(true))
                {
                    if (tmp.text != null && tmp.text.Contains("·"))
                        tmp.text = tmp.text.Replace("·", "—");
                }

                foreach (var go in Object.FindObjectsByType<GameObject>(FindObjectsSortMode.None))
                {
                    if (go == null || !go.activeInHierarchy) continue;
                    string n = go.name.ToLowerInvariant();
                    if (!n.Contains("plant") && !n.Contains("ficus") && !n.Contains("pot")) continue;
                    // Only move top-level plant roots, not child leaves
                    if (go.transform.parent != null && (go.transform.parent.name.ToLowerInvariant().Contains("plant") || go.transform.parent.name.ToLowerInvariant().Contains("ficus")))
                        continue;
                    Vector3 p = go.transform.position;
                    if (Mathf.Abs(p.y - dirPos.y) < 2.2f && Vector2.Distance(new Vector2(p.x, p.z), new Vector2(dirPos.x, dirPos.z)) < 2.8f)
                    {
                        // Tuck plant cleanly beside the sofa / out of the directory sightline
                        go.transform.position = new Vector3(p.x - 1.15f, p.y, p.z - 0.55f);
                        Debug.Log($"[OvernightVisualAudit] Moved blocking plant '{go.name}' from {p} to {go.transform.position}");
                    }
                }
            }

            // 2. Soften VeronikaFaceHeroKey so backdrop wall isn't blown out
            var faceKey = GameObject.Find("VeronikaFaceHeroKey");
            if (faceKey != null)
            {
                var l = faceKey.GetComponent<Light>();
                if (l != null)
                {
                    l.intensity = 3.1f;
                    l.range = 4.2f;
                    l.spotAngle = 68f;
                }
            }

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);

            // 3. Render 5 crisp 1920x1080 verification frames
            string dir = "Screenshots/Overnight_Audit";
            Directory.CreateDirectory(dir);
            var camera = Camera.main;
            if (camera == null) camera = Object.FindFirstObjectByType<Camera>();
            var rt = RenderTexture.GetTemporary(1920, 1080, 24);
            var pixels = new Texture2D(1920, 1080, TextureFormat.RGB24, false);

            void Shot(string name, Vector3 pos, Vector3 aim, float fov)
            {
                camera.transform.SetPositionAndRotation(pos, Quaternion.LookRotation(aim - pos));
                camera.targetTexture = rt;
                camera.aspect = 16f / 9f;
                camera.fieldOfView = fov;
                Canvas.ForceUpdateCanvases();
                camera.Render();
                RenderTexture.active = rt;
                pixels.ReadPixels(new Rect(0, 0, 1920, 1080), 0, 0);
                pixels.Apply();
                File.WriteAllBytes(Path.Combine(dir, name + ".png"), pixels.EncodeToPNG());
            }

            // Shot 1: Entrance 3D sign «ЭНТРОПИК» + glass + mascots
            var sign = GameObject.Find("Entropic3DSignRoot");
            Vector3 signPos = sign != null ? sign.transform.position : new Vector3(0f, 3.2f, 5.2f);
            Shot("01_entrance_3d_sign_and_glass", signPos + new Vector3(0.4f, -0.7f, -4.6f), signPos + new Vector3(0f, -0.3f, 0f), 62f);

            // Shot 2: Lobby directory unblocked + stairs
            Shot("02_lobby_directory_unblocked", new Vector3(-5.8f, -1.9f, -4.2f), new Vector3(-8.8f, -2.0f, 0.2f), 62f);

            // Shot 3: Reception & Veronika soft light
            Shot("03_reception_veronika_light", new Vector3(-1.35f, 1.60f, 10.65f), new Vector3(0.37f, 1.73f, 14.55f), 66f);

            // Shot 4: Panoramic East/South wing fitout
            Shot("04_panoramic_wing_fitout", new Vector3(12.5f, 1.75f, 8.0f), new Vector3(18.5f, 1.15f, -6.0f), 68f);

            // Shot 5: Ceiling LEDs & mezzanine underside
            Shot("05_ceiling_leds_and_mezzanine", new Vector3(8.0f, 1.65f, 4.0f), new Vector3(13.5f, 4.8f, -2.5f), 72f);

            camera.targetTexture = null;
            RenderTexture.active = null;
            RenderTexture.ReleaseTemporary(rt);
            Object.DestroyImmediate(pixels);
            Debug.Log("[OvernightVisualAudit] PolishAndCaptureF1 complete: 5 shots saved.");
        }
    }
}
#endif
