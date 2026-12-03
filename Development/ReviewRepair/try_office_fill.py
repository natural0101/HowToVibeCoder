from cli import evaluate,ROOT
import json
print(evaluate('HowToVibeCoder.Core.GameStateManager.Instance.SetScreen(HowToVibeCoder.Core.GameScreen.Playing); UnityEngine.RenderSettings.ambientSkyColor=new UnityEngine.Color(.34f,.38f,.42f); UnityEngine.RenderSettings.ambientEquatorColor=new UnityEngine.Color(.25f,.29f,.32f); UnityEngine.RenderSettings.ambientGroundColor=new UnityEngine.Color(.13f,.15f,.17f); UnityEngine.DynamicGI.UpdateEnvironment(); return true;', 'office-fill-v3'))
source=(ROOT.parent/'capture_floor3.cs').read_text(encoding='utf-8-sig').replace('"vibecoder-campaign"','"vibecoder-review-environment", "fill-v3"')
print(evaluate(source,'office-fill-capture',timeout=60))
