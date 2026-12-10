using System.Collections.Generic;
using HowToVibeCoder.Core;
using HowToVibeCoder.Entities;
using HowToVibeCoder.Player;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace HowToVibeCoder.Audio
{
    /// <summary>
    /// Auto-bootstrapped surface-aware FPS footsteps and jump landing thuds.
    /// Zero edits required on PlayerFPSController: attaches automatically on scene load.
    /// </summary>
    public sealed class PlayerFootstepAudio : MonoBehaviour
    {
        private const float WalkStrideMeters = 1.85f;
        private const float SprintStrideMeters = 1.55f;
        private const float MinAirTimeForLanding = 0.15f;
        private const float PuddleRadius = 1.55f;
        private const float FootContactTolerance = 0.15f;

        private static bool _sceneHooked;

        private PlayerFPSController _player;
        private CharacterController _cc;
        private Vector3 _lastPos;
        private bool _hasLastPos;
        private float _distanceAccum;
        private bool _wasGrounded = true;
        private float _airTime;
        private int _stepParity;
        private WaterPuddleHazard[] _cachedPuddles;
        private float _puddleRefreshTimer;
        private readonly List<MeshRenderer> _carpets = new List<MeshRenderer>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void AutoBootstrap()
        {
            if (!_sceneHooked)
            {
                _sceneHooked = true;
                SceneManager.sceneLoaded += HandleSceneLoaded;
            }
            TryAttachToPlayer();
        }

        private static void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            TryAttachToPlayer();
        }

        private static void TryAttachToPlayer()
        {
            var player = PlayerFPSController.Instance != null
                ? PlayerFPSController.Instance
                : FindFirstObjectByType<PlayerFPSController>();
            if (player != null)
            {
                if (player.GetComponent<PlayerFootstepAudio>() == null)
                {
                    player.gameObject.AddComponent<PlayerFootstepAudio>();
                }
                return;
            }

            if (FindFirstObjectByType<FootstepAttachWatcher>() == null)
            {
                var watcher = new GameObject("PlayerFootstepBootstrapWatcher");
                watcher.hideFlags = HideFlags.HideAndDontSave;
                DontDestroyOnLoad(watcher);
                watcher.AddComponent<FootstepAttachWatcher>();
            }
        }

        private sealed class FootstepAttachWatcher : MonoBehaviour
        {
            private float _checkTimer;

            private void Update()
            {
                _checkTimer -= Time.unscaledDeltaTime;
                if (_checkTimer > 0f) return;
                _checkTimer = 0.25f;

                var player = PlayerFPSController.Instance != null
                    ? PlayerFPSController.Instance
                    : FindFirstObjectByType<PlayerFPSController>();
                if (player != null)
                {
                    if (player.GetComponent<PlayerFootstepAudio>() == null)
                    {
                        player.gameObject.AddComponent<PlayerFootstepAudio>();
                    }
                    Destroy(gameObject);
                }
            }
        }

        private void Awake()
        {
            _player = GetComponent<PlayerFPSController>();
            _cc = GetComponent<CharacterController>();
            // Rugs and runners are thin visual overlays on one continuous hard-floor collider.
            foreach (var surface in FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None))
            {
                if (surface.gameObject.scene != gameObject.scene) continue;
                Vector3 size = surface.bounds.size;
                if (size.y > 0.1f || size.x < 0.5f || size.z < 0.5f) continue;
                var material = surface.sharedMaterial;
                if (material == null) continue;
                switch (material.name)
                {
                    case "office_carpet_modular":
                    case "PBR_OfficeCarpet":
                    case "PBR_CorridorRunner":
                    case "PBR_MeetingRug":
                        _carpets.Add(surface);
                        break;
                }
            }
        }

        private void Update()
        {
            var gsm = GameStateManager.Instance;
            if (AudioListener.volume <= 0f || gsm == null || gsm.CurrentScreen != GameScreen.Playing)
            {
                _hasLastPos = false;
                _airTime = 0f;
                _distanceAccum = 0f;
                return;
            }

            if (_player == null) _player = GetComponent<PlayerFPSController>();
            if (_cc == null) _cc = GetComponent<CharacterController>();
            if (_player == null || _cc == null) return;

            float dt = Time.deltaTime;
            if (dt <= 0f) return;

            _puddleRefreshTimer -= dt;
            if (_puddleRefreshTimer <= 0f)
            {
                _puddleRefreshTimer = 1.25f;
                _cachedPuddles = FindObjectsByType<WaterPuddleHazard>(FindObjectsSortMode.None);
            }

            bool isGrounded = _cc.isGrounded;

            if (!isGrounded)
            {
                _airTime += dt;
            }
            else
            {
                if (!_wasGrounded && _airTime > MinAirTimeForLanding)
                {
                    PlayLandingThud(_airTime);
                    _distanceAccum = 0f;
                }
                _airTime = 0f;
            }

            Vector3 pos = transform.position;
            if (!_hasLastPos)
            {
                _lastPos = pos;
                _hasLastPos = true;
                _wasGrounded = isGrounded;
                return;
            }

            Vector3 delta = pos - _lastPos;
            delta.y = 0f;
            float horizDist = delta.magnitude;
            _lastPos = pos;

            // Ignore teleports / respawn snaps
            if (isGrounded && horizDist > 0.0005f && horizDist < 2.5f)
            {
                _distanceAccum += horizDist;
                float stride = _player.IsSprinting ? SprintStrideMeters : WalkStrideMeters;
                if (_distanceAccum >= stride)
                {
                    _distanceAccum -= stride;
                    PlaySurfaceFootstep(pos);
                }
            }

            _wasGrounded = isGrounded;
        }

        private void PlayLandingThud(float airDuration)
        {
            var audio = StudioAudioSystem.Instance;
            if (audio == null) return;

            float vol = Mathf.Clamp(0.55f + airDuration * 0.55f, 0.55f, 0.92f);
            float pitch = Random.Range(0.92f, 1.06f);
            audio.PlaySfx("land_thud", vol, pitch);

            if (IsNearWaterPuddle(transform.position))
            {
                audio.PlaySfx("footstep_water", vol * 0.78f, Random.Range(0.88f, 1.02f));
            }
        }

        private void PlaySurfaceFootstep(Vector3 pos)
        {
            var audio = StudioAudioSystem.Instance;
            if (audio == null) return;

            _stepParity = 1 - _stepParity;
            string clipName;
            if (IsNearWaterPuddle(pos))
            {
                clipName = "footstep_water";
            }
            else if (IsOnCarpet(pos))
            {
                clipName = _stepParity == 0 ? "footstep_carpet_1" : "footstep_carpet_2";
            }
            else
            {
                clipName = _stepParity == 0 ? "footstep_marble_1" : "footstep_marble_2";
            }

            float vol;
            float pitch;
            if (_player.IsSprinting)
            {
                vol = Random.Range(0.50f, 0.62f);
                pitch = Random.Range(1.02f, 1.14f);
            }
            else if (_player.IsCrouching)
            {
                vol = Random.Range(0.20f, 0.28f);
                pitch = Random.Range(0.84f, 0.94f);
            }
            else
            {
                vol = Random.Range(0.35f, 0.45f);
                pitch = Random.Range(0.92f, 1.08f);
            }

            audio.PlaySfx(clipName, vol, pitch);
        }

        private bool IsOnCarpet(Vector3 feet)
        {
            foreach (var carpet in _carpets)
            {
                if (carpet == null || !carpet.enabled || !carpet.gameObject.activeInHierarchy) continue;
                Bounds bounds = carpet.bounds;
                if (Mathf.Abs(feet.y - bounds.max.y) <= FootContactTolerance &&
                    feet.x >= bounds.min.x && feet.x <= bounds.max.x &&
                    feet.z >= bounds.min.z && feet.z <= bounds.max.z) return true;
            }
            return false;
        }

        private bool IsNearWaterPuddle(Vector3 pos)
        {
            if (_cachedPuddles == null || _cachedPuddles.Length == 0) return false;
            float maxSqr = PuddleRadius * PuddleRadius;
            for (int i = 0; i < _cachedPuddles.Length; i++)
            {
                var puddle = _cachedPuddles[i];
                if (puddle == null || !puddle.isActiveAndEnabled) continue;
                Vector3 p = puddle.transform.position;
                float dx = pos.x - p.x;
                float dz = pos.z - p.z;
                if (Mathf.Abs(pos.y - p.y) <= FootContactTolerance && dx * dx + dz * dz <= maxSqr)
                {
                    return true;
                }
            }
            return false;
        }
    }
}
