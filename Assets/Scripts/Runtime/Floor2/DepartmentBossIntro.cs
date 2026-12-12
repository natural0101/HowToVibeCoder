using HowToVibeCoder.Audio;
using HowToVibeCoder.Core;
using HowToVibeCoder.Floor3;
using HowToVibeCoder.Floor4;
using HowToVibeCoder.Player;
using UnityEngine;

namespace HowToVibeCoder.Floor2
{
    // Same control-hold pattern as the F1 intro, without moving the player, changing equipment,
    // changing time scale or introducing another encounter clock. The boss owns/saves Intro.
    [DefaultExecutionOrder(1100)]
    public sealed class DepartmentBossIntro : MonoBehaviour
    {
        public MinerLeviathanBoss Leviathan;
        public NDAWardenBoss Warden;
        public Transform CameraStart, CameraEnd, LookTarget, MotorPosition;
        public Light EntranceLight;
        public float ShotFov = 54f, LightIntensity = 3f;
        public bool IsPresenting { get; private set; }
        PlayerFPSController player;
        WeaponSystem weapon;
        Camera shotCamera;
        Vector3 cameraLocalPosition;
        Quaternion cameraLocalRotation;
        float cameraFov;
        bool playerEnabled, weaponEnabled, viewmodelActive;
        int startedFrame;
        bool skipRequested;
        float Remaining => Leviathan ? Leviathan.IntroRemaining : Warden ? Warden.IntroRemaining : 0f;
        float Duration => Leviathan ? 3.4f : 3f;
        bool BossActive => Leviathan ? Leviathan.Active : Warden && Warden.Active;

        void Update()
        {
            if (!IsPresenting) return;
            var g = GameStateManager.Instance;
            if (!g) { RestoreControl(); return; }
            if (g.CurrentScreen != GameScreen.Playing && g.CurrentScreen != GameScreen.Pause && g.CurrentScreen != GameScreen.Settings)
            { RestoreControl(); return; }
            if (g.ScreenChangedFrame != Time.frameCount && GameInput.GetKeyDown(KeyCode.Escape))
            {
                if (g.CurrentScreen == GameScreen.Playing) g.SetScreen(GameScreen.Pause);
                else if (g.CurrentScreen == GameScreen.Pause) g.SetScreen(GameScreen.Playing);
                return;
            }
            if (g.CurrentScreen == GameScreen.Playing && Time.frameCount > startedFrame && GameInput.GetKeyDown(KeyCode.Space)) skipRequested = true;
        }

        void LateUpdate()
        {
            var g = GameStateManager.Instance;
            if (!g) { RestoreControl(); return; }
            if (!IsPresenting && BossActive && Remaining > 0 && g.CurrentScreen == GameScreen.Playing) Begin();
            if (!IsPresenting)
            {
                if (EntranceLight) { EntranceLight.enabled = BossActive; EntranceLight.intensity = LightIntensity; }
                return;
            }
            if (!player || player != PlayerFPSController.Instance || !shotCamera || !CameraStart || !CameraEnd || !LookTarget)
            { RestoreControl(); return; }
            // Screen callbacks may reveal the viewmodel even while its controller is held.
            player.enabled = false;
            if (weapon) { weapon.enabled = false; if (weapon.ViewmodelAnchor) weapon.ViewmodelAnchor.gameObject.SetActive(false); }
            if (skipRequested && g.CurrentScreen == GameScreen.Playing)
            {
                if (Leviathan) Leviathan.SkipEntrance();
                else if (Warden) Warden.SkipEntrance();
                skipRequested = false;
            }
            if (!BossActive || Remaining <= 0)
            {
                var viewer = player;
                bool handoff = BossActive && playerEnabled && g.CurrentScreen == GameScreen.Playing;
                RestoreControl();
                if (handoff) viewer.FaceAfterIntro(LookTarget.position);
                return;
            }
            if (g.CurrentScreen != GameScreen.Playing) return;
            // Settle on the revealed boss before handing the camera back to the player.
            const float finalHold = .4f;
            float elapsed = Duration - Remaining;
            float t = Mathf.SmoothStep(0f, 1f, elapsed / (Duration - finalHold));
            shotCamera.transform.position = Vector3.Lerp(CameraStart.position, CameraEnd.position, t);
            // Hold the opening in the centre of frame while the lift is still below ground.
            Vector3 focus = LookTarget.position;
            if (Leviathan) focus.y = Mathf.Lerp(MotorPosition ? MotorPosition.position.y : 0f,
                focus.y, Mathf.SmoothStep(0f, 1f, (elapsed - 1.65f) / 1.1f));
            Vector3 sightline = focus - shotCamera.transform.position;
            if (sightline.sqrMagnitude > .0001f) shotCamera.transform.rotation = Quaternion.LookRotation(sightline);
            // Keep the authored horizontal composition on narrower displays without cropping at 16:9.
            const float referenceAspect = 16f / 9f;
            float revealFov = Mathf.Lerp(ShotFov, ShotFov * .92f, t);
            float aspect = shotCamera.aspect;
            shotCamera.fieldOfView = aspect > 0f && aspect < referenceAspect
                ? Camera.HorizontalToVerticalFieldOfView(Camera.VerticalToHorizontalFieldOfView(revealFov, referenceAspect), aspect)
                : revealFov;
            if (EntranceLight) { EntranceLight.enabled = true; EntranceLight.intensity = LightIntensity * Mathf.Clamp01(elapsed / .4f); }
        }

        void Begin()
        {
            player = PlayerFPSController.Instance;
            if (!player || !player.PlayerCamera || !CameraStart || !CameraEnd || !LookTarget) return;
            shotCamera = player.PlayerCamera;
            weapon = player.GetComponent<WeaponSystem>();
            cameraLocalPosition = shotCamera.transform.localPosition; cameraLocalRotation = shotCamera.transform.localRotation; cameraFov = shotCamera.fieldOfView;
            playerEnabled = player.enabled; player.enabled = false;
            if (weapon)
            {
                weaponEnabled = weapon.enabled; weapon.enabled = false;
                if (weapon.ViewmodelAnchor) { viewmodelActive = weapon.ViewmodelAnchor.gameObject.activeSelf; weapon.ViewmodelAnchor.gameObject.SetActive(false); }
            }
            startedFrame = Time.frameCount; skipRequested = false; IsPresenting = true;
            // Existing mixer/3D pool provides owner volume settings and pause/resume behavior.
            if (MotorPosition) StudioAudioSystem.Instance?.PlaySfxAtPoint("door_slide", MotorPosition.position, .85f, Leviathan ? .65f : .85f);
        }

        void RestoreControl()
        {
            if (!IsPresenting) return;
            IsPresenting = false; skipRequested = false;
            if (shotCamera) { shotCamera.transform.localPosition = cameraLocalPosition; shotCamera.transform.localRotation = cameraLocalRotation; shotCamera.fieldOfView = cameraFov; }
            if (player) player.enabled = playerEnabled;
            if (weapon)
            {
                weapon.enabled = weaponEnabled;
                var g = GameStateManager.Instance;
                if (weapon.ViewmodelAnchor) weapon.ViewmodelAnchor.gameObject.SetActive(viewmodelActive && g && g.CurrentScreen == GameScreen.Playing);
            }
            if (EntranceLight) { EntranceLight.enabled = BossActive; EntranceLight.intensity = LightIntensity; }
            shotCamera = null; player = null; weapon = null;
        }

        void OnDisable() => RestoreControl();
        void OnDestroy() => RestoreControl();
    }
}
