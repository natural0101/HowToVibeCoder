from pathlib import Path
import shutil

project=Path(r'C:\Users\se-20\.gemini\antigravity\scratch\HowToVibeCoder_Unity')
backup=Path(__file__).parent/'backups/build_and_shadow'
files=['Assets/Scripts/Editor/Floor1SceneBuilder.cs','Assets/Scripts/Editor/Floor1SceneBuilder.Parity.cs','Assets/Scripts/Editor/SceneShadowBudget.cs','Assets/Scenes/Floor1_Entropic.unity']
for rel in files:
    dest=backup/rel
    assert not dest.exists(), 'Do not replace an original backup'
    dest.parent.mkdir(parents=True,exist_ok=True)
    shutil.copy2(project/rel,dest)

p=project/files[1]
s=p.read_text(encoding='utf-8-sig')
start=s.index('            var propsRoot = GameObject.Find("Floor1_Props_And_Stations");',s.index('public static void ApplySprint2SceneUpdates()'))
end=s.index('\n        internal static void BuildGroundHallAndTechStairs',start)
block=s[start:end]
save='''            UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(scene);
            if (!UnityEditor.SceneManagement.EditorSceneManager.SaveScene(scene, ScenePath))
                throw new System.IO.IOException("Failed to save " + ScenePath);
            AssetDatabase.SaveAssets();
'''
assert block.count(save)==1
core=block.replace(save,'            SceneShadowBudget.Apply(1);\n')
replacement='''            ApplySprint2Layout(scene);
'''+save+'''        }

        // Both a complete build and an in-place refresh must include the same entrance geometry.
        private static void ApplySprint2Layout(UnityEngine.SceneManagement.Scene scene)
        {
'''+core
s=s[:start]+replacement+s[end:]
p.write_text(s,encoding='utf-8')

p=project/files[0]
s=p.read_text(encoding='utf-8-sig')
old='''            // 9. Reflection Probes & Light Probe Group
            BuildProbes(archRoot.transform, layout);'''
new='''            ApplySprint2Layout(scene);

            // 9. Reflection Probes & Light Probe Group
            BuildProbes(archRoot.transform, layout);'''
assert s.count(old)==1
p.write_text(s.replace(old,new),encoding='utf-8')

p=project/files[2]
s=p.read_text(encoding='utf-8-sig')
old='                light.shadowCustomResolution=512;'
new='''                // URP custom tiers read Light.shadowResolution as a raw pixel count.
                // shadowCustomResolution belongs to the built-in renderer and is ignored here.
                light.shadowResolution=(UnityEngine.Rendering.LightShadowResolution)512;'''
assert s.count(old)==1
p.write_text(s.replace(old,new),encoding='utf-8')
print('Backed up and repaired common F1 layout path and URP custom shadow resolution.')
