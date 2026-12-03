from cli import evaluate,ROOT
print(evaluate('var sh=new UnityEngine.Rendering.SphericalHarmonicsL2();sh.AddAmbientLight(new UnityEngine.Color(.11f,.13f,.15f));UnityEngine.RenderSettings.ambientProbe=sh;return new {sh=UnityEngine.RenderSettings.ambientProbe[0,0]};','probe-diagnostic'))
source=(ROOT.parent/'capture_floor3.cs').read_text(encoding='utf-8-sig').replace('"vibecoder-campaign"','"vibecoder-review-environment", "probe-diagnostic"')
print(evaluate(source,'probe-diagnostic-capture',timeout=60))
