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
        Phase phase;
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
        public string Prompt => phase==Phase.Dialogue || phase==Phase.Opening
            ? LocalizationDB.T("[E] Пропустить разговор и выйти", "[E] Skip conversation and leave", "[E] 跳过对话并离开")
            : phase==Phase.Open ? LocalizationDB.T("[E] Выйти из башни", "[E] Leave the tower", "[E] 离开大楼")
            : LocalizationDB.T("[E] Открыть аварийный выход", "[E] Open emergency exit", "[E] 打开紧急出口");
        public void RequestExit(Floor4Director currentDirector)
        {
            if (!Director) Director=currentDirector;
            var g=GameStateManager.Instance;
            if (!g || g.CurrentScreen!=GameScreen.Playing || !Director || Director.Finished) return;
            if (!Eligible) { Director.CompleteFloor(); return; }
            if (!ReferencesValid) { Fallback("missing door references"); return; }
            if (Time.unscaledTime-lastInteraction<.5f) return;
            lastInteraction=Time.unscaledTime;
            if (phase==Phase.Open) { passageRequested=true; return; }
            if (phase==Phase.Dialogue || phase==Phase.Opening)
            {
                // Explicit second interaction is accessible skip. Move visible leaves AND colliders.
                SetDoorFraction(1f); ConfirmOpen(); Finish(); return;
            }
            phase=Phase.Dialogue; elapsed=activeTotal=0;
            bool alreadyHeard=(g.StoryBeatsMask & LunNarrative.CorporateDenial)!=0;
            LunNarrative.BeginExitPresentation();
            if (alreadyHeard) phase=Phase.Opening;
        }
        void Update()
        {
            var g=GameStateManager.Instance;
            if (!g || g.CurrentScreen!=GameScreen.Playing || !Eligible || Director.Finished) return;
            if (phase==Phase.Idle && (g.StoryBeatsMask & LunNarrative.ExitOpened)!=0 && ReferencesValid)
            {
                // Text bits never gate progression. A saved open door is reconstructed without replay.
                SetDoorFraction(1f); phase=Phase.Open;openElapsed=6.3f;
            }
            if (phase==Phase.Idle || phase==Phase.Complete) return;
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
                if(passageRequested && openElapsed>=6.3f) Finish();
                return;
            }
            // Menus/pause do not advance dialogue, door movement or watchdog.
            float dt=Mathf.Min(Time.unscaledDeltaTime,.1f); elapsed+=dt; activeTotal+=dt;
            if (activeTotal>20f) { Fallback("opening watchdog exceeded"); return; }
            if (phase==Phase.Dialogue && elapsed>=9.5f) { phase=Phase.Opening; elapsed=0; }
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
            phase=Phase.Open;openElapsed=0; LunNarrative.OnDoorActuallyOpened();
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
            Director.CompleteFloor();
        }
        public void ResetAfterLoad()
        {
            phase=Phase.Idle; elapsed=activeTotal=openElapsed=0; lastInteraction=-10; failureReported=passageRequested=false;
            if (ReferencesValid) SetDoorFraction(0);
        }
    }
}
