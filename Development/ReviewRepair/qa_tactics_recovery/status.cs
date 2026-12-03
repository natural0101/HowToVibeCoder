var go = UnityEngine.GameObject.Find("FullCampaignInputQA");
if (!go) return "No input driver";
var component = go.GetComponent("FullCampaignInputDriver");
return UnityEngine.JsonUtility.ToJson(component.GetType().GetField("report").GetValue(component), true);
