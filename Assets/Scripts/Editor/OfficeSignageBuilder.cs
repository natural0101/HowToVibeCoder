#if UNITY_EDITOR
using System;
using HowToVibeCoder.Core;
using TMPro;
using UnityEditor;
using UnityEngine;

namespace HowToVibeCoder.Editor
{
    /// <summary>Office hardware in metres: flush plates, folded desk holders and ceiling-mounted wayfinding.</summary>
    internal static class OfficeSignageBuilder
    {
        const string Models = "Assets/Models/Floor1_AAA/Arch_Detail/";
        const float Thickness = .006f;
        private const string PlateFontPath = "Assets/Fonts/Unbounded-Plate.asset";
        private const string PlateSourcePath = "Assets/Resources/Fonts/01_Unbounded.ttf";

        internal static TMP_FontAsset LoadUnboundedPlateFont()
        {
            var fontAsset = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(PlateFontPath);
            if (fontAsset != null) return fontAsset;

            var source = AssetDatabase.LoadAssetAtPath<Font>(PlateSourcePath);
            if (source == null) throw new InvalidOperationException($"Missing office signage font: {PlateSourcePath}");

            fontAsset = TMP_FontAsset.CreateFontAsset(source);
            if (fontAsset == null) throw new InvalidOperationException($"Could not create TMP font from {PlateSourcePath}.");

            fontAsset.name = "Unbounded-Plate";
            fontAsset.atlasPopulationMode = AtlasPopulationMode.Dynamic;
            var atlas = fontAsset.atlasTexture;
            var material = fontAsset.material;
            if (atlas == null || material == null)
                throw new InvalidOperationException($"Missing TMP atlas or material for {PlateSourcePath}.");
            atlas.name = "Unbounded-Plate Atlas";
            material.name = "Unbounded-Plate Material";
            AssetDatabase.CreateAsset(fontAsset, PlateFontPath);
            AssetDatabase.AddObjectToAsset(atlas, fontAsset);
            AssetDatabase.AddObjectToAsset(material, fontAsset);
            EditorUtility.SetDirty(fontAsset);
            AssetDatabase.SaveAssets();
            return fontAsset;
        }

        internal static Transform Plate(Transform parent, string name, string caption, Vector3 face,
            Quaternion rotation, float width, float height, Color32 surface, Color32 ink)
        {
            var root = new GameObject(name).transform;
            root.SetPositionAndRotation(face, rotation);
            root.SetParent(parent, true);
            var material = Finish(surface);
            Part(root, name + "SatinPlate", Vector3.zero, Quaternion.identity,
                new Vector3(width, height, Thickness), material);
            float margin = Mathf.Min(.018f, height * .12f);
            foreach (int side in new[] { -1, 1 })
            foreach (int end in new[] { -1, 1 })
            {
                var fastener = Model("plaque_pin", root, name + "Fastener");
                fastener.localPosition = new Vector3(side * (width * .5f - margin), end * (height * .5f - margin), -.0035f);
                fastener.localRotation = Quaternion.Euler(0, 180, 0);
                fastener.localScale = Vector3.one * .35f;
                foreach (var renderer in fastener.GetComponentsInChildren<Renderer>()) renderer.sharedMaterial = material;
            }
            var text = new GameObject(name + "Inscription", typeof(RectTransform)).AddComponent<TextMeshPro>();
            text.transform.SetParent(root, false);
            text.transform.localPosition = Vector3.back * .0037f;
            text.rectTransform.sizeDelta = new Vector2(width - .06f, height - .024f);
            text.font = LoadUnboundedPlateFont();
            text.text = caption;
            text.alignment = TextAlignmentOptions.Center;
            text.characterSpacing = 1.2f;
            text.enableAutoSizing = true;
            text.fontSizeMin = .1f;
            text.fontSizeMax = 9;
            text.color = ink;
            text.ForceMeshUpdate();
            return root;
        }

        internal static Transform StandoffPlate(Transform parent,string name,string caption,Vector3 face,Quaternion rotation,float width,float height,Color32 surface,Color32 ink,float spacerDepth=.104f)
        {
            var root=Plate(parent,name,caption,face,rotation,width,height,surface,ink);
            // Four turned spacers reach the measured architectural mounting plane. Default preserves the F2 mounting depth. A full-width block
            // behind a thin sign reads as a floating brick rather than office hardware.
            foreach(int x in new[]{-1,1}) foreach(int y in new[]{-1,1})
            {
                var spacer=Model("plaque_pin",root,name+"TurnedSpacer");
                spacer.localPosition=new Vector3(x*(width*.5f-.018f),y*(height*.5f-.018f),.003f+spacerDepth*.5f);
                spacer.localScale=new Vector3(1,1,spacerDepth/.006f);
                foreach(var renderer in spacer.GetComponentsInChildren<Renderer>())
                    renderer.sharedMaterial=Finish(new Color32(132,137,139,255));
            }
            return root;
        }

