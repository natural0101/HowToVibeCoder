using System.IO;
using System.Linq;
using HowToVibeCoder.Floor2;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace HowToVibeCoder.Editor
{
    public static class ArchOverhaulQA
    {
        internal static Transform RequireVisibleMesh(Transform parent, string path)
        {
            var part = parent.Find(path);
            string location = $"{parent.name}/{path}";
            if (!part || !part.gameObject.activeInHierarchy)
                throw new System.InvalidOperationException($"Missing or inactive fixture: {location}");
            if (!part.TryGetComponent<MeshRenderer>(out var renderer) || !renderer.enabled ||
                renderer.forceRenderingOff || !renderer.sharedMaterial)
                throw new System.InvalidOperationException($"Fixture has no visible renderer and material: {location}");
            var mesh = part.TryGetComponent<MeshFilter>(out var filter) ? filter.sharedMesh : null;
            if (!mesh || mesh.vertexCount == 0 || mesh.subMeshCount == 0 || mesh.GetIndexCount(0) == 0)
                throw new System.InvalidOperationException($"Fixture has no drawable mesh: {location}");
            return part;
        }

        internal static void ValidateFloor2Mirrors(Transform restroom)
        {
            // The baker formats the coordinate suffix using the editor's locale.
            var panes = restroom.Cast<Transform>()
                .Where(child => child.name.StartsWith("WC_MirrorGlass_", System.StringComparison.Ordinal)).ToArray();
            if (panes.Length != 2 || panes[0].name == panes[1].name)
                throw new System.InvalidOperationException($"Expected two distinct mirror panes under {restroom.name}, found: " +
                    string.Join(", ", panes.Select(pane => pane.name)));

            foreach (var pane in panes)
            {
                var glass = RequireVisibleMesh(restroom, pane.name);
                if (!glass.TryGetComponent<PlanarMirrorReflection>(out var reflection) ||
                    !reflection.isActiveAndEnabled || !reflection.HasTemplateMaterial)
                    throw new System.InvalidOperationException($"{restroom.name}/{pane.name} needs an active planar reflection with a template material.");
            }
        }

        public static void Rebuild()
        {
            BatchPlayModeLoop.MuteAudio();
            Floor1SceneBuilder.BuildAll(skipBake:true);
            Floor1SceneBuilder.ApplySprint2SceneUpdates();
            SceneFixesUtility.ApplyAllSceneFixes();
            Floor1SceneBuilder.RebakeLightingAndProbesForOpenScene(EditorSceneManager.GetActiveScene());
            Capture();
        }
        public static void FinishAndCapture()
        {
            BatchPlayModeLoop.MuteAudio();
            var scene=EditorSceneManager.OpenScene(Floor1SceneBuilder.ScenePath);
            Floor1SceneBuilder.FinishArchHardware();
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene))
                throw new IOException("Could not save scene before capture: " + scene.path);
            Capture();
        }
        public static void Capture()
        {
            BatchPlayModeLoop.MuteAudio();
            EditorSceneManager.OpenScene(Floor1SceneBuilder.ScenePath);
            var camera = Camera.main;
            if (!camera)
                throw new System.InvalidOperationException("Arch QA requires an active MainCamera in " + Floor1SceneBuilder.ScenePath);
            var hall = GameObject.Find("Floor1_GroundHallAndTechStairs");
            if (!hall)
                throw new System.InvalidOperationException("Arch QA could not find Floor1_GroundHallAndTechStairs in " + Floor1SceneBuilder.ScenePath);
            var lightProbes = LightmapSettings.lightProbes;
            if (!lightProbes)
                throw new System.InvalidOperationException("Arch QA requires baked light probes in " + Floor1SceneBuilder.ScenePath);
            string dir="Screenshots/Arch_Overhaul";
            Directory.CreateDirectory(dir);
            var rt=RenderTexture.GetTemporary(1920,1080,24);
            var pixels=new Texture2D(1920,1080,TextureFormat.RGB24,false);
            var files=new System.Collections.Generic.List<string>();
            var eye=camera.transform.position;
            void Shot(string name,Vector3 pos,Vector3 aim,float fov)
            {
                camera.transform.SetPositionAndRotation(pos,Quaternion.LookRotation(aim-pos));
                camera.targetTexture=rt;camera.aspect=16f/9;camera.fieldOfView=fov;
                Canvas.ForceUpdateCanvases();camera.Render();RenderTexture.active=rt;
                pixels.ReadPixels(new Rect(0,0,1920,1080),0,0);pixels.Apply();
                string path=Path.Combine(dir,name+".png");
                File.WriteAllBytes(path,pixels.EncodeToPNG());files.Add(path);
            }
            Shot("ground_hall_overhaul_01_spawn",eye,new Vector3(-5.9f,-2,.5f),camera.fieldOfView);
            Shot("ground_hall_overhaul_02_elevator_detail",new Vector3(-3.64f,-2.11f,-4.20f),new Vector3(1.10f,-2.12f,-2.23f),59);
            Shot("ground_hall_overhaul_03_stairs_signage",new Vector3(-6.12f,-2.17f,-3.58f),new Vector3(-4.93f,-1.99f,.51f),57);
            Shot("floor1_reception_signage_check",new Vector3(-1.35f,1.60f,10.65f),new Vector3(.37f,1.73f,14.55f),68);
            camera.targetTexture=null;RenderTexture.active=null;RenderTexture.ReleaseTemporary(rt);Object.DestroyImmediate(pixels);
            var renderers=Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None);
            var materials=renderers.SelectMany(r=>r.sharedMaterials).Where(m=>m).Distinct().ToArray();
            var lights=Object.FindObjectsByType<Light>(FindObjectsSortMode.None);
            var parts=hall.GetComponentsInChildren<Transform>();
            var bad=materials.Where(m=>!m.shader || !m.shader.isSupported || m.shader.name.Contains("InternalError")).ToArray();
            if(bad.Length>0) throw new System.InvalidOperationException("Unsupported scene materials: "+string.Join(", ",bad.Select(m=>m.name)));
            foreach(var label in Object.FindObjectsByType<TMPro.TextMeshPro>(FindObjectsSortMode.None))
            {
                label.ForceMeshUpdate();
                if(label.isTextOverflowing) throw new System.InvalidOperationException("World label overflows: "+label.name);
            }
            File.WriteAllLines(Path.Combine(dir,"report.md"),new[]{
                "# Первый этаж. Архитектурное обновление","",
                "### Архитектура","",
                "Сняты три старых щита. На лестнице установлены указатель «↑ 01 / ЛЕСТНИЦА» и наддверная табличка. Над лифтом работает красное точечное табло ERR. На боковом простенке закреплены табличка «РЕМОНТ» и стальная панель с двумя кнопками, считывателем и аварийным крестом. Перед дверями сохранены складной знак, стойки, конусы и инструментальный ящик.",
                "На входе добавлены рифлёная ореховая облицовка, бронзовые углы, рельеф башни, диван, фикус, урна и стойка считывателя. У ступеней установлены подсветка, красный пожарный шкаф, ручной извещатель и подвесной выход. На полу разделители, тактильные полосы и сервисный коврик. На потолке рейки, линейные диффузоры, спринклеры, датчик дыма, световой карниз, кабельный лоток и трубы.",
                string.Join(", ",parts.GroupBy(t=>t.name).Where(g=>new[]{"WalnutAcousticBlade","RecessedDownlight","HVACSlot","SprinklerStem","StairFlute","StoneDivider","TrayRung","StepMarker","TowerRelief","TactileFloorBar"}.Contains(g.Key)).OrderBy(g=>g.Key).Select(g=>g.Key+" × "+g.Count()))+".","",
                "### Навигация и рабочие места","",
                "Таблички на дверях, в офисных крыльях, у северного шлюза и на ресепшене собраны на объёмных основаниях с фаской и четырьмя креплениями. Надписи набраны Onest в TextMeshPro. На каждой подписанной створке северного шлюза оставлена одна лицевая надпись.",
                "У Вероники размещены телефон, именная табличка, лампа, чашка, журнал и папки. На восьми рабочих столах размещены чашки, блокноты и стикеры, внизу — сетевые колодки. Три стола получили лампы. На текстуре ствольной коробки Uzi медианный цвет #2B3038, metallic 0.78, smoothness 0.55. В финальном акте заголовок сдвинут на 16 px вправо, подпись на 12 px вверх и влево.","",
                "### Проверка сцены","",
                "Активные источники света — "+lights.Length+". "+string.Join(", ",lights.GroupBy(l=>l.type).OrderBy(g=>g.Key).Select(g=>g.Key+" "+g.Count()))+".",
                "Запечено атласов — "+LightmapSettings.lightmaps.Length+", световых проб — "+lightProbes.count+".",
                "Материалов на активных рендерах — "+materials.Length+", уникальных шейдеров — "+materials.Select(m=>m.shader).Distinct().Count()+". Ошибочных или неподдерживаемых шейдеров — "+bad.Length+". Переполнений у проверенных надписей TextMeshPro — 0.","",
                string.Join("\n",materials.GroupBy(m=>m.shader.name).OrderBy(g=>g.Key).Select(g=>"- "+g.Key+" — "+g.Count()+" мат.")),"",
                "### Кадры 1920 × 1080","",
                string.Join("\n",files.Select(f=>"- ["+Path.GetFileName(f)+"]("+Path.GetFileName(f)+")"))});

        }
    }
}
