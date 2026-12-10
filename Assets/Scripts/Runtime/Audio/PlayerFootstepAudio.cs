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

        private static FootstepAttachWatcher _watcher;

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
        private enum Surface { HardFloor, Carpet, PorcelainTile, MetalStair, Water }
        private readonly List<(MeshRenderer renderer, Surface finish)> _floorFinishes = new();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void AutoBootstrap()
        {
            // Play Mode can start again without a domain reload.
            SceneManager.sceneLoaded -= HandleSceneLoaded;
            SceneManager.sceneLoaded += HandleSceneLoaded;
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
                if (_watcher != null)
                {
                    Destroy(_watcher.gameObject);
                    _watcher = null;
                }
                return;
            }

            // HideAndDontSave objects are excluded from FindFirstObjectByType.
            if (_watcher == null)
            {
                var watcher = new GameObject("PlayerFootstepBootstrapWatcher");
                watcher.hideFlags = HideFlags.HideAndDontSave;
                DontDestroyOnLoad(watcher);
                _watcher = watcher.AddComponent<FootstepAttachWatcher>();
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

                TryAttachToPlayer();
            }
        }

        private void Awake()
        {
            _player = GetComponent<PlayerFPSController>();
            _cc = GetComponent<CharacterController>();
            // Rugs and porcelain slabs share a structural floor collider underneath.
            foreach (var surface in FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None))
            {
                if (surface.gameObject.scene != gameObject.scene) continue;
                Vector3 size = surface.bounds.size;
                if (size.y > 0.1f || size.x < 0.5f || size.z < 0.5f) continue;
                var material = surface.sharedMaterial;
                if (material == null) continue;
                Surface finish;
                switch (material.name)
                {
                    case "office_carpet_modular":
                    case "PBR_OfficeCarpet":
                    case "PBR_CorridorRunner":
                    case "PBR_MeetingRug":
                    case "PBR_RugWeave":
                        finish = Surface.Carpet;
                        break;
                    case "PBR_FloorTile":
                    case "PBR_KitchenTile":
                    case "PBR_CeramicTileWhite":
                        finish = Surface.PorcelainTile;
                        break;
                    default:
                        continue;
                }
                _floorFinishes.Add((surface, finish));
            }
        }

        private void Update()
        {
            StudioAudioSystem.EnforceReviewSilence();
            var gsm = GameStateManager.Instance;
            if (AudioListener.volume <= 0f || AudioListener.pause || gsm == null || gsm.CurrentScreen != GameScreen.Playing)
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

            Surface finish = GetFootSurface(pos);
            string clipName = _stepParity == 0 ? "footstep_marble_1" : "footstep_marble_2";
            switch (finish)
            {
                case Surface.Water:
                    clipName = "footstep_water";
                    break;
                case Surface.Carpet:
                    clipName = _stepParity == 0 ? "footstep_carpet_1" : "footstep_carpet_2";
                    vol *= 0.84f;
                    break;
                case Surface.PorcelainTile:
                    pitch *= 1.14f;
                    break;
                case Surface.MetalStair:
                    // This clip is the bundled metal impact recording; tuck its ring under the sole.
                    audio.PlaySfx("boss_impact", vol * 0.36f, pitch * 1.24f);
                    break;
            }
            audio.PlaySfx(clipName, vol, pitch);
        }

        private Surface GetFootSurface(Vector3 feet)
        {
            if (IsNearWaterPuddle(feet)) return Surface.Water;

            // F4 has individual metal tread colliders; F1's smooth stair ramps are concrete.
            if (Physics.Raycast(feet + Vector3.up * 0.24f, Vector3.down, out var hit, 0.50f,
                    Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) &&
                hit.collider.name == "BalconyStairTread")
                return Surface.MetalStair;

            Surface finish = Surface.HardFloor;
            float highest = float.NegativeInfinity;
            foreach (var (surface, candidate) in _floorFinishes)
            {
                if (surface == null || !surface.enabled || !surface.gameObject.activeInHierarchy) continue;
                float top = surface.bounds.max.y;
                if (top < highest || Mathf.Abs(feet.y - top) > FootContactTolerance) continue;
                Vector3 local = surface.transform.InverseTransformPoint(feet);
                Bounds footprint = surface.localBounds;
                if (local.x < footprint.min.x || local.x > footprint.max.x ||
                    local.z < footprint.min.z || local.z > footprint.max.z) continue;
                // Prefer the rug even when the baked tile beneath it has a coplanar top.
                if (top == highest && finish == Surface.Carpet) continue;
                highest = top;
                finish = candidate;
            }
            return finish;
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
