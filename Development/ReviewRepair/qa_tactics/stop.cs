var go = UnityEngine.GameObject.Find("FullCampaignInputQA");
if (go) go.SendMessage("StopRun", UnityEngine.SendMessageOptions.RequireReceiver);
return "Stop requested; inspect the report for the final status.";
