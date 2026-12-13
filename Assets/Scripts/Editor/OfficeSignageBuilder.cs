#if UNITY_EDITOR
using System;
using HowToVibeCoder.Core;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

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
            Quaternion rotation, float width, float height, Color32 surface, Color32 ink, float spacerDepth = 0f)
        {
            var root = new GameObject(name).transform;
            root.SetPositionAndRotation(face, rotation);
            root.SetParent(parent, true);
            var material = Finish(surface);
            Part(root, name + "SatinPlate", Vector3.zero, Quaternion.identity,
                new Vector3(width, height, Thickness), material);
            var brass = spacerDepth > 0f ? MountFinish("PBR_2026/PBR_SatinBrass") : null;
            var steel = spacerDepth > 0f ? MountFinish("Generated/brushed_steel") : null;
            float margin = Mathf.Min(.018f, height * .12f);
            foreach (int side in new[] { -1, 1 })
            foreach (int end in new[] { -1, 1 })
            {
                var fastener = Model("plaque_pin", root, name + "Fastener");
                var axis = new Vector3(side * (width * .5f - margin), end * (height * .5f - margin), 0);
                fastener.localPosition = axis + Vector3.back * .0035f;
                fastener.localRotation = Quaternion.Euler(0, 180, 0);
                if (spacerDepth > 0f)
                {
                    // The pin keeps its stainless head and dark slot. Its face sits proud of the brass seat.
                    fastener.localScale = Vector3.one * .85f;
                    MountCylinder(root, name + "BrassSeat", axis, -Thickness * .5f - .0015f, -Thickness * .5f, .018f, brass);
                    MountCylinder(root, name + "TurnedSpacer", axis, Thickness * .5f, Thickness * .5f + spacerDepth, .016f, steel);
                }
                else
                {
                    fastener.localScale = Vector3.one * .35f;
                    foreach (var renderer in fastener.GetComponentsInChildren<Renderer>()) renderer.sharedMaterial = material;
                }
            }
            Inscription(root, name, caption, width, height, Vector3.back * .0037f, Quaternion.identity, ink);
            return root;
        }

        static void Inscription(Transform root, string name, string caption, float width, float height,
            Vector3 position, Quaternion rotation, Color32 ink)
        {
            var text = new GameObject(name + "Inscription", typeof(RectTransform)).AddComponent<TextMeshPro>();
            text.transform.SetParent(root, false);
            text.transform.SetLocalPositionAndRotation(position, rotation);
            text.rectTransform.sizeDelta = new Vector2(width - .06f, height - .024f);
            text.font = LoadUnboundedPlateFont();
            text.text = caption;
            text.alignment = TextAlignmentOptions.MidlineGeoAligned;
            text.textWrappingMode = TextWrappingModes.NoWrap;
            text.characterSpacing = 1.2f;
            text.enableAutoSizing = true;
            text.fontSizeMin = .1f;
            text.fontSizeMax = 9;
            text.color = ink;
            text.ForceMeshUpdate();
        }

        internal static Transform StandoffPlate(Transform parent, string name, string caption, Vector3 face,
            Quaternion rotation, float width, float height, Color32 surface, Color32 ink, float spacerDepth = .104f)
        {
            if (spacerDepth <= 0f) throw new ArgumentOutOfRangeException(nameof(spacerDepth));
            return Plate(parent, name, caption, face, rotation, width, height, surface, ink, spacerDepth);
        }

        internal static void FinishFloor1WallPlaques(Scene scene)
        {
            foreach (var root in scene.GetRootGameObjects())
            {
                if (root.name != "Floor1_Architecture" && root.name != "Floor1_Props_And_Stations" &&
                    root.name != "HR_Veronika_SanctuaryArchitecture") continue;
                foreach (var inscription in root.GetComponentsInChildren<TextMeshPro>(true))
                {
                    var sign = inscription.transform.parent;
                    if (!sign || inscription.name != sign.name + "Inscription" ||
                        sign.name == "HRNameplate" || sign.name == "ExitBlade") continue;
                    var plate = sign.Find(sign.name + "SatinPlate");
                    if (!plate) continue;

                    // The bezel is 32 mm deep before scaling. Straddle its front face with
                    // the existing slotted pin: 18 mm across, just 1.8 mm proud of the enamel.
                    float faceZ = plate.localPosition.z - .016f * plate.localScale.z;
                    // The stair landing's sign is narrowed in X, but its hardware is round.
                    var signScale = sign.lossyScale;
                    var pinScale = new Vector3(1.125f / signScale.x, 1.125f / signScale.y, .60f / signScale.z);
                    foreach (Transform pin in sign)
                    {
                        if (pin.name != sign.name + "Fastener") continue;
                        var center = pin.localPosition;
                        var rotation = Quaternion.Euler(0f, 180f, 0f);
                        if (Mathf.Approximately(center.z, faceZ) && pin.localRotation == rotation && pin.localScale == pinScale) continue;
                        center.z = faceZ;
                        pin.SetLocalPositionAndRotation(center, rotation);
                        pin.localScale = pinScale;
                        PrefabUtility.RecordPrefabInstancePropertyModifications(pin);
                    }
                }
            }
        }

        static Material MountFinish(string relativePath)
        {
            string path = "Assets/Materials/" + relativePath + ".mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!material) throw new InvalidOperationException("Missing sign mount finish: " + path);
            return material;
        }

        static void MountCylinder(Transform parent, string name, Vector3 axis, float startZ, float endZ,
            float diameter, Material finish)
        {
            var part = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            UnityEngine.Object.DestroyImmediate(part.GetComponent<Collider>());
            part.name = name;
            part.transform.SetParent(parent, false);
            part.transform.localPosition = axis + Vector3.forward * ((startZ + endZ) * .5f);
            part.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            // Unity's unit cylinder is one metre across and two metres high along Y.
            part.transform.localScale = new Vector3(diameter, (endZ - startZ) * .5f, diameter);
            part.GetComponent<Renderer>().sharedMaterial = finish;
        }

        internal static Transform DeskStand(Transform parent, string name, string caption, Vector3 tablePoint,
            float yaw, float width, float height, Color32 surface, Color32 ink,
            bool doubleSided = false, float tilt = 15f, float footOverhang = .02f)
        {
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
                new Vector3(width + .008f, depth * 2 + 2 * footOverhang, .006f), material);
            const float rearThickness = .004f;
            var rear = root.InverseTransformPoint(face + yawRotation * Vector3.forward * depth);
            var fold = Quaternion.Euler(-2 * tilt, 0, 0);
            Part(root, name + "FoldedRear", rear, fold, new Vector3(width, height, rearThickness), material);
            if (doubleSided)
            {
                // Keep lettering under the unscaled root, not the nonuniformly scaled metal leaf.
                var inkPosition = rear + fold * Vector3.forward * (rearThickness * .5f + .0007f);
                Inscription(root, name + "Rear", caption, width, height, inkPosition,
                    fold * Quaternion.Euler(0, 180, 0), ink);
            }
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
