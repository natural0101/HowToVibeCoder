using HowToVibeCoder.Audio;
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
        public MeshRenderer SignalLens;
        public Light ThresholdLight;
        enum Phase { Idle, Dialogue, Opening, Open, Complete }
        const float FarewellSeconds = 6.3f;
        const float DialogueSeconds = 9.5f;
        const float OpenGlowSeconds = .8f;
        static readonly Color CautionAmber = new Color(.88f, .34f, .07f);
        static readonly Color TravellingIvory = new Color(1f, .85f, .56f);
        static readonly Color PassageGreen = new Color(.15f, .78f, .50f);
        Phase phase;
        MeshRenderer signalRenderer;
        Color authoredLightColor, authoredLensColor, authoredEmission;
        float authoredIntensity;
        int lensColorId, emissionId;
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
            : phase == Phase.Open && passageRequested
            ? LocalizationDB.T("[E] Пропустить прощание", "[E] Skip goodbye", "[E] 跳过道别")
            : phase==Phase.Dialogue || phase==Phase.Opening
            ? LocalizationDB.T("[E] Пропустить разговор и выйти", "[E] Skip conversation and leave", "[E] 跳过对话并离开")
            : phase==Phase.Open ? LocalizationDB.T("[E] Выйти из башни", "[E] Leave the tower", "[E] 离开大楼")
            : !Eligible ? LocalizationDB.T("[E] Проверить блокировку выхода", "[E] Check the exit lock", "[E] 检查出口门锁")
            : LocalizationDB.T("[E] Открыть аварийный выход", "[E] Open emergency exit", "[E] 打开紧急出口");
        void OnEnable()
        {
            signalRenderer = SignalLens;
            if (!signalRenderer && Portal)
            {
                // Older scenes use the original frosted cove as the indicator.
                foreach (var renderer in Portal.GetComponentsInChildren<MeshRenderer>(true))
                {
                    if (renderer.name != "elevator_lobby_facade_aaa_warm_cove") continue;
                    signalRenderer = renderer;
                    break;
                }
            }
            if (signalRenderer)
            {
                authoredFinish = new MaterialPropertyBlock();
                signalFinish = new MaterialPropertyBlock();
                signalRenderer.GetPropertyBlock(authoredFinish);
                var finish = signalRenderer.sharedMaterial;
                lensColorId = Shader.PropertyToID(finish && finish.HasProperty("baseColorFactor") ? "baseColorFactor" : "_BaseColor");
                emissionId = Shader.PropertyToID(finish && finish.HasProperty("emissiveFactor") ? "emissiveFactor" : "_EmissionColor");
                authoredLensColor = ReadFinishColor(finish, lensColorId, Color.white);
                authoredEmission = ReadFinishColor(finish, emissionId, Color.black);
            }
            if (ThresholdLight)
            {
                authoredLightColor = ThresholdLight.color;
                authoredIntensity = ThresholdLight.intensity;
            }
            ShowSignal();
        }

        Color ReadFinishColor(Material material, int id, Color fallback)
        {
            if (authoredFinish.HasColor(id)) return authoredFinish.GetColor(id);
            return material && material.HasProperty(id) ? material.GetColor(id) : fallback;
        }

        void OnDisable()
        {
            RestoreSignal();
        }

        void RestoreSignal()
        {
            if (signalRenderer) signalRenderer.SetPropertyBlock(authoredFinish.isEmpty ? null : authoredFinish);
            if (ThresholdLight)
            {
                ThresholdLight.color = authoredLightColor;
                ThresholdLight.intensity = authoredIntensity;
            }
        }

        internal bool InConversation => phase is Phase.Dialogue or Phase.Opening or Phase.Complete ||
            (phase == Phase.Open && passageRequested);

        // A second E is a skip, not the next compulsory step. Only invite
        // the player through after both leaves have reached their end stops.
        internal string ExitObjective => phase is Phase.Dialogue or Phase.Opening
            ? LocalizationDB.T("Дождись, пока дверь откроется.\n[E] у двери — пропустить разговор.",
                "Wait for the door to open.\n[E] at the door skips the call.", "等门打开。\n在门前按 [E] 可跳过对话。")
            : phase != Phase.Open ? null
            : passageRequested
                ? LocalizationDB.T("Лун держит дверь.\n[E] у выхода — пропустить прощание.",
                    "Long is holding the door.\n[E] at the exit skips the goodbye.", "龙在撑着门。\n在出口按 [E] 可跳过道别。")
                : LocalizationDB.T("Выход открыт. Пройди в дверь\nили нажми [E] у порога.",
                    "Exit open. Walk through\nor press [E] by the door.", "出口已打开。走过大门，\n或在出口按 [E]。");

        void ShowSignal()
        {
            if (!isActiveAndEnabled) return;
            if (phase == Phase.Idle || (phase == Phase.Complete && !DoorOpen))
            {
                RestoreSignal();
                return;
            }

            float powerUp = phase == Phase.Complete ? 1f : Mathf.SmoothStep(0f, 1f, (activeTotal + openElapsed) / .65f);
            Color tint;
            float gain;
            if (phase == Phase.Dialogue)
            {
                // A slow amber breath returns to rest before the leaves start moving.
                float breath = .5f - .5f * Mathf.Cos(elapsed * (Mathf.PI * 2f / 2.4f));
                tint = CautionAmber;
                gain = 1f + .24f * breath * Mathf.SmoothStep(0f, 1f, (DialogueSeconds - elapsed) / .7f);
            }
            else if (phase == Phase.Opening)
            {
                float aperture = Mathf.SmoothStep(0f, 1f, elapsed / OpenDuration);
                tint = Color.Lerp(CautionAmber, TravellingIvory, aperture);
                gain = Mathf.Lerp(1f, 1.35f, aperture);
            }
            else
            {
                // Green follows the physical end stop, never precedes it.
                float settle = phase == Phase.Complete ? 1f : Mathf.SmoothStep(0f, 1f, openElapsed / OpenGlowSeconds);
                tint = Color.Lerp(TravellingIvory, PassageGreen, settle);
                gain = Mathf.Lerp(1.35f, 1.05f, settle);
            }

            if (ThresholdLight)
            {
                ThresholdLight.color = Color.Lerp(authoredLightColor, tint, powerUp);
                ThresholdLight.intensity = authoredIntensity * Mathf.Lerp(1f, gain, powerUp);
            }
            if (!signalRenderer) return;
            signalRenderer.GetPropertyBlock(signalFinish);
            Color face = Color.Lerp(authoredLensColor, tint, powerUp);
            face.a = authoredLensColor.a;
            signalFinish.SetColor(lensColorId, face);
            signalFinish.SetColor(emissionId, Color.Lerp(authoredEmission, tint * (1.45f * gain), powerUp));
            signalRenderer.SetPropertyBlock(signalFinish);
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
            if (phase == Phase.Open && passageRequested) { Finish(); return; }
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
            if (alreadyHeard) BeginOpening();
            else ShowSignal();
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
                bool settling = openElapsed < OpenGlowSeconds;
                openElapsed+=Mathf.Min(Time.unscaledDeltaTime,.1f);
                if (settling) ShowSignal();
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
            if (phase == Phase.Dialogue && elapsed >= DialogueSeconds) BeginOpening();
            if (phase==Phase.Opening)
            {
                float t=Mathf.Clamp01(elapsed/OpenDuration);
                SetDoorFraction(t*t*(3-2*t));
                if (t >= 1f)
                {
                    ConfirmOpen();
                    return;
                }
            }
            ShowSignal();
        }
        Vector3 DoorCenter => (LeftLeaf.position + RightLeaf.position) * .5f;

        void BeginOpening()
        {
            phase = Phase.Opening;
            elapsed = 0f;
            ShowSignal();
            StudioAudioSystem.Instance?.PlaySfxAtPoint("door_slide", DoorCenter, .7f, .82f);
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
            Vector3 stop = DoorCenter;
            StudioAudioSystem.Instance?.PlaySfxAtPoint("land_thud", stop, .34f, .85f);
            var player = PlayerFPSController.Instance;
            if (player)
            {
                float proximity = Mathf.Clamp01(1f - Vector3.Distance(player.transform.position, stop) / 6f);
                player.AddCameraShake(.20f * proximity);
            }
            LunNarrative.OnDoorActuallyOpened();
        }
        void Finish()
        {
            if (!Eligible || Director.Finished || phase!=Phase.Open) return;
            phase=Phase.Complete;
            ShowSignal();
            Director.CompleteFloor();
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
