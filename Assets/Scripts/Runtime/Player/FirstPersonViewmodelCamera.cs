using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace HowToVibeCoder.Player
{
    /// <summary>Keeps hand framing independent of world FOV and lowers the weapon near solid surfaces.</summary>
    [DefaultExecutionOrder(1000)]
    public sealed class FirstPersonViewmodelCamera : MonoBehaviour
    {
        public const string LayerName = "Viewmodel";
        public const float ViewmodelFov = 74f;
        const float ClearGraceSeconds = .06f;
        const uint WeaponRimLayer = 1u << 7; // URP Light Layer 7, separate from the camera culling layer.
        public Camera OverlayCamera { get; private set; }
        internal Transform HandAnchor => _anchor;
        public float ObstructionWeight { get; private set; }
        readonly RaycastHit[] _hits = new RaycastHit[24];
        readonly Collider[] _overlaps = new Collider[24];
        readonly List<Renderer> _taggedForRim = new List<Renderer>();
        Light _weaponRim;
        Camera _world;
        Transform _anchor, _presentation, _owner;
        List<Camera> _cameraStack;
        int _layerMask, _originalLayerBit;
        float _clearGraceRemaining;
        bool _wasVisible;

        public void Initialize(Camera world, Transform anchor, Transform owner)
        {
            if (OverlayCamera || !world || !anchor || !owner) return;
            int layer = LayerMask.NameToLayer(LayerName);
            if (layer < 0) throw new InvalidOperationException("The Viewmodel layer must be configured before building the player.");
            var worldData = world.GetUniversalAdditionalCameraData();
            if (worldData.renderType != CameraRenderType.Base || worldData.scriptableRenderer == null) return;
            _cameraStack = worldData.cameraStack;
            if (_cameraStack == null) return;
            _world = world; _anchor = anchor; _owner = owner; _layerMask = 1 << layer;
            _originalLayerBit = world.cullingMask & _layerMask;
            var cameraObject = new GameObject("FirstPersonOverlayCamera");
            cameraObject.transform.SetParent(world.transform, false);
            OverlayCamera = cameraObject.AddComponent<Camera>();
            OverlayCamera.fieldOfView = ViewmodelFov;
            OverlayCamera.nearClipPlane = .01f;
            OverlayCamera.farClipPlane = 5f;
            OverlayCamera.clearFlags = CameraClearFlags.Depth;
            OverlayCamera.cullingMask = _layerMask;
            OverlayCamera.allowHDR = world.allowHDR;
            OverlayCamera.allowMSAA = world.allowMSAA;
            OverlayCamera.useOcclusionCulling = false;
            var data = OverlayCamera.GetUniversalAdditionalCameraData();
            // The overlay clears depth. Its occlusion radius is measured in
            // finger widths, not furniture widths. Never edit the world's
            // renderer for a frame: other cameras can render in between.
            if (UniversalRenderPipeline.asset is { } pipeline)
            {
                var passes = pipeline.rendererDataList;
                for (int i = 0; i < passes.Length; i++)
                {
                    if (!passes[i] || passes[i].name != "PC_Hands") continue;
                    data.SetRenderer(i);
                    break;
                }
            }
            data.renderType = CameraRenderType.Overlay;
            data.renderShadows = false;
            data.renderPostProcessing = false;
            _cameraStack.Add(OverlayCamera);
            world.cullingMask &= ~_layerMask;
            _presentation = new GameObject("ViewmodelWallAvoidance").transform;
            _presentation.SetParent(world.transform, false);
            anchor.SetParent(_presentation, false);
            foreach (Transform child in anchor.GetComponentsInChildren<Transform>(true)) child.gameObject.layer = layer;
            if (UniversalRenderPipeline.asset is { useRenderingLayers: true })
                CreateWeaponRim(layer);
            UpdatePresentation(0f, snap: true);
        }

        void CreateWeaponRim(int layer)
        {
            RegisterRimReceivers("VM_Belt", "weapon_belt_90s");
            RegisterRimReceivers("VM_MicroUzi", "weapon_uzi_90s");
            RegisterRimReceivers("VM_SawedOff", "weapon_shotgun_90s");
            RegisterRimReceivers("VM_CaptureNet", "weapon_net_90s");
            var source = new GameObject("WeaponEdgeLight");
            source.layer = layer;
            source.transform.SetParent(OverlayCamera.transform, false);
            // Above and beyond the grip: catch brass, barrel bevels and hoop wire
            // without lifting the front face against an already bright corridor.
            source.transform.localPosition = new Vector3(-.25f, .20f, .94f);
            _weaponRim = source.AddComponent<Light>();
            _weaponRim.type = LightType.Point;
            _weaponRim.shadows = LightShadows.None;
            _weaponRim.color = new Color(.95f, .97f, 1f);
            _weaponRim.intensity = .55f;
            _weaponRim.range = 1.65f;
            _weaponRim.cullingMask = _layerMask;
            _weaponRim.GetUniversalAdditionalLightData().renderingLayers = WeaponRimLayer;
        }

        void RegisterRimReceivers(string slotName, string modelName)
        {
            var slot = _anchor.Find(slotName);
            if (!slot) return;
            var model = slot.Find(modelName) ?? slot.Find("WeaponBody");
            if (!model) return;
            foreach (var renderer in model.GetComponentsInChildren<MeshRenderer>(true))
            {
                if ((renderer.renderingLayerMask & WeaponRimLayer) != 0) continue;
                renderer.renderingLayerMask |= WeaponRimLayer;
                _taggedForRim.Add(renderer);
            }
        }

        bool IsWorldSurface(Collider collider) => collider && !collider.transform.IsChildOf(_owner);
        float FindObstruction()
        {
            var origin = _world.transform.position;
            var forward = _world.transform.forward;
            int mask = Physics.DefaultRaycastLayers & ~_layerMask;
            int overlaps = Physics.OverlapSphereNonAlloc(origin + forward * .10f, .10f, _overlaps, mask, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < overlaps; i++) if (IsWorldSurface(_overlaps[i])) return 1f;
            int count = Physics.SphereCastNonAlloc(origin, .09f, forward, _hits, .65f, mask, QueryTriggerInteraction.Ignore);
            float nearest = .65f;
            for (int i = 0; i < count; i++) if (IsWorldSurface(_hits[i].collider)) nearest = Mathf.Min(nearest, _hits[i].distance);
            return Mathf.SmoothStep(0f, 1f, (.65f - nearest) / .55f);
        }

        internal void ResetForRelocation()
        {
            if (isActiveAndEnabled) UpdatePresentation(0f, snap: true);
        }

        bool SyncOverlayViewport()
        {
            if (!_world || !_world.isActiveAndEnabled) return false;
            int width = _world.pixelWidth, height = _world.pixelHeight;
            if (width <= 0 || height <= 0) return false;
            OverlayCamera.targetDisplay = _world.targetDisplay;
            OverlayCamera.rect = _world.rect;
            OverlayCamera.aspect = (float)width / height;
            OverlayCamera.fieldOfView = ViewmodelFov;
            return true;
        }

        void LateUpdate() => UpdatePresentation(Time.unscaledDeltaTime);
        void UpdatePresentation(float dt, bool snap = false)
        {
            if (!OverlayCamera) return;
            bool visible = _owner && _presentation && _anchor && _anchor.gameObject.activeInHierarchy && SyncOverlayViewport();
            // The lift restores Camera.enabled itself; it isn't a record of the last clearance sample.
            bool wasVisible = _wasVisible && OverlayCamera.enabled;
            _wasVisible = visible;
            OverlayCamera.enabled = visible;
            if (_weaponRim) _weaponRim.enabled = visible;
            if (!_presentation) return;
            float target = visible ? FindObstruction() : 0f;
            // A new view starts at its measured clearance, not the pose from the last screen.
            if (!visible || !wasVisible || snap)
            {
                ObstructionWeight = target;
                _clearGraceRemaining = target > 0f ? ClearGraceSeconds : 0f;
            }
            else if (dt > 0f)
            {
                // A single missed cast at a door jamb shouldn't swing the hands back out.
                if (target > 0f)
                    _clearGraceRemaining = ClearGraceSeconds;
                else
                {
                    float held = Mathf.Min(dt, _clearGraceRemaining);
                    _clearGraceRemaining -= held;
                    dt -= held;
                }
                float rate = target > ObstructionWeight ? 22f : 12f;
                ObstructionWeight = Mathf.Lerp(ObstructionWeight, target, 1f - Mathf.Exp(-rate * dt));
            }
            // Pivot about the grip instead of swinging the entire forearm around the camera.
            var grip = new Vector3(.18f, -.15f, .62f);
            var rotation = Quaternion.Euler(12f * ObstructionWeight, -20f * ObstructionWeight, 6f * ObstructionWeight);
            _presentation.localRotation = rotation;
            _presentation.localPosition = grip - rotation * grip + new Vector3(-.03f, -.025f, -.12f) * ObstructionWeight;
        }

        void OnDisable()
        {
            _wasVisible = false;
            if (OverlayCamera) OverlayCamera.enabled = false;
            if (_weaponRim) _weaponRim.enabled = false;
        }
        void OnDestroy()
        {
            _cameraStack?.Remove(OverlayCamera);
            foreach (var receiver in _taggedForRim)
                if (receiver) receiver.renderingLayerMask &= ~WeaponRimLayer;
            if (_world) _world.cullingMask = (_world.cullingMask & ~_layerMask) | _originalLayerBit;
            if (OverlayCamera) Destroy(OverlayCamera.gameObject);
        }
    }
}
