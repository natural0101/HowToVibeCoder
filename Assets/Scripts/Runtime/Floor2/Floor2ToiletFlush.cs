using HowToVibeCoder.Audio;
using HowToVibeCoder.Core;
using HowToVibeCoder.VFX;
using UnityEngine;

namespace HowToVibeCoder.Floor2
{
    /// <summary>
    /// Interactive flushable toilet inside the Floor 2 Restroom stalls.
    /// Plays flush water SFX, spawns splash VFX, animates the flush button & water pulse,
    /// and shows a witty short 90s-hero/corporate banner with a 3.5s cooldown.
    /// </summary>
    public sealed class Floor2ToiletFlush : MonoBehaviour, IInteractable
    {
        public const float FlushCooldownSeconds = 3.5f;
        private const float RefillStarts = 1.25f;
        private const float RippleStarts = 2.85f;
        private const float LatchRelease = FlushCooldownSeconds - 0.17f;

        [SerializeField] private Transform flushButton;
        [SerializeField] private Transform waterDisc;
        [SerializeField] private Vector3 splashOffset = new Vector3(0f, 0.14f, 0f);

        private double _cooldownEndsAt;
        private bool _cycling;
        private Vector3 _buttonRestLocalPos;
        private Vector3 _waterRestLocalScale, _waterRestLocalPos;
        private float _drainDepth;
        private MeshRenderer _foam;
        private MeshFilter _foamShape;
        private Mesh _swirlMesh, _rippleMesh;
        private MaterialPropertyBlock _foamTint;
        private static readonly int BaseColor = Shader.PropertyToID("_BaseColor");

        public int FlushCount { get; private set; }
        public float CooldownRemaining => Mathf.Max(0f, (float)(_cooldownEndsAt - Time.timeAsDouble));

        public void ConfigureReferences(Transform button, Transform water = null)
        {
            StopPulse();
            flushButton = button;
            waterDisc = water;
            if (isActiveAndEnabled) FitWaterline();
        }

        private void OnEnable() => FitWaterline();

        private void FitWaterline()
        {
            if (!Application.isPlaying || waterDisc == null) return;
            _drainDepth = waterDisc.localScale.x * 0.075f;
            // Older stalls use the same solid cylinder for both bowl and water.
            // Its flat cap cannot reveal a lowered surface; drain radially there.
            if (waterDisc.parent != transform || !TryGetComponent<MeshFilter>(out var bowl) ||
                !waterDisc.TryGetComponent<MeshFilter>(out var water) || water.sharedMesh == null ||
                water.sharedMesh != bowl.sharedMesh) return;
            float cap = bowl.sharedMesh.bounds.max.y;
            Vector3 position = waterDisc.localPosition;
            float waterTop = water.sharedMesh.bounds.max.y * waterDisc.localScale.y;
            float clearance = 0.06f * waterDisc.localScale.y;
            position.y = Mathf.Max(position.y, cap + clearance - waterTop);
            waterDisc.localPosition = position;
            _drainDepth = 0f;
        }

        private void OnDisable()
        {
            StopPulse();
        }

        private void OnDestroy()
        {
            if (_foam != null) Destroy(_foam.gameObject);
            if (_swirlMesh != null) Destroy(_swirlMesh);
            if (_rippleMesh != null) Destroy(_rippleMesh);
        }

        private void PrepareFoam()
        {
            if (_foam != null && _foam.transform.parent == waterDisc) return;
            if (!waterDisc.TryGetComponent<Renderer>(out var surface) || surface.sharedMaterial == null) return;
            if (_foam == null)
            {
                var foam = new GameObject("Flush foam");
                _foamShape = foam.AddComponent<MeshFilter>();
                _foam = foam.AddComponent<MeshRenderer>();
                _foamTint = new MaterialPropertyBlock();
                _foamTint.SetFloat("_Smoothness", 0.32f);
                _foam.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                _foam.receiveShadows = false;
                if (_swirlMesh == null) _swirlMesh = BuildFoamRibbon(false);
                if (_rippleMesh == null) _rippleMesh = BuildFoamRibbon(true);
            }
            _foam.transform.SetParent(waterDisc, false);
            // The baked water cylinder is two local units high; keep the foam just above its top.
            _foam.transform.localPosition = Vector3.up * 1.35f;
            _foam.gameObject.layer = waterDisc.gameObject.layer;
            _foam.sharedMaterial = surface.sharedMaterial;
            _foam.sortingOrder = surface.sortingOrder + 1;
            _foam.enabled = false;
        }

