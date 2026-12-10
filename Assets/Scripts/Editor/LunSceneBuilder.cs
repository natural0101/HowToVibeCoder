#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using HowToVibeCoder.Narrative;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace HowToVibeCoder.Editor
{
    public static class LunSceneBuilder
    {
        public const string PortraitPath="Assets/Textures/Narrative/lun-portrait.png";
        public static void BuildReserveTerminal(Transform parent)
        {
            const string terminalName = "F2_LunTerminal";
            var siblings = parent ? parent.Cast<Transform>() : SceneManager.GetActiveScene().GetRootGameObjects().Select(root => root.transform);
            var existing = siblings.Where(child => child.name == terminalName && child.GetComponent<LunReserveTerminal>()).ToArray();
            GameObject terminal;
            if (existing.Length == 0)
            {
                var prefab=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Models/Floor2_CAD/f2_laptop.glb");
                if (!prefab) { Debug.LogWarning("[Lun] Optional terminal CAD missing; finale remains available."); return; }
                terminal=(GameObject)PrefabUtility.InstantiatePrefab(prefab,parent);
                terminal.name=terminalName;
                foreach(var c in terminal.GetComponentsInChildren<Collider>(true)) c.enabled=false;
                var interaction=terminal.AddComponent<BoxCollider>();
                interaction.isTrigger=true;interaction.center=new Vector3(0,.14f,-.015f);
                interaction.size=new Vector3(.38f,.30f,.29f);
                terminal.AddComponent<LunReserveTerminal>();
            }
            else terminal = existing[0].gameObject;

            // Separate left section of the real reception countertop (top=1.09m).
            // Does not reuse the interview laptop or its station.
            terminal.transform.SetPositionAndRotation(new Vector3(-13.25f,1.095f,9.82f),Quaternion.Euler(0,180,0));
            ApplyPortrait(terminal);
            for (int i = 1; i < existing.Length; i++)
                UnityEngine.Object.DestroyImmediate(existing[i].gameObject);
        }
        public static void ApplyPortrait(GameObject terminal)
        {
            // Preserve source aspect before fitting it to the physical terminal screen.
            var importer=AssetImporter.GetAtPath(PortraitPath) as TextureImporter;
            if(importer && importer.npotScale!=TextureImporterNPOTScale.None)
            {
                importer.npotScale=TextureImporterNPOTScale.None;
                importer.SaveAndReimport();
            }
            var portrait=AssetDatabase.LoadAssetAtPath<Texture2D>(PortraitPath);
            if (!portrait) { Debug.LogWarning("[Lun] Portrait pending: "+PortraitPath); return; }
            const string folder="Assets/Materials/Narrative";
            if (!AssetDatabase.IsValidFolder(folder)) AssetDatabase.CreateFolder("Assets/Materials","Narrative");
            const string path=folder+"/LunTerminalScreen.mat";
            var material=AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!material || !material.shader || !material.shader.isSupported || !material.HasProperty("_BaseMap"))
            {
                var shader=Shader.Find("Universal Render Pipeline/Unlit");
                if (!shader || !shader.isSupported) shader = Shader.Find("Universal Render Pipeline/Lit");
                if (!shader || !shader.isSupported) throw new InvalidOperationException("Lun screen: no supported URP portrait shader.");
                if (material) material.shader = shader;
                else
                {
                    if (File.Exists(path)) throw new IOException("Could not load Lun screen material: " + path);
                    material=new Material(shader){name="Lun terminal portrait"};AssetDatabase.CreateAsset(material,path);
                }
            }
            material.SetTexture("_BaseMap",portrait);material.SetColor("_BaseColor",Color.white);
            // Actual CAD screen is .303m x .203m (bevel included), UV0 covers [0,1].
            // Center crop the wider image, preserving the dragon's proportions on the physical display.
            const float screenAspect=.303f/.203f;
            float sourceAspect=(float)portrait.width/portrait.height;
            var scale=sourceAspect>screenAspect?new Vector2(screenAspect/sourceAspect,1):new Vector2(1,sourceAspect/screenAspect);
            material.SetTextureScale("_BaseMap",scale);
            material.SetTextureOffset("_BaseMap",(Vector2.one-scale)*.5f);
            const string displayName = "Remote laptop embedded display";
            bool foundDisplay = false;
            foreach(var renderer in terminal.GetComponentsInChildren<Renderer>(true))
            {
                var materials = renderer.sharedMaterials;
                var source = PrefabUtility.GetCorrespondingObjectFromSource(renderer);
                var original = source ? source.sharedMaterials : null;
                if (original != null && materials.Length < original.Length) Array.Resize(ref materials, original.Length);
                bool changed = false;
                for (int i = 0; i < materials.Length; i++)
                {
                    var slot = materials[i];
                    if (!slot && original != null && i < original.Length) slot = original[i];
                    if (slot == material || (slot && slot.name == displayName))
                    {
                        foundDisplay = true;
                        slot = material;
                    }
                    if (materials[i] == slot) continue;
                    materials[i] = slot;
                    changed = true;
                }
                if (!changed) continue;
                renderer.sharedMaterials = materials;
                PrefabUtility.RecordPrefabInstancePropertyModifications(renderer);
            }
            if (!foundDisplay) throw new InvalidOperationException("Lun CAD embedded display material missing");
            EditorUtility.SetDirty(material);
        }
        public static LunEmergencyExitPresentation AttachExit(GameObject portal, GameObject cabin)
        {
            if (!portal) throw new ArgumentNullException(nameof(portal));
            if (!cabin) throw new ArgumentNullException(nameof(cabin));

            var stops = cabin.GetComponentsInChildren<BoxCollider>(true)
                .Where(c => c.name == "ClosedLandingDoorCollider").ToArray();
            if (stops.Length != 2 || stops.Any(c => !c.enabled || c.isTrigger || c.transform.parent?.parent != cabin.transform))
                throw new InvalidOperationException("Lun exit requires one solid landing collider under each cabin leaf.");

            const float tolerance = 0.005f;
            if (stops.Any(c => Vector3.Distance(c.transform.TransformPoint(c.center), c.transform.parent.position) > tolerance))
                throw new InvalidOperationException("Landing colliders must be centred on their moving leaves.");

            var leaves = stops.Select(c => c.transform.parent).OrderBy(t => t.localPosition.x).ToArray();
            // The cabin faces the facade. Its local left closes on the facade's positive X side.
            var offset = new Vector3(UpperLiftCabinBuilder.LandingLeafHalfSpacing,
                UpperLiftCabinBuilder.LandingLeafHeight, UpperLiftCabinBuilder.LandingLeafOffset);
            if (Vector3.Distance(portal.transform.InverseTransformPoint(leaves[0].position), offset) > tolerance ||
                Vector3.Distance(portal.transform.InverseTransformPoint(leaves[1].position), new Vector3(-offset.x, offset.y, offset.z)) > tolerance)
                throw new InvalidOperationException($"Landing leaves are not aligned with exit facade '{portal.name}'.");

            var presenter = portal.GetComponent<LunEmergencyExitPresentation>();
            if (!presenter) presenter = portal.AddComponent<LunEmergencyExitPresentation>();
            presenter.Portal = portal.transform;
            presenter.LeftLeaf = leaves[0];
            presenter.RightLeaf = leaves[1];
            presenter.LeftClosed = leaves[0].localPosition;
            presenter.RightClosed = leaves[1].localPosition;
            return presenter;
        }
    }
}
#endif