        internal static Transform DeskStand(Transform parent, string name, string caption, Vector3 tablePoint,
            float yaw, float width, float height, Color32 surface, Color32 ink)
        {
            const float tilt = 15f;
            var yawRotation = Quaternion.Euler(0, yaw, 0);
            var rotation = yawRotation * Quaternion.Euler(tilt, 0, 0);
            float uprightHeight = height * Mathf.Cos(tilt * Mathf.Deg2Rad);
            var face = tablePoint + Vector3.up * (.006f + uprightHeight * .5f);
            var root = Plate(parent, name, caption, face, rotation, width, height, surface, ink);
            // Both folded leaves meet at the top. The flat base rests on the actual desk surface.
            float depth = height * Mathf.Sin(tilt * Mathf.Deg2Rad);
            var material = Finish(surface);
            var baseWorld = tablePoint + Vector3.up * .003f + yawRotation * Vector3.forward * (depth * .5f);
            Part(root, name + "DeskFoot", root.InverseTransformPoint(baseWorld),
                Quaternion.Inverse(rotation) * yawRotation * Quaternion.Euler(90, 0, 0),
                new Vector3(width + .008f, depth * 2 + .04f, .006f), material);
            var rearWorld = face + yawRotation * Vector3.forward * depth;
            Part(root, name + "FoldedRear", root.InverseTransformPoint(rearWorld),
                Quaternion.Euler(-2 * tilt, 0, 0), new Vector3(width, height, .004f), material);
            return root;
        }

        internal static Transform Suspended(Transform parent, string name, string caption, Vector3 face,
            float yaw, float width, float height, float ceilingY, Color32 surface, Color32 ink)
        {
            var root = Plate(parent, name, caption, face, Quaternion.Euler(0, yaw, 0), width, height, surface, ink);
            float length = ceilingY - face.y - height * .5f;
            if (length <= 0) throw new ArgumentOutOfRangeException(nameof(ceilingY));
            var material = Finish(surface);
            foreach (int side in new[] { -1, 1 })
            {
                Part(root, name + "Suspension", new Vector3(side * width * .36f, height * .5f + length * .5f, 0),
                    Quaternion.identity, new Vector3(.009f, length + .006f, .009f), material);
                Part(root, name + "CeilingFixing", new Vector3(side * width * .36f, height * .5f + length, 0),
                    Quaternion.Euler(90, 0, 0), new Vector3(.045f, .045f, .007f), material);
            }
            return root;
        }

        static Transform Model(string model, Transform parent, string name)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(Models + model + ".glb");
            if (!prefab) throw new InvalidOperationException("Missing machined sign hardware: " + model);
            var instance = PrefabUtility.InstantiatePrefab(prefab) as GameObject;
            if (instance == null) throw new InvalidOperationException("Could not instantiate sign hardware: " + model);
            var result = instance.transform;
            result.name = name;
            result.SetParent(parent, false);
            return result;
        }

        static void Part(Transform parent, string name, Vector3 localPosition, Quaternion rotation, Vector3 dimensions, Material material)
        {
            var part = Model("plaque_bezel", parent, name);
            part.localPosition = localPosition;
            part.localRotation = rotation;
            part.localScale = new Vector3(dimensions.x, dimensions.y / .4f, dimensions.z / .032f);
            foreach (var renderer in part.GetComponentsInChildren<Renderer>()) renderer.sharedMaterial = material;
        }

        static Material Finish(Color32 color)
        {
            const string folder = "Assets/Materials/Generated";
            string path = folder + "/OfficeSign_Enamel_" + ColorUtility.ToHtmlStringRGB(color) + ".mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material) return material;
            if (!AssetDatabase.IsValidFolder(folder)) AssetDatabase.CreateFolder("Assets/Materials", "Generated");
            material = RuntimeModelLoader.CreateUrpLitMaterial(color, .05f, .35f);
            AssetDatabase.CreateAsset(material, path);
            return material;
        }
    }
}
#endif
