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

            // 1. Shift LobbyFloorDirectory_2026 cleanly away from stair wall & move blocking plant
            var dirStand = GameObject.Find("LobbyFloorDirectory_2026");
            if (dirStand != null)
            {
                // Shift slightly left (-X) so stair wall doesn't clip right edge of sign
                dirStand.transform.position = new Vector3(-8.45f, dirStand.transform.position.y, dirStand.transform.position.z);
                dirStand.transform.localScale = new Vector3(0.86f, 0.86f, 1f);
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
                    if (go.transform.parent != null && (go.transform.parent.name.ToLowerInvariant().Contains("plant") || go.transform.parent.name.ToLowerInvariant().Contains("ficus")))
                        continue;
                    Vector3 p = go.transform.position;
                    if (Mathf.Abs(p.y - dirPos.y) < 2.2f && Vector2.Distance(new Vector2(p.x, p.z), new Vector2(dirPos.x, dirPos.z)) < 3.0f)
                    {
                        go.transform.position = new Vector3(dirPos.x - 2.15f, p.y, p.z);
                        Debug.Log($"[OvernightVisualAudit] Moved blocking plant '{go.name}' to {go.transform.position}");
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

        public static void ApplySkylineAndCapture()
        {
            AssetDatabase.ImportAsset("Assets/Materials/Generated/SkylineWindows.png", ImportAssetOptions.ForceUpdate);
            AssetDatabase.ImportAsset("Assets/Models/Hero/Hero90s_Unity.glb", ImportAssetOptions.ForceUpdate);
            Floor1VisualFixPatcher.ApplyAll();

            var scene = EditorSceneManager.OpenScene("Assets/Scenes/Floor1_Entropic.unity", OpenSceneMode.Single);
            // Keep LobbyFloorDirectory_2026 clean offset
            var dirStand = GameObject.Find("LobbyFloorDirectory_2026");
            if (dirStand != null)
            {
                dirStand.transform.position = new Vector3(-8.45f, dirStand.transform.position.y, dirStand.transform.position.z);
                dirStand.transform.localScale = new Vector3(0.86f, 0.86f, 1f);
            }
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);

            // Spawn temporary CitySkylineLife preview so screenshots show runtime media facades, aerial craft & lobby traffic
            var tempGo = new GameObject("_TempSkylinePreview");
            var life = tempGo.AddComponent<HowToVibeCoder.Core.CitySkylineLife>();
            life.BuildCityLifeIfNeeded();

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
                camera.farClipPlane = 1150f;
                Canvas.ForceUpdateCanvases();
                camera.Render();
                RenderTexture.active = rt;
                pixels.ReadPixels(new Rect(0, 0, 1920, 1080), 0, 0);
                pixels.Apply();
                File.WriteAllBytes(Path.Combine(dir, name + ".png"), pixels.EncodeToPNG());
            }

            // 1. Lobby entrance glass looking out at rich living night street (portico, trees, bus stop, traffic light, storefronts, cars)
            Shot("skyline_lobby_glass", new Vector3(-5.8f, -1.9f, -4.2f), new Vector3(-18.0f, -2.1f, -0.5f), 64f);
            // 2. Reception & Veronika with calm balanced lighting (zero yellow glare!)
            Shot("reception_veronika_calm", new Vector3(-1.35f, 1.60f, 10.65f), new Vector3(0.37f, 1.73f, 14.55f), 66f);
            // 3. Panoramic wing looking directly out at crisp 2K skyscrapers + calm office lighting
            Shot("skyline_panoramic_view", new Vector3(11.5f, 1.80f, 6.5f), new Vector3(36.0f, 4.5f, -22.0f), 62f);

            camera.targetTexture = null;
            RenderTexture.active = null;
            RenderTexture.ReleaseTemporary(rt);
            Object.DestroyImmediate(pixels);
            Object.DestroyImmediate(tempGo);
            Debug.Log("[OvernightVisualAudit] ApplySkylineAndCapture complete: 3 shots saved.");
        }

        public static void CaptureUpperFloors()
        {
            string dir = "Screenshots/Overnight_Audit";
            Directory.CreateDirectory(dir);
            var scenes = new[]
            {
                ("F2_HR", "Assets/Scenes/Floor2_HR.unity"),
                ("F3_Fintech", "Assets/Scenes/Floor3_Fintech.unity"),
                ("F4_Security", "Assets/Scenes/Floor4_Security.unity")
            };

            foreach (var (tag, path) in scenes)
            {
                if (!File.Exists(path)) { Debug.LogWarning($"[OvernightVisualAudit] Missing scene {path}"); continue; }
                EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
                var camera = Camera.main ?? Object.FindFirstObjectByType<Camera>();
                if (camera == null) continue;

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

                Vector3 spawnPos = camera.transform.position;
                Vector3 spawnFwd = camera.transform.forward;
                Shot($"{tag}_01_spawn", spawnPos, spawnPos + spawnFwd * 10f, 66f);
                Shot($"{tag}_02_overview", new Vector3(0f, 3.2f, -10f), new Vector3(0f, 1.2f, 8f), 72f);

                camera.targetTexture = null;
                RenderTexture.active = null;
                RenderTexture.ReleaseTemporary(rt);
                Object.DestroyImmediate(pixels);

                int lightCount = Object.FindObjectsByType<Light>(FindObjectsSortMode.None).Length;
                Debug.Log($"[OvernightVisualAudit] Captured {tag}: lights={lightCount}");
            }
        }

        public static void PolishUpperFloorsLighting()
        {
            var configs = new[]
            {
                ("F2_HR", "Assets/Scenes/Floor2_HR.unity", new Color(0.56f, 0.54f, 0.50f), new Color(1.00f, 0.94f, 0.85f), 2.4f, 1.35f),
                ("F3_Fintech", "Assets/Scenes/Floor3_Fintech.unity", new Color(0.42f, 0.50f, 0.56f), new Color(0.84f, 0.96f, 1.00f), 3.1f, 1.55f),
                ("F4_Security", "Assets/Scenes/Floor4_Security.unity", new Color(0.40f, 0.48f, 0.56f), new Color(0.86f, 0.93f, 1.00f), 2.9f, 1.50f)
            };

            foreach (var (tag, path, amb, fillColor, fillIntensity, boostMul) in configs)
            {
                if (!File.Exists(path)) continue;
                var scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);

                RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
                RenderSettings.ambientLight = amb;
                RenderSettings.ambientIntensity = 1.25f;

                var oldRig = GameObject.Find($"{tag}_OvernightLightRig");
                if (oldRig != null) Object.DestroyImmediate(oldRig);

                // Gently boost existing lights (capped to avoid blowout)
                foreach (var l in Object.FindObjectsByType<Light>(FindObjectsSortMode.None))
                {
                    if (l == null || l.type == LightType.Directional) continue;
                    l.intensity = Mathf.Min(l.intensity * boostMul, 7.5f);
                }

                // Add balanced architectural ceiling fill grid
                var rig = new GameObject($"{tag}_OvernightLightRig").transform;
                Vector3[] pts =
                {
                    new Vector3(0f, 3.6f, -12f),
                    new Vector3(0f, 3.6f, -2f),
                    new Vector3(0f, 3.6f, 8f),
                    new Vector3(-11f, 3.6f, 0f),
                    new Vector3(11f, 3.6f, 0f),
                    new Vector3(-11f, 3.6f, 10f),
                    new Vector3(11f, 3.6f, 10f)
                };
                for (int i = 0; i < pts.Length; i++)
                {
                    var go = new GameObject($"Fill_{i}");
                    go.transform.SetParent(rig, false);
                    go.transform.position = pts[i];
                    var lt = go.AddComponent<Light>();
                    lt.type = LightType.Point;
                    lt.color = fillColor;
                    lt.intensity = fillIntensity;
                    lt.range = 16f;
                    lt.shadows = LightShadows.None;
                }

                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene);
                Debug.Log($"[OvernightVisualAudit] Polished lighting for {tag}");
            }

            CaptureUpperFloors();
        }
    }
}
#endif