        private static Mesh BuildFoamRibbon(bool ripple)
        {
            const int segments = 48;
            var vertices = new Vector3[(segments + 1) * 2];
            var indices = new int[segments * 6];
            for (int i = 0; i <= segments; i++)
            {
                float u = i / (float)segments;
                float angle = u * Mathf.PI * (ripple ? 1.85f : 2.7f);
                float radius = ripple ? 0.36f : Mathf.Lerp(0.42f, 0.045f, u);
                var radial = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
                float halfWidth = (ripple ? 0.006f : 0.015f) * Mathf.Lerp(0.06f, 1f, Mathf.Sin(Mathf.PI * u));
                int inner = i * 2;
                vertices[inner] = radial * (radius - halfWidth);
                vertices[inner + 1] = radial * (radius + halfWidth);
                if (i == segments) continue;
                int first = i * 6;
                indices[first] = inner;
                indices[first + 1] = inner + 2;
                indices[first + 2] = inner + 1;
                indices[first + 3] = inner + 1;
                indices[first + 4] = inner + 2;
                indices[first + 5] = inner + 3;
            }
            var mesh = new Mesh { name = ripple ? "Refill ripple" : "Drain foam", vertices = vertices, triangles = indices };
            mesh.RecalculateNormals();
            mesh.UploadMeshData(true);
            return mesh;
        }

        private void StopPulse(bool tankReady = false)
        {
            if (!_cycling) return;
            _cycling = false;
            if (_foam != null) _foam.enabled = false;
            if (flushButton != null)
            {
                flushButton.localPosition = _buttonRestLocalPos;
                if (tankReady) StudioAudioSystem.Instance?.PlaySfxAtPoint("ui_click", flushButton.position, 0.24f, 0.85f);
            }
            if (waterDisc != null)
            {
                waterDisc.localScale = _waterRestLocalScale;
                waterDisc.localPosition = _waterRestLocalPos;
            }
        }

        private void Update()
        {
            if (!_cycling || Time.deltaTime <= 0f) return;
            float remaining = CooldownRemaining;
            if (remaining <= 0f)
            {
                StopPulse(tankReady: true);
                return;
            }
            AnimateFlush(FlushCooldownSeconds - remaining);
        }

