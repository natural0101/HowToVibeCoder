from pathlib import Path
import json,hashlib,shutil,datetime
B=Path(__file__).parent;R=Path('C:/Users/se-20/.gemini/antigravity/scratch/HowToVibeCoder_Unity')
old=B/'lift_visual_f2_125705';new=B/'lift_panel_visual_f2_125705_v2';new.mkdir(exist_ok=False)
def sha(p):return hashlib.sha256(p.read_bytes()).hexdigest()
assert sha(R/'Assets/Scripts/Runtime/Core/CampaignLiftTransition.cs')=='db9b05612313b8bc627507c879a00d36e9c5cb78ee1b2c77201c0faf7e4eca2c'
assert sha(old/'BoundedCampaignInputDriver.cs')=='3c73cbfdc9115121404e28ce44429de3c9e9bafd5310b8d66f4f748dc0b19e4e'
reader=r'''// Native lift panel v2 readback. Read only; all geometry must already exist in the actual ride.
var root = UnityEngine.GameObject.Find("CampaignLiftTransition");
if (!root) throw new System.InvalidOperationException("No native CampaignLiftTransition is active; do not construct a fixture");
var label = root.GetComponentsInChildren<TMPro.TextMeshPro>(true).Single(t => t.name == "CabinFloorIndicator");
var camera = root.GetComponentsInChildren<UnityEngine.Camera>(true).Single(t => t.name == "LiftPassengerCamera");
var panel = root.GetComponentsInChildren<UnityEngine.Transform>(true).Single(t => t.name == "CabinFloorDisplay");
var face = root.GetComponentsInChildren<UnityEngine.Transform>(true).Single(t => t.name == "CabinFloorDisplayFace");
var controls = root.transform.Find("prop_elevator_cabin_panel");
var facade = root.transform.Find("elevator_lobby_facade");
if (!controls || !facade) throw new System.InvalidOperationException("Native authored lift fixtures absent");
var frameMesh = panel.GetComponent<UnityEngine.MeshFilter>().sharedMesh;
var faceMesh = face.GetComponent<UnityEngine.MeshFilter>().sharedMesh;
var frameRenderer = panel.GetComponent<UnityEngine.MeshRenderer>();
var faceRenderer = face.GetComponent<UnityEngine.MeshRenderer>();
var sourceFace = facade.GetComponentsInChildren<UnityEngine.MeshFilter>(true).Single(f => f.name.EndsWith("_marquee", System.StringComparison.Ordinal)).sharedMesh;
var controlMaterials = controls.GetComponentsInChildren<UnityEngine.Renderer>(true).SelectMany(r => r.sharedMaterials).Where(m => m).Distinct().ToArray();
UnityEngine.Material Finish(string name) => controlMaterials.Single(m => m.name.StartsWith(name, System.StringComparison.Ordinal));
float[] V(UnityEngine.Vector3 v) => new[] { v.x, v.y, v.z };
float[] Q(UnityEngine.Quaternion q) => new[] { q.x, q.y, q.z, q.w };
bool Near(UnityEngine.Vector3 a, UnityEngine.Vector3 b) => UnityEngine.Vector3.Distance(a,b)<.00015f;
void Require(bool condition, string message) { if (!condition) throw new System.InvalidOperationException("Native panel contract: "+message); }
Require(panel.parent == root.transform && face.parent == panel && label.transform.parent == root.transform, "fixture hierarchy");
Require(Near(panel.localPosition,new UnityEngine.Vector3(0,2.66f,-4.408f)) && Near(panel.localScale,UnityEngine.Vector3.one) && UnityEngine.Quaternion.Angle(panel.localRotation,UnityEngine.Quaternion.identity)<.001f, "panel mounting transform");
Require(Near(label.transform.localPosition,new UnityEngine.Vector3(0,2.66f,-4.374f)) && UnityEngine.Quaternion.Angle(label.transform.localRotation,UnityEngine.Quaternion.Euler(0,180,0))<.001f, "label transform");
Require(frameMesh && frameMesh.subMeshCount==2 && Near(frameMesh.bounds.size,new UnityEngine.Vector3(.72f,.20f,.032f)) && Near(frameMesh.bounds.center,new UnityEngine.Vector3(0,0,.016f)), "enclosure dimensions");
Require(frameMesh.GetIndexCount(0)+frameMesh.GetIndexCount(1)==144, "enclosure triangle count");
Require(faceMesh == sourceFace && UnityEngine.Quaternion.Angle(face.localRotation,UnityEngine.Quaternion.identity)<.001f, "authored face mesh identity/orientation");
var faceCenter = root.transform.InverseTransformPoint(face.TransformPoint(faceMesh.bounds.center));
var faceSize = UnityEngine.Vector3.Scale(faceMesh.bounds.size,face.localScale);
Require(Near(faceCenter,new UnityEngine.Vector3(0,2.66f,-4.378f)) && Near(faceSize,new UnityEngine.Vector3(.696f,.176f,0)), "recessed display face bounds");
Require(frameRenderer.enabled && faceRenderer.enabled && frameRenderer.sharedMaterials.Length==2 && frameRenderer.sharedMaterials[0]==Finish("mat_cabin_steel") && frameRenderer.sharedMaterials[1]==Finish("mat_cabin_brass") && faceRenderer.sharedMaterial==Finish("mat_cabin_dark"), "existing CAD material identity");
Require(root.GetComponentsInChildren<UnityEngine.Collider>(true).All(c=>!c.enabled), "cabinet collider remains disabled");
var font = label.font;
Require(font && font.name=="Lift Onest Bold" && font.faceInfo.familyName=="Onest" && UnityEngine.Mathf.Abs(font.faceInfo.scale-1)<.0001f, "explicit Onest font asset");
Require(font.atlasPopulationMode==TMPro.AtlasPopulationMode.Static && !font.isMultiAtlasTexturesEnabled && font.atlasTextures.Length==1 && font.atlasTextures[0].width==512 && font.atlasTextures[0].height==512, "single frozen 512 atlas");
Require(UnityEngine.Mathf.Abs(label.fontSize-1.4f)<.0001f && !label.isOrthographic && !label.enableAutoSizing && label.alignment==TMPro.TextAlignmentOptions.Midline && label.textWrappingMode==TMPro.TextWrappingModes.NoWrap, "world typography settings");
Require(Near(label.rectTransform.sizeDelta,new UnityEngine.Vector3(.64f,.148f,0)), "label rectangle");
var requiredGlyphs = new System.Collections.Generic.List<object>();
foreach (char character in "0123456789\u2191 ")
{
    Require(font.characterLookupTable.ContainsKey(character), "required glyph absent: U+"+((int)character).ToString("X4"));
    var entry=font.characterLookupTable[character]; var m=entry.glyph.metrics;
    requiredGlyphs.Add(new { unicode=(int)character, glyphIndex=entry.glyphIndex, metrics=new[]{m.width,m.height,m.horizontalBearingX,m.horizontalBearingY,m.horizontalAdvance}, atlasIndex=entry.glyph.atlasIndex });
}
var glyphs = new System.Collections.Generic.List<object>();
for (int i = 0; i < label.textInfo.characterCount; i++)
{
    var ch = label.textInfo.characterInfo[i];
    if (!ch.isVisible) continue;
    Require(ch.fontAsset==font && font.characterLookupTable.ContainsKey(ch.character) && ch.textElement.glyphIndex==font.characterLookupTable[ch.character].glyphIndex, "visible fallback glyph");
    var local = new[] { ch.bottomLeft, ch.topLeft, ch.topRight, ch.bottomRight };
    var inPanel=local.Select(v=>panel.InverseTransformPoint(label.transform.TransformPoint(v))).ToArray();
    Require(inPanel.All(v=>UnityEngine.Mathf.Abs(v.x)<.348f && UnityEngine.Mathf.Abs(v.y)<.088f && UnityEngine.Mathf.Abs(v.z-.034f)<.0002f), "glyph bounding quad leaves physical aperture");
    glyphs.Add(new { character = ch.character.ToString(), local = local.Select(V).ToArray(), panelLocal=inPanel.Select(V).ToArray(),
        screen = local.Select(v => V(camera.WorldToScreenPoint(label.transform.TransformPoint(v)))).ToArray(),
        viewport = local.Select(v => V(camera.WorldToViewportPoint(label.transform.TransformPoint(v)))).ToArray() });
}
Require(glyphs.Count>0,"TMP geometry not populated");
object MaterialRead(UnityEngine.Material m) => new { name=m.name, instance=m.GetInstanceID(), shader=m.shader.name,
    baseColor=m.HasProperty("_BaseColor")?new[]{m.GetColor("_BaseColor").r,m.GetColor("_BaseColor").g,m.GetColor("_BaseColor").b,m.GetColor("_BaseColor").a}:null,
    metallic=m.HasProperty("_Metallic")?(float?)m.GetFloat("_Metallic"):null,
    smoothness=m.HasProperty("_Smoothness")?(float?)m.GetFloat("_Smoothness"):null };
return new {
    status = "READ_ONLY_NATIVE_LIFT_PANEL_V2_CONTRACT_PASS", frame = UnityEngine.Time.frameCount,
    width = UnityEngine.Screen.width, height = UnityEngine.Screen.height,
    projectionContext="screen/viewport readback uses restored native camera aspect; six PNG captures use explicitly requested 16:9 targets",
    text = label.text, labelLocal = V(label.transform.localPosition), labelRotation = Q(label.transform.localRotation),
    fontSize = label.fontSize, rect = new[] { label.rectTransform.sizeDelta.x, label.rectTransform.sizeDelta.y },
    cameraLocal = V(camera.transform.localPosition), fov = camera.fieldOfView, cameraAspect=camera.aspect, glyphs,
    panel=new { local=V(panel.localPosition), dimensions=V(frameMesh.bounds.size), center=V(frameMesh.bounds.center), triangles=(frameMesh.GetIndexCount(0)+frameMesh.GetIndexCount(1))/3,
        materials=frameRenderer.sharedMaterials.Select(MaterialRead).ToArray(), backingClearanceGeometricPriorM=.002f },
    face=new { centerRootLocal=V(faceCenter), size=V(faceSize), sharedAuthoredMesh=faceMesh==sourceFace, material=MaterialRead(faceRenderer.sharedMaterial) },
    font=new { name=font.name, family=font.faceInfo.familyName, internalStyle=font.faceInfo.styleName, scale=font.faceInfo.scale,
        pointSize=font.faceInfo.pointSize, population=font.atlasPopulationMode.ToString(), atlasCount=font.atlasTextures.Length,
        atlasSizes=font.atlasTextures.Select(t=>new[]{t.width,t.height}).ToArray(), requiredGlyphs,
        sourceFile=font.sourceFontFile?font.sourceFontFile.name:null,
        sourceNote="Onest-Bold TTF has static weight700 and internal style Regular. Source SHA guarded externally. Static atlas clears sourceFontFile in Editor." },
    anchors = root.GetComponentsInChildren<UnityEngine.Transform>(true).Where(t => t.parent == root.transform)
        .Select(t => new { name = t.name, local = V(t.localPosition), rotation = Q(t.localRotation), scale = V(t.localScale) }).ToArray(),
    colliders = root.GetComponentsInChildren<UnityEngine.Collider>(true)
        .Select(c => new { name = c.name, type = c.GetType().Name, enabled = c.enabled, trigger = c.isTrigger,
            center = V(c.bounds.center), size = V(c.bounds.size) }).ToArray()
};
'''
(new/'read_indicator.cs').write_text(reader,encoding='utf-8',newline='\n')
source=(old/'BoundedCampaignInputDriver.cs').read_text(encoding='utf-8-sig')
source=source.replace('label.transform.localPosition.z + 4.32f','label.transform.localPosition.z + 4.374f')
start=source.index('var root =',source.index('    object ReadNativeIndicator()'))
end=source.index('\n    }\n    void Shot',start)
source=source[:start]+reader[reader.index('var root ='):]+source[end:]
# Material/font/geometry gates are read before captures; native TMP geometry is only observed, never forced.
source=source.replace('            var record = new LiftVisualRecord { phase = phase,', '            var nativePanelSnapshot = ReadNativeIndicator();\n            var record = new LiftVisualRecord { phase = phase,')
source=source.replace('Newtonsoft.Json.JsonConvert.SerializeObject(ReadNativeIndicator(), Newtonsoft.Json.Formatting.Indented)','Newtonsoft.Json.JsonConvert.SerializeObject(nativePanelSnapshot, Newtonsoft.Json.Formatting.Indented)')
(new/'BoundedCampaignInputDriver.cs').write_text(source,encoding='utf-8',newline='\n')
for name in ['parent_guard.py','prepare_segment.py']:shutil.copy2(old/name,new/name)
driver_sha=sha(new/'BoundedCampaignInputDriver.cs')
helper=(B/'root_qa_helpers/run_lift_visual_f2_125705_ready_v5.py').read_text(encoding='utf-8-sig')
helper=helper.replace('lift_visual_f2_125705/BoundedCampaignInputDriver.cs','lift_panel_visual_f2_125705_v2/BoundedCampaignInputDriver.cs').replace('3c73cbfdc9115121404e28ce44429de3c9e9bafd5310b8d66f4f748dc0b19e4e',driver_sha).replace('Frozen F4-objective-resume driver changed','Frozen physical lift panel v2 driver changed')
helperpath=B/'root_qa_helpers/run_lift_panel_visual_f2_125705_v2_ready_v5.py';assert not helperpath.exists();helperpath.write_text(helper,encoding='utf-8',newline='\n')
guards=json.loads((old/'source_guards.json').read_text())
guardpaths=list(guards['source_sha256'])+['Assets/Fonts/Onest-Bold.ttf','Assets/Fonts/Onest-Bold.ttf.meta','Assets/Models/Environment/elevator_lobby_facade.glb','Assets/Models/Environment/prop_elevator_cabin_panel.glb','Assets/Models/Environment/elevator_cabin_upper_shell.glb']
guards['source_sha256']={p:sha(R/p) for p in guardpaths};guards['indicator_local_z']=-4.374;guards['read_indicator_sha256']=sha(new/'read_indicator.cs');guards['driver_sha256']=driver_sha;guards['helper_sha256']=sha(helperpath);guards['status']='PANEL_V2_INSTALLED_NATIVE_OBSERVER_NOT_RUN'
(new/'source_guards.json').write_text(json.dumps(guards,indent=2)+'\n',encoding='utf-8')
receipt={'status':'FROZEN_PANEL_V2_OBSERVER_NOT_PREPARED','created_utc':datetime.datetime.now(datetime.timezone.utc).isoformat(),'source_guards':guards['source_sha256'],'driver_sha256':driver_sha,'read_indicator_sha256':sha(new/'read_indicator.cs'),'helper_sha256':sha(helperpath),'helper':str(helperpath),'old_driver_sha256':sha(old/'BoundedCampaignInputDriver.cs'),'checkpoint_installed':False,'live_acceptance':False}
(new/'freeze_receipt.json').write_text(json.dumps(receipt,indent=2)+'\n',encoding='utf-8');print(json.dumps(receipt,indent=2))
