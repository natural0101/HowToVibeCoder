using HowToVibeCoder.Core;
using HowToVibeCoder.Floor4;
using HowToVibeCoder.Player;
using UnityEngine;

namespace HowToVibeCoder.Narrative
{
    /// <summary>Presentation only. Existing director owns prerequisites, rewards, save and Victory.</summary>
    public sealed class LunEmergencyExitPresentation : MonoBehaviour
    {
        public Transform Portal, LeftLeaf, RightLeaf;
        public Vector3 LeftClosed, RightClosed;
        public float Travel=1.35f, OpenDuration=2f;
        public Floor4Director Director;
        enum Phase { Idle, Dialogue, Opening, Open, Complete }
        const float FarewellSeconds = 6.3f;
        Phase phase;
        MeshRenderer cove;
        MaterialPropertyBlock authoredFinish, signalFinish;
        float elapsed, activeTotal, openElapsed, lastInteraction=-10f;
        bool failureReported, passageRequested;
        // Report actual leaf geometry, including after completion/load; fallback is not an open door.
        public bool DoorOpen => (phase==Phase.Open || phase==Phase.Complete) && ReferencesValid
            && Vector3.Distance(LeftLeaf.localPosition,LeftClosed+Vector3.left*Travel)<=.005f
            && Vector3.Distance(RightLeaf.localPosition,RightClosed+Vector3.right*Travel)<=.005f;
        bool Eligible => Director && Director.Boss && Director.Boss.Defeated && Director.Verdict!=0;
        bool ReferencesValid => Portal && LeftLeaf && RightLeaf && LeftLeaf.parent==RightLeaf.parent
            && LeftLeaf.GetComponentInChildren<Collider>() && RightLeaf.GetComponentInChildren<Collider>()
            && Travel>=1.2f && OpenDuration>0f;
        public string Prompt => phase == Phase.Complete || (Director && Director.Finished) ? string.Empty
            : phase==Phase.Dialogue || phase==Phase.Opening
            ? LocalizationDB.T("[E] Пропустить разговор и выйти", "[E] Skip conversation and leave", "[E] 跳过对话并离开")
            : phase==Phase.Open ? LocalizationDB.T("[E] Выйти из башни", "[E] Leave the tower", "[E] 离开大楼")
            : !Eligible ? LocalizationDB.T("[E] Проверить блокировку выхода", "[E] Check the exit lock", "[E] 检查出口门锁")
            : LocalizationDB.T("[E] Открыть аварийный выход", "[E] Open emergency exit", "[E] 打开紧急出口");
        // Only the frosted light strip on this exit changes, never the entry lift or its shared material.
        void OnEnable()
        {
            if (!Portal) return;
            foreach (var renderer in Portal.GetComponentsInChildren<MeshRenderer>(true))
            {
                if (renderer.name != "elevator_lobby_facade_aaa_warm_cove") continue;
                cove = renderer;
                authoredFinish = new MaterialPropertyBlock();
                signalFinish = new MaterialPropertyBlock();
                cove.GetPropertyBlock(authoredFinish);
                ShowSignal();
                break;
            }
        }

        void OnDisable()
        {
            if (cove) cove.SetPropertyBlock(authoredFinish.isEmpty ? null : authoredFinish);
        }

        void ShowSignal()
        {
            if (!cove || !isActiveAndEnabled) return;
            bool clear = DoorOpen;
            if (phase != Phase.Dialogue && !clear)
            {
                // The normal warm strip returns as the backup motor takes over.
                cove.SetPropertyBlock(authoredFinish.isEmpty ? null : authoredFinish);
                return;
            }

            Color tint = clear ? new Color(.15f, .78f, .50f) : new Color(.88f, .34f, .07f);
            cove.GetPropertyBlock(signalFinish);
            signalFinish.SetColor("baseColorFactor", tint);
            signalFinish.SetColor("emissiveFactor", tint);
            signalFinish.SetColor("_BaseColor", tint);
            signalFinish.SetColor("_EmissionColor", tint);
            cove.SetPropertyBlock(signalFinish);
        }