        private void AnimateFlush(float elapsed)
        {
            if (flushButton != null)
            {
                float travel = Mathf.SmoothStep(-0.013f, -0.006f, Mathf.InverseLerp(0.12f, 0.32f, elapsed));
                if (elapsed >= LatchRelease)
                {
                    float release = Mathf.InverseLerp(LatchRelease, FlushCooldownSeconds, elapsed);
                    travel = Mathf.SmoothStep(-0.006f, 0f, release)
                        + 0.0045f * Mathf.Sin(Mathf.PI * release);
                }
                flushButton.localPosition = _buttonRestLocalPos + Vector3.up * travel;
            }
            if (waterDisc == null) return;

            float drain = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.08f, RefillStarts, elapsed));
            float refill = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(RefillStarts, LatchRelease, elapsed));
            float drawdown = drain * (1f - refill);
            float scale = 1f - 0.19f * drawdown;
            waterDisc.localScale = new Vector3(_waterRestLocalScale.x * scale, _waterRestLocalScale.y, _waterRestLocalScale.z * scale);
            waterDisc.localPosition = _waterRestLocalPos + Vector3.down * (_drainDepth * drawdown);

            if (_foam == null || _foam.transform.parent != waterDisc) return;
            bool ripple = elapsed >= RippleStarts;
            float turn, radius, opacity;
            if (ripple)
            {
                float t = Mathf.InverseLerp(RippleStarts, FlushCooldownSeconds, elapsed);
                turn = 0f;
                radius = Mathf.SmoothStep(0.17f, 1.06f, t);
                opacity = 0.60f * Mathf.Sin(t * Mathf.PI);
            }
            else
            {
                float t = Mathf.InverseLerp(0f, RefillStarts + 0.25f, elapsed);
                turn = Mathf.SmoothStep(0f, 510f, t);
                radius = Mathf.Lerp(1f, 0.32f, drain);
                opacity = Mathf.SmoothStep(0f, 1f, elapsed / 0.09f)
                    * Mathf.SmoothStep(1f, 0f, Mathf.InverseLerp(0.80f, 1f, t));
            }
            _foam.enabled = opacity > 0.01f;
            if (!_foam.enabled) return;
            var shape = ripple ? _rippleMesh : _swirlMesh;
            if (_foamShape.sharedMesh != shape) _foamShape.sharedMesh = shape;
            _foam.transform.localRotation = Quaternion.AngleAxis(turn, Vector3.up);
            _foam.transform.localScale = Vector3.one * radius;
            _foamTint.SetColor(BaseColor, new Color(0.86f, 0.96f, 1f, opacity));
            _foam.SetPropertyBlock(_foamTint);
        }

        public bool CanInteract()
        {
            if (TryGetComponent<Floor2ClaudeCrabToilet>(out var crabToilet) && crabToilet.IsEncounterOwningToilet())
                return crabToilet.CanHandlePlunge() && enabled && gameObject.activeInHierarchy && (GameStateManager.Instance == null || GameStateManager.Instance.CurrentScreen == GameScreen.Playing);
            if (!enabled || !gameObject.activeInHierarchy || CooldownRemaining > 0f) return false;
            var gsm = GameStateManager.Instance;
            return gsm == null || gsm.CurrentScreen == GameScreen.Playing;
        }

        public string GetPromptText()
        {
            if (TryGetComponent<Floor2ClaudeCrabToilet>(out var crabToilet) && crabToilet.CanShowPlungePrompt())
                return crabToilet.GetPlungePrompt();
            return LocalizationDB.T(
                "[E] Смыть унитаз",
                "[E] Flush toilet",
                "[E] 冲马桶");
        }

        public void Interact(GameObject interactor)
        {
            if (TryGetComponent<Floor2ClaudeCrabToilet>(out var crabToilet) && crabToilet.IsEncounterOwningToilet())
            {
                if (crabToilet.CanHandlePlunge() && CanInteract())
                    crabToilet.TriggerNextPump(waterDisc);
                return;
            }
            if (!CanInteract()) return;

            StopPulse(tankReady: true); // Input may arrive on the first ready frame before our Update.
            if (flushButton != null)
                _buttonRestLocalPos = flushButton.localPosition;
            if (waterDisc != null)
            {
                _waterRestLocalScale = waterDisc.localScale;
                _waterRestLocalPos = waterDisc.localPosition;
                if (Application.isPlaying) PrepareFoam();
            }
            _cooldownEndsAt = Time.timeAsDouble + FlushCooldownSeconds;
            _cycling = true;
            FlushCount++;
            AnimateFlush(0f);

            Vector3 splashPos = waterDisc != null ? waterDisc.position : transform.position + splashOffset;
            StudioAudioSystem.Instance?.PlaySfx("toilet_flush", 0.9f);
            CombatJuiceVFX.Instance?.SpawnWaterSplash(splashPos, Vector3.up);

            GameStateManager.Instance?.RequestBanner(
                LocalizationDB.T(
                    "Смыв работает. Хоть что-то в этом офисе не на вайбкоде.",
                    "Flush works. At least something in this office isn't vibe-coded.",
                    "冲水正常。这办公室里总算有样东西不是靠氛围编程写的。"),
                FlushCooldownSeconds);
        }
    }
}
