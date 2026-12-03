#if UNITY_EDITOR
using System;
using System.Reflection;
using HowToVibeCoder.Core;
using HowToVibeCoder.Player;
using UnityEditor;
using UnityEngine;

namespace HowToVibeCoder.Editor
{
    /// <summary>Explicit root-owned preview refresh. Does not open or save scenes.</summary>
    public static class HeroModularPreviewRebinder
    {
        [MenuItem("Tools/HowToVibeCoder/QA/Rebind loaded wardrobe hero")]
        public static void RebindLoadedWardrobe()
        {
            const string assetPath = "Assets/Models/Hero/Hero90s_Unity.glb";
            AssetDatabase.ImportAsset(assetPath, ImportAssetOptions.ForceUpdate);
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(assetPath);
            if (prefab == null) throw new InvalidOperationException("Hero model has not imported.");
            int refreshed = 0;
            foreach (var stage in Resources.FindObjectsOfTypeAll<CharacterWardrobeStage>())
            {
                if (!stage.gameObject.scene.IsValid() || !stage.gameObject.scene.isLoaded) continue;
                if (stage.TurntableRoot == null) stage.BuildStageIfNeeded();
                if (stage.TurntableRoot == null) throw new InvalidOperationException("Wardrobe turntable missing.");
                var replacement = (GameObject)PrefabUtility.InstantiatePrefab(prefab, stage.TurntableRoot);
                replacement.name = "Hero90s_Unity";
                replacement.transform.localPosition = Vector3.zero;
                replacement.transform.localRotation = Quaternion.identity;
                replacement.transform.localScale = Vector3.one;
                if (replacement.GetComponentsInChildren<SkinnedMeshRenderer>(true).Length != 10)
                {
                    UnityEngine.Object.DestroyImmediate(replacement);
                    throw new InvalidOperationException("Expected ten modular hero skins.");
                }
                if (!Application.isPlaying) Undo.RegisterCreatedObjectUndo(replacement, "Rebind modular hero");
                var previous = stage.HeroModelInstance;
                if (!Application.isPlaying) Undo.RecordObject(stage, "Rebind wardrobe references");
                stage.HeroModelInstance = replacement;
                stage.SocketHat = null;
                stage.SocketEyewear = null;
                foreach (string fieldName in new[] { "_activeHatInstance", "_activeEyewearInstance", "_mountedHatName", "_mountedEyewearName" })
                {
                    var field = typeof(CharacterWardrobeStage).GetField(fieldName, BindingFlags.Instance | BindingFlags.NonPublic);
                    if (field == null) throw new MissingFieldException(typeof(CharacterWardrobeStage).FullName, fieldName);
                    field.SetValue(stage, null);
                }
                stage.BuildStageIfNeeded();
                stage.RefreshHeroAppearance(GameAppearance.Current);
                if (previous != null)
                {
                    previous.SetActive(false);
                    if (Application.isPlaying) UnityEngine.Object.Destroy(previous);
                    else Undo.DestroyObjectImmediate(previous);
                }
                refreshed++;
            }
            if (refreshed == 0) throw new InvalidOperationException("No loaded wardrobe stage to refresh.");
            Debug.Log("MODULAR_WARDROBE_REBOUND " + refreshed + "; scene not saved by this operation.");
        }
    }
}
#endif
