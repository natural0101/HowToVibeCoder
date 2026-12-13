using HowToVibeCoder.Core;
using UnityEngine;

namespace HowToVibeCoder.Entities
{
    public class FloorFixtureState : MonoBehaviour
    {
        public GameObject Before, After;
        public bool Gate;

        internal static bool IsLiftReady(GameStateManager state) =>
            state.ElevatorRepaired || state.IsFloor2Unlocked;

        void Update()
        {
            var state = GameStateManager.Instance;
            if (!state) return;
            bool changed = Gate ? state.WestUnlocked : IsLiftReady(state);
            if (Before && Before.activeSelf == changed) Before.SetActive(!changed);
            if (After && After.activeSelf != changed) After.SetActive(changed);
        }
    }

    // The broken lift set is part of the ground hall, not the north cabin assembly.
    // Cache its exact children once so scattered props and their colliders disappear too.
    public sealed class GroundLiftRepairVisuals : MonoBehaviour
    {
        private GameObject[] obstacles;
        private GameObject[] faultLeds;
        private GameObject readyDisplay;
        private LobbyLiftCall call;
        private bool applied;
        private bool lastReady, lastFault;

        private void Start()
        {
            var hall = GameObject.Find("Floor1_GroundHallAndTechStairs");
            if (!hall) { enabled = false; return; }
            LobbyLiftCall.Fit(hall.transform);
            call = hall.GetComponentInChildren<LobbyLiftCall>();
            var blocked = new System.Collections.Generic.List<GameObject>();
            var leds = new System.Collections.Generic.List<GameObject>();
            Transform indicator = null;
            foreach (Transform child in hall.transform)
            {
                switch (child.name)
                {
                    case "f1_prop_stanchion_belt": case "f1_prop_safety_cone":
                    case "f1_prop_aframe_repair": case "f1_prop_toolbox":
                    case "CautionBelt": case "BeltStripe": case "CoiledServiceLead":
                    case "MaintenanceMat": case "ServiceNotice": case "FaultIndicator":
                        blocked.Add(child.gameObject); break;
                    case "lift_indicator_err": indicator = child; break;
                    case "lift_call_station":
                        foreach (var part in child.GetComponentsInChildren<Transform>(true))
                            if (part.name.StartsWith("Fault cross", System.StringComparison.Ordinal)) leds.Add(part.gameObject);
                        break;
                }
            }
            obstacles = blocked.ToArray();
            if (indicator)
            {
                foreach (var t in indicator.GetComponentsInChildren<Transform>(true))
                    if (t.name == "LED" || t.name.StartsWith("LED.", System.StringComparison.Ordinal)) leds.Add(t.gameObject);
                readyDisplay = new GameObject("LiftReadyDisplay");
                readyDisplay.transform.SetParent(hall.transform, false);
                readyDisplay.transform.SetPositionAndRotation(indicator.position + new Vector3(-0.035f, 0f, 0f), Quaternion.Euler(0f, 90f, 0f));
                var text = readyDisplay.AddComponent<TextMesh>();
                text.text = "02";
                text.anchor = TextAnchor.MiddleCenter;
                text.alignment = TextAlignment.Center;
                text.fontSize = 48;
                text.characterSize = 0.01f;
                text.color = new Color(0.35f, 1f, 0.65f);
                readyDisplay.SetActive(false);
            }
            faultLeds = leds.ToArray();
            ApplyState();
        }

        private void Update() { ApplyState(); }

        private void OnDestroy()
        {
            // The generated sign lives under the hall, not under this controller.
            if (readyDisplay) Destroy(readyDisplay);
        }

        private void ApplyState()
        {
            var state = GameStateManager.Instance;
            if (!state || obstacles == null) return;
            bool ready = FloorFixtureState.IsLiftReady(state);
            bool fault = !ready && (!call || call.FaultVisible);
            if (applied && lastReady == ready && lastFault == fault) return;
            applied = true;
            lastReady = ready;
            lastFault = fault;
            foreach (var item in obstacles) if (item) item.SetActive(!ready);
            if (faultLeds != null) foreach (var led in faultLeds) if (led) led.SetActive(fault);
            if (readyDisplay) readyDisplay.SetActive(ready);
        }
    }

}