        public void RequestExit(Floor4Director currentDirector)
        {
            if (!isActiveAndEnabled || phase == Phase.Complete) return;
            if (!Director) Director = currentDirector;
            var g = GameStateManager.Instance;
            if (!g || g.CurrentScreen != GameScreen.Playing || !Director || Director.Finished) return;
            if (Time.unscaledTime - lastInteraction < .5f) return;
            lastInteraction = Time.unscaledTime;

            if (!Eligible) { Director.CompleteFloor(); return; }
            if (!ReferencesValid) { Fallback("missing door references"); return; }
            if (phase == Phase.Open || (phase == Phase.Idle && TryRestoreOpenDoor(g)))
            {
                passageRequested = true;
                return;
            }
            if (phase==Phase.Dialogue || phase==Phase.Opening)
            {
                // Explicit second interaction is accessible skip. Move visible leaves AND colliders.
                SetDoorFraction(1f); ConfirmOpen(); Finish(); return;
            }
            phase=Phase.Dialogue; elapsed=activeTotal=0;
            bool alreadyHeard=(g.StoryBeatsMask & LunNarrative.CorporateDenial)!=0;
            LunNarrative.BeginExitPresentation();
            if (alreadyHeard) phase=Phase.Opening;
            ShowSignal();
        }
        void Update()
        {
            var g=GameStateManager.Instance;
            if (!g || g.CurrentScreen != GameScreen.Playing || !Eligible) return;
            if (phase == Phase.Idle && !TryRestoreOpenDoor(g)) return;
            if (phase == Phase.Complete || Director.Finished) return;
            if (!ReferencesValid) { Fallback("door reference lost during presentation"); return; }
            if (phase==Phase.Open)
            {
                openElapsed+=Mathf.Min(Time.unscaledDeltaTime,.1f);
                var player=PlayerFPSController.Instance;
                if (player)
                {
                    var local=Portal.InverseTransformPoint(player.transform.position);
                    if (Mathf.Abs(local.x)<1.15f && local.z<-.55f && local.z>-4.3f && local.y<2f) passageRequested=true;
                }
                // CompleteFloor replaces the banner queue. Let the ordinary exit finish its thanks first.
                if (passageRequested && openElapsed >= FarewellSeconds) Finish();
                return;
            }
            // Menus/pause do not advance dialogue, door movement or watchdog.
            float dt=Mathf.Min(Time.unscaledDeltaTime,.1f); elapsed+=dt; activeTotal+=dt;
            if (activeTotal>20f) { Fallback("opening watchdog exceeded"); return; }
            if (phase == Phase.Dialogue && elapsed >= 9.5f)
            {
                phase = Phase.Opening;
                elapsed = 0f;
                ShowSignal();
            }
            if (phase==Phase.Opening)
            {
                float t=Mathf.Clamp01(elapsed/OpenDuration);
                SetDoorFraction(t*t*(3-2*t));
                if (t>=1) ConfirmOpen();
            }
        }
        void SetDoorFraction(float fraction)
        {
            LeftLeaf.localPosition=LeftClosed+Vector3.left*(Travel*fraction);
            RightLeaf.localPosition=RightClosed+Vector3.right*(Travel*fraction);
            Physics.SyncTransforms();
        }
        void ConfirmOpen()
        {
            if (Vector3.Distance(LeftLeaf.localPosition,LeftClosed+Vector3.left*Travel)>.005f
                || Vector3.Distance(RightLeaf.localPosition,RightClosed+Vector3.right*Travel)>.005f)
            { Fallback("door did not reach open position"); return; }
            phase = Phase.Open;
            openElapsed = 0f;
            ShowSignal();
            LunNarrative.OnDoorActuallyOpened();
        }
        void Finish()
        {
            if (!Eligible || Director.Finished || phase!=Phase.Open) return;
            phase=Phase.Complete; Director.CompleteFloor();
        }
        void Fallback(string reason)
        {
            if (!Eligible || Director.Finished) return;
            if (!failureReported) { Debug.LogWarning("[LunExit] Original exit completion fallback: "+reason,this); failureReported=true; }
            phase=Phase.Complete;
            ShowSignal();
            Director.CompleteFloor();
        }
        public void ResetAfterLoad()
        {
            var g = GameStateManager.Instance;
            phase = Phase.Idle;
            elapsed = activeTotal = openElapsed = 0f;
            lastInteraction = -10f;
            failureReported = passageRequested = false;

            if (g && TryRestoreOpenDoor(g)) return;
            if (ReferencesValid) SetDoorFraction(0f);
            ShowSignal();
        }

        bool TryRestoreOpenDoor(GameStateManager g)
        {
            if ((g.StoryBeatsMask & LunNarrative.ExitOpened) == 0 || !Eligible || !ReferencesValid) return false;
            // Restore before the saved player pose, including finished runs. Do not replay the farewell.
            SetDoorFraction(1f);
            phase = Director.Finished ? Phase.Complete : Phase.Open;
            openElapsed = FarewellSeconds;
            ShowSignal();
            return true;
        }
    }
}
