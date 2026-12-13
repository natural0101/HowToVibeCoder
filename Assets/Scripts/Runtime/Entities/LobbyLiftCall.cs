using HowToVibeCoder.Audio;
using HowToVibeCoder.Core;
using HowToVibeCoder.VFX;
using UnityEngine;

namespace HowToVibeCoder.Entities
{
    // One call, whether the player aims at the switch or the pair of doors.
    // The working lift and its repair panel are upstairs, on a separate circuit.
    public sealed class LobbyLiftCall : MonoBehaviour, IInteractable
    {
        private struct Cap { public Transform Part; public Vector3 Rest; }
        private Cap[] caps;
        private Collider[] faces;
        private Vector3 pressPoint;
        private Light relay;
        private float timeLeft;
        private bool tripped, firstCall, waitingForLookAway;
        internal bool AwaitingFirstResponse => firstCall && timeLeft > 0f && !tripped;
        private const float Cycle = 1.25f;
        public bool FaultVisible => timeLeft > 0f ? !AwaitingFirstResponse : GameStateManager.Instance && GameStateManager.Instance.TriedLobbyLift;

        internal static void Fit(Transform hall)
        {
            var key = hall.Find("CallButton");
            var station = hall.Find("CallStation");
            if (!key || !station || hall.Find("LobbyCall")) return;

            var target = new GameObject("LobbyCall").transform;
            target.SetParent(hall, false);
            var call = target.gameObject.AddComponent<LobbyLiftCall>();
            // The upgraded station sits in front of the old primitive. Depress
            // the actual UP cap with both halves of its engraved chevron.
            var bezel = hall.Find("lift_call_station");
            var parts = new System.Collections.Generic.List<Cap>();
            if (bezel)
                foreach (Transform t in bezel.GetComponentsInChildren<Transform>(true))
                    if ((t.name == "Cylinder" || t.name.StartsWith("Direction", System.StringComparison.Ordinal)) &&
                        t.position.y > bezel.position.y)
                        parts.Add(new Cap { Part = t, Rest = t.localPosition });
            if (parts.Count == 0) parts.Add(new Cap { Part = key, Rest = key.localPosition });
            call.caps = parts.ToArray();
            call.pressPoint = parts[0].Part.position;
            // Keep the repair ticket above the reader independently readable.
            void Face(Transform part, Vector3 padding)
            {
                var bounds = part.GetComponent<Renderer>().bounds;
                var hit = target.gameObject.AddComponent<BoxCollider>();
                hit.isTrigger = true;
                hit.center = target.InverseTransformPoint(bounds.center);
                hit.size = bounds.size + padding;
            }
            Face(station, new Vector3(.20f, .09f, .31f));
            foreach (Transform child in hall)
                if (child.name == "LiftLeaf") Face(child, new Vector3(.14f, 0f, .14f));

            call.faces = target.GetComponents<Collider>();
            call.relay = new GameObject("Call lamp").AddComponent<Light>();
            call.relay.transform.SetParent(target, false);
            call.relay.transform.position = call.pressPoint + Vector3.left * .20f;
            call.relay.type = LightType.Point;
            call.relay.range = .71f;
            call.relay.shadows = LightShadows.None;
            call.ShowLamp();
        }

        public bool CanInteract()
        {
            var g = GameStateManager.Instance;
            return g && g.CurrentFloor == 1 && g.CurrentScreen == GameScreen.Playing &&
                !FloorFixtureState.IsLiftReady(g);
        }

        public string GetPromptText()
        {
            if (timeLeft > 0 || waitingForLookAway) return string.Empty;
            return GameStateManager.Instance.TriedLobbyLift
                ? LocalizationDB.T("[E] Вызвать ещё раз", "[E] Try again", "[E] 再按一次")
                : LocalizationDB.T("[E] Вызвать лифт", "[E] Call lift", "[E] 呼叫电梯");
        }

        public void Interact(GameObject interactor)
        {
            if (!CanInteract() || timeLeft > 0) return;
            timeLeft = Cycle;
            tripped = false;
            StudioAudioSystem.Instance?.PlaySfxAtPoint("ui_click", pressPoint, .72f, .66f);
            var g = GameStateManager.Instance;
            firstCall = !g.TriedLobbyLift;
            g.TriedLobbyLift = true;
            g.LobbyCall = this;
            waitingForLookAway = true;
        }

        private void Update()
        {
            if (waitingForLookAway && Player.PlayerFPSController.Instance?.CurrentInteractable != this)
                waitingForLookAway = false;
            if (timeLeft > 0f && CanInteract())
            {
                timeLeft = Mathf.Max(0, timeLeft - Time.deltaTime);
                float travel = Mathf.SmoothStep(0f, .005f, Mathf.InverseLerp(.94f, 1.13f, timeLeft));
                foreach (var cap in caps)
                    cap.Part.localPosition = cap.Rest + cap.Part.parent.InverseTransformVector(Vector3.right * travel);
                if (!tripped && timeLeft <= .91f)
                {
                    tripped = true;
                    StudioAudioSystem.Instance?.PlaySfxAtPoint("radio_chirp", pressPoint, .68f, .62f);
                    CombatJuiceVFX.Instance?.SpawnImpactSparks(pressPoint + Vector3.left * .04f,
                        Vector3.left + Vector3.down * .6f, 9, new Color(1f, .57f, .14f));
                    var g = GameStateManager.Instance;
                    if (firstCall && !g.MetVeronika)
                        g.RequestBanner(LocalizationDB.T("Петрович: Пешком так пешком.",
                            "Petrovich: Stairs it is.", "彼得罗维奇：那就走楼梯吧。"), 2.4f);
                }
            }
            ShowLamp();
        }

        private void ShowLamp()
        {
            var g = GameStateManager.Instance;
            relay.enabled = g && !FloorFixtureState.IsLiftReady(g);
            foreach (var face in faces) if (face.enabled != relay.enabled) face.enabled = relay.enabled;
            if (!relay.enabled) return;
            bool failed = FaultVisible;
            relay.color = failed ? new Color(1f, .08f, .014f) : new Color(1f, .68f, .29f);
            // Only the relay click flashes. Once the fault appears, keep the
            // illuminated cross legible against the brushed metal.
            relay.intensity = failed ? .034f : timeLeft > 0f ? .24f : .10f;
        }
    }
}
