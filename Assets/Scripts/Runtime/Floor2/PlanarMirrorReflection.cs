using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace HowToVibeCoder.Floor2
{
    /// <summary>
    /// Lightweight $0 URP Planar Mirror Reflection for Floor 2 restroom mirrors.
    /// Uses a dedicated secondary camera rendering to a 512x512 RenderTexture with an oblique
    /// near clip plane (positive-determinant right-handed matrix -> zero GL.invertCulling or
    /// URP Forward+ ZBinningJob issues) and horizontal UV flip (-1, 1) on the mirror surface.
    /// Only updates when the active camera is within maxActiveDistance (~12m) for zero FPS cost elsewhere.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class PlanarMirrorReflection : MonoBehaviour
    {
        [SerializeField] private Vector3 localNormal = Vector3.back;
        [SerializeField] private int textureSize = 512;
        [SerializeField] private float maxActiveDistance = 12f;
        [SerializeField] private float clipPlaneOffset = 0.04f;
        [SerializeField] private Color mirrorTint = new Color(0.92f, 0.95f, 0.97f, 1f);

        private Camera _mirrorCam;
        private RenderTexture _renderTexture;
        private Material _runtimeMat;
        private MeshRenderer _renderer;
        private bool _isRendering;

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
            if (signedDist <= 0.02f) return;

            EnsureResources();
            if (_mirrorCam == null || _renderTexture == null || _runtimeMat == null) return;

            _isRendering = true;
            bool prevRendererEnabled = _renderer.enabled;
            try
            {
                // Reflected virtual eye position across the mirror plane
                Vector3 reflectedPos = sourceCam.transform.position - 2f * signedDist * planeNormal;

                // Point the right-handed virtual camera from reflectedPos toward the mirror center
                Vector3 toCenter = planePos - reflectedPos;
                float distToCenter = Mathf.Max(0.25f, toCenter.magnitude);
                Vector3 forward = toCenter / distToCenter;

                // Keep vertical horizon aligned with mirror's up axis
                Vector3 up = transform.up;
                if (Mathf.Abs(Vector3.Dot(forward, up)) > 0.99f)
                    up = Vector3.up;

                _mirrorCam.transform.SetPositionAndRotation(reflectedPos, Quaternion.LookRotation(forward, up));

                // Compute exact physical angular coverage of the mirror rectangle from the reflected eye
                Vector3 scale = transform.lossyScale;
                float mirrorW = Mathf.Max(0.1f, Mathf.Abs(scale.x));
                float mirrorH = Mathf.Max(0.1f, Mathf.Abs(scale.y));

                _mirrorCam.aspect = mirrorW / mirrorH;
                float exactVertFov = 2f * Mathf.Atan2(mirrorH * 0.5f, distToCenter) * Mathf.Rad2Deg;
                _mirrorCam.fieldOfView = Mathf.Clamp(exactVertFov * 1.10f, 18f, 72f);
                _mirrorCam.nearClipPlane = 0.08f;
                _mirrorCam.farClipPlane = 35f;
                _mirrorCam.clearFlags = sourceCam.clearFlags;
                _mirrorCam.backgroundColor = sourceCam.backgroundColor;

                // Exclude UI layer & self so the mirror cleanly reflects world geometry
                int uiLayer = LayerMask.NameToLayer("UI");
                int mask = sourceCam.cullingMask;
                if (uiLayer >= 0) mask &= ~(1 << uiLayer);
                _mirrorCam.cullingMask = mask;

                // Standard right-handed perspective matrix with oblique near clip plane at the mirror surface
                // This cleanly clips the wall behind the mirror without inverting culling!
                _mirrorCam.ResetProjectionMatrix();
                Vector4 clipPlane = CameraSpacePlane(_mirrorCam, planePos, planeNormal, clipPlaneOffset);
                // Guard against degenerate grazing angles where oblique clipping could collapse frustum
                if (clipPlane.w < -0.05f)
                {
                    _mirrorCam.projectionMatrix = _mirrorCam.CalculateObliqueMatrix(clipPlane);
                }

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
                var shader = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Texture");
                if (shader != null)
                {
                    _runtimeMat = new Material(shader)
                    {
                        name = $"Mat_PlanarMirror_{name}",
                        hideFlags = HideFlags.DontSave
                    };
                    _runtimeMat.SetColor("_BaseColor", mirrorTint);
                    _runtimeMat.SetTexture("_BaseMap", _renderTexture);
                    // Horizontal UV flip so left-right reflection matches real mirror optics without GL.invertCulling
                    _runtimeMat.SetTextureScale("_BaseMap", new Vector2(-1f, 1f));
                    _runtimeMat.SetTextureOffset("_BaseMap", new Vector2(1f, 0f));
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

        private static Vector4 CameraSpacePlane(Camera cam, Vector3 pos, Vector3 normal, float offset)
        {
            Vector3 offsetPos = pos + normal * offset;
            Matrix4x4 m = cam.worldToCameraMatrix;
            Vector3 cPos = m.MultiplyPoint(offsetPos);
            Vector3 cNormal = m.MultiplyVector(normal).normalized;
            return new Vector4(cNormal.x, cNormal.y, cNormal.z, -Vector3.Dot(cPos, cNormal));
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
