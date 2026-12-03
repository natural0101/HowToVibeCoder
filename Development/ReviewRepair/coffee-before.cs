using UnityEngine;using HowToVibeCoder.Player;
var go=GameObject.Find("Coffee_Machine_Station");if(!go)throw new System.Exception("coffee missing");
var p=PlayerFPSController.Instance;p.enabled=false;Time.timeScale=0;WeaponSystem.Instance.ViewmodelAnchor.gameObject.SetActive(false);
var cam=p.PlayerCamera;var target=go.transform.position+Vector3.up*.92f;
cam.transform.position=go.transform.position+go.transform.forward*1.7f+go.transform.right*.5f+Vector3.up*1.42f;
cam.transform.rotation=Quaternion.LookRotation(target-cam.transform.position);cam.fieldOfView=55;
return go.transform.position+" renderer="+go.GetComponentsInChildren<Renderer>().Length;