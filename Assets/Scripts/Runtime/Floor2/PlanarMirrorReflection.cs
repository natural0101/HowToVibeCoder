using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace HowToVibeCoder.Floor2
{
    /// <summary>
    /// Captures the restroom from the reflected eye using an off-axis frustum through the glass.
    /// </summary>
    [ExecuteAlways] // Editor captures also need OnDisable to release their hidden camera and texture.
    [DisallowMultipleComponent]
    public sealed class PlanarMirrorReflection : MonoBehaviour
    {
        private const double StationaryRefreshSeconds = 1.0 / 30.0;
        [SerializeField] private Vector3 localNormal = Vector3.back;
        [SerializeField] private int textureSize = 512;
        [SerializeField] private float maxActiveDistance = 12f;
        [SerializeField] private float clipPlaneOffset = 0.03f;
        [SerializeField] private Color mirrorTint = new Color(0.94f, 0.96f, 0.98f, 1f);
        [SerializeField] private Material mirrorTemplateMaterial;

        private Camera _mirrorCam;
        private RenderTexture _renderTexture;
        private Material _runtimeMat;
        private Material _originalMaterial;
        private MeshRenderer _renderer;
        private bool _isRendering;
        private readonly Plane[] _frustumPlanes = new Plane[6];
        private int _excludedLayers;
        private Vector3 _lastEyeInMirrorSpace;
        private double _nextStationaryRefresh;

        public bool HasTemplateMaterial => mirrorTemplateMaterial != null;

        public void SetTemplateMaterial(Material templateMat)
        {
            mirrorTemplateMaterial = templateMat;
        }

        private void Awake()
        {
            _renderer = GetComponent<MeshRenderer>();
        }

        private void OnDisable()
        {
            CleanupResources();
        }

        private void OnDestroy()
        {
            CleanupResources();
        }

        private void LateUpdate()
        {
            if (!Application.IsPlaying(gameObject)) return;
            var mainCam = Camera.main;
            if (mainCam == null || _renderer == null || !_renderer.enabled) return;
            if ((mainCam.cullingMask & (1 << gameObject.layer)) == 0) return;
            if ((mainCam.transform.position - transform.position).sqrMagnitude > maxActiveDistance * maxActiveDistance)
                return;

            // Turning in place does not change this off-axis camera. Keep reflected animation
            // live at 30 Hz, but refresh parallax immediately when the eye moves.
            Vector3 eye = transform.InverseTransformPoint(mainCam.transform.position);
            if (Time.unscaledTimeAsDouble < _nextStationaryRefresh &&
                _renderTexture && _renderTexture.IsCreated() && eye.Equals(_lastEyeInMirrorSpace)) return;
            GeometryUtility.CalculateFrustumPlanes(mainCam, _frustumPlanes);
            if (!GeometryUtility.TestPlanesAABB(_frustumPlanes, _renderer.bounds)) return;
            RenderMirrorNow(mainCam);
        }

        /// <summary>
        /// Renders the live planar reflection from <paramref name="sourceCam"/> into this mirror's RenderTexture.
        /// Safe to call in both Play Mode and Editor batchmode screenshot capture.
        /// </summary>
        public void RenderMirrorNow(Camera sourceCam)
        {
            if (sourceCam == null || !isActiveAndEnabled || _isRendering) return;
            if (_renderer == null) _renderer = GetComponent<MeshRenderer>();
            if (_renderer == null) return;

            Vector3 planePos = transform.position;
            Vector3 planeNormal = transform.TransformDirection(localNormal).normalized;

            // Only render when the viewer is in front of the mirror plane
            float signedDist = Vector3.Dot(sourceCam.transform.position - planePos, planeNormal);
            if (signedDist <= 0.05f) return;

            Vector3 up = transform.up.normalized;
            Vector3 camRight = Vector3.Cross(up, planeNormal).normalized;
            up = Vector3.Cross(planeNormal, camRight).normalized;
            Vector3 scale = transform.lossyScale;
            float hw = Mathf.Max(0.05f, Mathf.Abs(scale.x) * 0.5f);
            float hh = Mathf.Max(0.05f, Mathf.Abs(scale.y) * 0.5f);
            if (!EnsureResources(sourceCam, camRight * hw, up * hh)) return;

            _isRendering = true;
            bool prevRendererEnabled = _renderer.enabled;
            try
            {
                // Reflected virtual eye position across the mirror plane
                Vector3 reflectedPos = sourceCam.transform.position - 2f * signedDist * planeNormal;

                // Orient virtual camera parallel to the mirror plane (looking straight out along planeNormal).
                // Because forward == planeNormal, nearClipPlane = signedDist + offset clips the wall behind
                // the mirror naturally with ZERO oblique matrix distortion!
                _mirrorCam.transform.SetPositionAndRotation(reflectedPos, Quaternion.LookRotation(planeNormal, up));

                // Vector from reflected eye to mirror center, projected onto camera basis
                Vector3 toCenter = planePos - reflectedPos;
                float d = Mathf.Max(0.05f, Vector3.Dot(toCenter, planeNormal));
                float cx = Vector3.Dot(toCenter, camRight);
                float cy = Vector3.Dot(toCenter, up);

                float near = Mathf.Max(0.05f, d + clipPlaneOffset);
                float far = near + 35f;
                float nearScale = near / d;

                float left = (cx - hw) * nearScale;
                float right = (cx + hw) * nearScale;
                float bottom = (cy - hh) * nearScale;
                float top = (cy + hh) * nearScale;

                _mirrorCam.nearClipPlane = near;
                _mirrorCam.farClipPlane = far;
                _mirrorCam.aspect = hw / hh;
                _mirrorCam.clearFlags = sourceCam.clearFlags == CameraClearFlags.Skybox
                    ? CameraClearFlags.Skybox : CameraClearFlags.SolidColor;
                _mirrorCam.backgroundColor = sourceCam.backgroundColor;

                _mirrorCam.cullingMask = sourceCam.cullingMask & ~_excludedLayers;

                // Exact off-axis perspective frustum matching the 4 corners of the mirror rectangle
                _mirrorCam.projectionMatrix = Matrix4x4.Frustum(left, right, bottom, top, near, far);

                // Hide self during mirror capture
                _renderer.enabled = false;
                _mirrorCam.targetTexture = _renderTexture;
                Vector3 eyeInMirrorSpace = transform.InverseTransformPoint(sourceCam.transform.position);
                _mirrorCam.Render();
                _lastEyeInMirrorSpace = eyeInMirrorSpace;
                _nextStationaryRefresh = Time.unscaledTimeAsDouble + StationaryRefreshSeconds;
            }
            finally
            {
                if (_mirrorCam != null) _mirrorCam.targetTexture = null;
                if (_renderer != null) _renderer.enabled = prevRendererEnabled;
                _isRendering = false;
                if (this == null || !isActiveAndEnabled) CleanupResources();
            }
        }

        private int CaptureDimension(float pixels, int current, int maxSize)
        {
            // Grow in steps; keep half a step of slack before shrinking to avoid resize churn.
            const int step = 256;
            int minimum = Mathf.Clamp(textureSize, 64, maxSize);
            int target = Mathf.Clamp(Mathf.CeilToInt(Mathf.Min(pixels, maxSize) / step) * step, minimum, maxSize);
            return target < current && pixels > current - 1.5f * step ? current : target;
        }

        private bool EnsureResources(Camera source, Vector3 halfRight, Vector3 halfUp)
        {
            int maxSize = Mathf.Min(2048, SystemInfo.maxTextureSize);
            if (maxSize < 64) return false;
            bool newMaterial = _runtimeMat == null;
            if (newMaterial)
            {
                if (mirrorTemplateMaterial != null)
                {
                    _runtimeMat = new Material(mirrorTemplateMaterial);
                }
                else
                {
                    var shader = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Texture");
                    if (shader == null) return false;
                    _runtimeMat = new Material(shader);
                }
                _runtimeMat.name = $"Mat_PlanarMirror_{name}";
                _runtimeMat.hideFlags = HideFlags.DontSave;
                if (_runtimeMat.HasProperty("_BaseColor")) _runtimeMat.SetColor("_BaseColor", mirrorTint);
            }

            // Measure the glass in source-camera pixels, including FOV, roll and oblique views.
            // Change sampling density, not the reflected eye's four-corner projection.
            Vector3 center = transform.position;
            Vector3 bl = source.WorldToScreenPoint(center - halfRight - halfUp);
            Vector3 br = source.WorldToScreenPoint(center + halfRight - halfUp);
            Vector3 tl = source.WorldToScreenPoint(center - halfRight + halfUp);
            Vector3 tr = source.WorldToScreenPoint(center + halfRight + halfUp);
            float EdgePixels(Vector3 a, Vector3 b)
            {
                if (Mathf.Min(a.z, b.z) <= source.nearClipPlane) return maxSize;
                // Nearest-end pixel density is higher than the edge average under perspective.
                float depthRatio = source.orthographic ? 1f : Mathf.Max(a.z, b.z) / Mathf.Min(a.z, b.z);
                return Vector2.Distance(a, b) * depthRatio;
            }
            int width = CaptureDimension(Mathf.Max(EdgePixels(bl, br), EdgePixels(tl, tr)),
                _renderTexture ? _renderTexture.width : 0, maxSize);
            int height = CaptureDimension(Mathf.Max(EdgePixels(bl, tl), EdgePixels(br, tr)),
                _renderTexture ? _renderTexture.height : 0, maxSize);
            if (_renderTexture == null)
            {
                _renderTexture = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32)
                {
                    name = $"RT_Mirror_{name}",
                    antiAliasing = 2,
                    filterMode = FilterMode.Bilinear,
                    wrapMode = TextureWrapMode.Clamp,
                    useMipMap = false,
                    autoGenerateMips = false,
                    hideFlags = HideFlags.DontSave
                };
            }
            else if (_renderTexture.width != width || _renderTexture.height != height)
            {
                ReleaseTextureStorage();
                _renderTexture.width = width;
                _renderTexture.height = height;
            }
            bool needsCreation = !_renderTexture.IsCreated();
            if (needsCreation && !_renderTexture.Create())
            {
                if (_renderer.sharedMaterial == _runtimeMat)
                    _renderer.sharedMaterial = _originalMaterial;
                return false;
            }

            if (_mirrorCam == null)
            {
                _excludedLayers = LayerMask.GetMask("UI", "Viewmodel");
                var camGo = new GameObject($"_MirrorCam_{name}")
                {
                    hideFlags = HideFlags.HideAndDontSave
                };
                _mirrorCam = camGo.AddComponent<Camera>();
                _mirrorCam.enabled = false;
                _mirrorCam.allowMSAA = true;
                _mirrorCam.allowHDR = true;

                var urp = _mirrorCam.GetUniversalAdditionalCameraData();
                if (urp != null)
                {
                    urp.renderShadows = false;
                    // The player's camera grades the finished mirror along with the rest of the room.
                    urp.renderPostProcessing = false;
                    urp.requiresColorOption = CameraOverrideOption.Off;
                    urp.requiresDepthOption = CameraOverrideOption.Off;
                }
            }

            if (needsCreation || newMaterial)
            {
                BindReflectionTexture("_BaseMap");
                BindReflectionTexture("_MainTex");
            }
            if (_renderer.sharedMaterial != _runtimeMat)
            {
                _originalMaterial = _renderer.sharedMaterial;
                _renderer.sharedMaterial = _runtimeMat;
            }
            return true;
        }

        private void BindReflectionTexture(string property)
        {
            if (!_runtimeMat.HasProperty(property)) return;
            _runtimeMat.SetTexture(property, _renderTexture);
            // The -Z front face of Unity Cube U=0..1 maps West->East; _mirrorCam looking South already swaps horizontal parity for mirror-reversed reflections.
            // Flip Y on top-origin APIs (D3D11) so the reflection stays right-side up.
            bool flipY = SystemInfo.graphicsUVStartsAtTop;
            _runtimeMat.SetTextureScale(property, new Vector2(1f, flipY ? -1f : 1f));
            _runtimeMat.SetTextureOffset(property, new Vector2(0f, flipY ? 1f : 0f));
        }

        private void CleanupResources()
        {
            // Camera.Render can invoke a callback that disables or destroys this mirror.
            // Its finally block detaches the target before disposing it in that case.
            if (_isRendering) return;
            if (_mirrorCam != null)
            {
                _mirrorCam.targetTexture = null;
                DestroyImmediateSafe(_mirrorCam.gameObject);
                _mirrorCam = null;
            }
            if (_runtimeMat != null)
            {
                if (_renderer != null && _renderer.sharedMaterial == _runtimeMat)
                    _renderer.sharedMaterial = _originalMaterial;
                DestroyImmediateSafe(_runtimeMat);
                _runtimeMat = null;
                _originalMaterial = null;
            }
            if (_renderTexture != null)
            {
                ReleaseTextureStorage();
                DestroyImmediateSafe(_renderTexture);
                _renderTexture = null;
            }
        }

        private void ReleaseTextureStorage()
        {
            if (RenderTexture.active == _renderTexture) RenderTexture.active = null;
            _renderTexture.Release();
        }

        private static void DestroyImmediateSafe(Object obj)
        {
            if (obj == null) return;
            if (Application.isPlaying)
                Destroy(obj);
            else
                DestroyImmediate(obj);
        }
    }
}
