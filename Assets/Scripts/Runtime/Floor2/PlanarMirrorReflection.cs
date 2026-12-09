using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace HowToVibeCoder.Floor2
{
    /// <summary>
    /// Lightweight $0 URP Planar Mirror Reflection for Floor 2 restroom mirrors.
    /// Uses a dedicated secondary camera rendering to a 512x512 RenderTexture with an exact
    /// off-axis frustum projection (Kooima generalized perspective) aligned parallel to the mirror plane:
    ///  - Exact 1:1 perspective-correct reflection matching the mirror edges at every distance & angle.
    ///  - Setting nearClipPlane = signedDist + clipPlaneOffset clips everything behind the mirror cleanly
    ///    with ZERO oblique matrix collapse and ZERO GL.invertCulling / URP Forward+ ZBinningJob issues.
    ///  - Only updates when the active camera is within maxActiveDistance (~12m) for zero FPS cost elsewhere.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class PlanarMirrorReflection : MonoBehaviour
    {
        [SerializeField] private Vector3 localNormal = Vector3.back;
        [SerializeField] private int textureSize = 512;
        [SerializeField] private float maxActiveDistance = 12f;
        [SerializeField] private float clipPlaneOffset = 0.03f;
        [SerializeField] private Color mirrorTint = new Color(0.94f, 0.96f, 0.98f, 1f);
        [SerializeField] private Material mirrorTemplateMaterial;

        private Camera _mirrorCam;
        private RenderTexture _renderTexture;
        private Material _runtimeMat;
        private MeshRenderer _renderer;
        private bool _isRendering;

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
            if (!Application.isPlaying) return;
            var mainCam = Camera.main;
            if (mainCam == null) return;
            if ((mainCam.transform.position - transform.position).sqrMagnitude > maxActiveDistance * maxActiveDistance)
                return;

            RenderMirrorNow(mainCam);
        }

        /// <summary>
        /// Renders the live planar reflection from <paramref name="sourceCam"/> into this mirror's RenderTexture.
        /// Safe to call in both Play Mode and Editor batchmode screenshot capture.
        /// </summary>
        public void RenderMirrorNow(Camera sourceCam)
        {
            if (sourceCam == null || _isRendering) return;
            if (_renderer == null) _renderer = GetComponent<MeshRenderer>();
            if (_renderer == null) return;

            Vector3 planePos = transform.position;
            Vector3 planeNormal = transform.TransformDirection(localNormal).normalized;

            // Only render when the viewer is in front of the mirror plane
            float signedDist = Vector3.Dot(sourceCam.transform.position - planePos, planeNormal);
            if (signedDist <= 0.05f) return;

            EnsureResources();
            if (_mirrorCam == null || _renderTexture == null || _runtimeMat == null) return;

            _isRendering = true;
            bool prevRendererEnabled = _renderer.enabled;
            try
            {
                // Reflected virtual eye position across the mirror plane
                Vector3 reflectedPos = sourceCam.transform.position - 2f * signedDist * planeNormal;

                // Orient virtual camera parallel to the mirror plane (looking straight out along planeNormal).
                // Because forward == planeNormal, nearClipPlane = signedDist + offset clips the wall behind
                // the mirror naturally with ZERO oblique matrix distortion!
                Vector3 up = transform.up.normalized;
                Vector3 camRight = Vector3.Cross(up, planeNormal).normalized;
                up = Vector3.Cross(planeNormal, camRight).normalized;

                _mirrorCam.transform.SetPositionAndRotation(reflectedPos, Quaternion.LookRotation(planeNormal, up));

                // Mirror physical half-extents in world space
                Vector3 scale = transform.lossyScale;
                float hw = Mathf.Max(0.05f, Mathf.Abs(scale.x) * 0.5f);
                float hh = Mathf.Max(0.05f, Mathf.Abs(scale.y) * 0.5f);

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
                _mirrorCam.clearFlags = sourceCam.clearFlags;
                _mirrorCam.backgroundColor = sourceCam.backgroundColor;

                // Exclude UI layer so the mirror cleanly reflects world geometry
                int uiLayer = LayerMask.NameToLayer("UI");
                int mask = sourceCam.cullingMask;
                if (uiLayer >= 0) mask &= ~(1 << uiLayer);
                _mirrorCam.cullingMask = mask;

                // Exact off-axis perspective frustum matching the 4 corners of the mirror rectangle
                _mirrorCam.projectionMatrix = Matrix4x4.Frustum(left, right, bottom, top, near, far);

                // Hide self during mirror capture
                _renderer.enabled = false;
                _mirrorCam.targetTexture = _renderTexture;
                _mirrorCam.Render();
                _mirrorCam.targetTexture = null;
            }
            finally
            {
                _renderer.enabled = prevRendererEnabled;
                _isRendering = false;
            }
        }

        private void EnsureResources()
        {
            if (_renderTexture == null || _renderTexture.width != textureSize || _renderTexture.height != textureSize)
            {
                if (_renderTexture != null)
                {
                    _renderTexture.Release();
                    DestroyImmediateSafe(_renderTexture);
                }
                _renderTexture = new RenderTexture(textureSize, textureSize, 24, RenderTextureFormat.ARGB32)
                {
                    name = $"RT_Mirror_{name}",
                    antiAliasing = 2,
                    useMipMap = false,
                    autoGenerateMips = false,
                    hideFlags = HideFlags.DontSave
                };
                _renderTexture.Create();
            }

            if (_mirrorCam == null)
            {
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
                    urp.renderPostProcessing = true;
                    urp.requiresColorOption = CameraOverrideOption.Off;
                    urp.requiresDepthOption = CameraOverrideOption.Off;
                }
            }

            if (_runtimeMat == null)
            {
                if (mirrorTemplateMaterial != null)
                {
                    _runtimeMat = new Material(mirrorTemplateMaterial)
                    {
                        name = $"Mat_PlanarMirror_{name}",
                        hideFlags = HideFlags.DontSave
                    };
                }
                else
                {
                    var shader = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Texture");
                    if (shader != null)
                    {
                        _runtimeMat = new Material(shader)
                        {
                            name = $"Mat_PlanarMirror_{name}",
                            hideFlags = HideFlags.DontSave
                        };
                    }
                }

                if (_runtimeMat != null)
                {
                    if (_runtimeMat.HasProperty("_BaseColor")) _runtimeMat.SetColor("_BaseColor", mirrorTint);
                    if (_runtimeMat.HasProperty("_BaseMap"))
                    {
                        _runtimeMat.SetTexture("_BaseMap", _renderTexture);
                        // Horizontal UV flip so left-right reflection matches real mirror optics without GL.invertCulling
                        _runtimeMat.SetTextureScale("_BaseMap", new Vector2(-1f, 1f));
                        _runtimeMat.SetTextureOffset("_BaseMap", new Vector2(1f, 0f));
                    }
                    if (_runtimeMat.HasProperty("_MainTex"))
                    {
                        _runtimeMat.SetTexture("_MainTex", _renderTexture);
                        _runtimeMat.SetTextureScale("_MainTex", new Vector2(-1f, 1f));
                        _runtimeMat.SetTextureOffset("_MainTex", new Vector2(1f, 0f));
                    }
                    _renderer.sharedMaterial = _runtimeMat;
                }
            }
            else if (_renderer.sharedMaterial != _runtimeMat)
            {
                _renderer.sharedMaterial = _runtimeMat;
            }
        }

        private void CleanupResources()
        {
            if (_mirrorCam != null)
            {
                _mirrorCam.targetTexture = null;
                DestroyImmediateSafe(_mirrorCam.gameObject);
                _mirrorCam = null;
            }
            if (_renderTexture != null)
            {
                _renderTexture.Release();
                DestroyImmediateSafe(_renderTexture);
                _renderTexture = null;
            }
            if (_runtimeMat != null)
            {
                DestroyImmediateSafe(_runtimeMat);
                _runtimeMat = null;
            }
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
