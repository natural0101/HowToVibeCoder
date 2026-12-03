using System.Reflection;
using UnityEngine;
var go=GameObject.Find("FullCampaignInputQA");
if(go){
    var driver=go.GetComponent("FullCampaignInputDriver");
    driver?.GetType().GetMethod("Finish",BindingFlags.Instance|BindingFlags.NonPublic)
        ?.Invoke(driver,new object[]{"STOPPED","Owner requested pause; unfinished run is not acceptance evidence"});
}
return new {stopped=true,frame=Time.frameCount};
