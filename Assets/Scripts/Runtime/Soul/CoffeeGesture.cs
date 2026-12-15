using System.Collections.Generic;
using HowToVibeCoder.Core;
using HowToVibeCoder.Player;
using UnityEngine;
using UnityEngine.Rendering;

namespace HowToVibeCoder.Soul
{
    // One arm for both a quick sip and a toast. Runs after camera framing
    // and after the normal first-person hands have reached their final pose.
    [DefaultExecutionOrder(1101)]
    public sealed class CoffeeGesture : MonoBehaviour
    {
        const float DrinkDuration = 1.11f;
        const float SaluteDuration = SatirePointerAndRitual.MugSaluteDuration;
        static readonly Vector3 Below = new Vector3(-.265f,-.492f,.413f);
        static readonly Quaternion Away = Quaternion.Euler(12f,19f,9f);

        sealed class Cuff
        {
            public Renderer source, copy;
            public int slots;
            public bool muted;
        }

        readonly List<Cuff> cuffs = new List<Cuff>();
        readonly List<Material> skin = new List<Material>();
        MaterialPropertyBlock tint;
        Camera view;
        Transform anchor;
        PlayerFPSController owner;
        CoffeeVessel cup;
        GameObject hand;
        Mesh wrist;
        bool sip;
        float age, duration, blendTime, startPhase, stowed, startStow, swallowed, startSwallow;
        float steamTime, tilt, startTilt, clink, startClink;
        readonly List<Renderer> hidden = new List<Renderer>();
        Vector3 lastEye, offset, rate;
        float lastYaw, lastPitch;
        Vector3 start;
        Quaternion startRotation;

        internal bool Build(PlayerFPSController player, Camera camera, Transform original, Material[] materials)
        {
            owner = player;
            view = camera;
            anchor = original;
            tint = new MaterialPropertyBlock();
            // The authored left hand has the correct five-finger opening,
            // matching shirt cuff, watch and jacket. No change to its source.
            var model = RuntimeModelLoader.TryInstantiateModel("Weapons","fps_hands_flipoff",transform);
            if (!model) return false;
            foreach (Transform child in model.GetComponentsInChildren<Transform>(true))
                if (child.name == "Left") { hand = child.gameObject; break; }
            if (!hand) return false;
            cup = new CoffeeVessel(transform,materials);
            if (hand != model)
            {
                hand.transform.SetParent(transform,false);
                model.SetActive(false);
            }
            hand.name = "CupLeft";
            hand.transform.SetLocalPositionAndRotation(new Vector3(-.0763917f,.3233629f,-.6656694f),
                new Quaternion(.03962105f,-.10640220f,-.07025163f,.99104665f));
            hand.transform.localScale = Vector3.one;
            hand.SetActive(true);
            foreach (var collider in hand.GetComponentsInChildren<Collider>(true)) Destroy(collider);
            FitWrist(hand.GetComponentInChildren<MeshRenderer>(true));
            var shader = Resources.Load<Shader>("FpsSkin");
            foreach (var part in hand.GetComponentsInChildren<Renderer>(true))
            {
                part.shadowCastingMode = ShadowCastingMode.Off;
                if (!shader) continue;
                var mats = part.sharedMaterials;
                for (int i=0;i<mats.Length;++i)
                {
                    var src = mats[i];
                    if (!src || !(src.name.Contains("skin") || src.name.Contains("nail"))) continue;
                    Material instance = new Material(shader) {name = src.name};
                    if (src.HasProperty("baseColorTexture"))
                        instance.SetTexture("baseColorTexture",src.GetTexture("baseColorTexture"));
                    skin.Add(instance);
                    mats[i] = instance;
                }
                part.sharedMaterials = mats;
            }
            if (!anchor) return true;
            foreach (Transform slot in anchor)
            {
                if (!slot.name.StartsWith("VM_",System.StringComparison.Ordinal)) continue;
                foreach (Transform pair in slot)
                {
                    if (!pair.name.StartsWith("fps_hands_",System.StringComparison.Ordinal)) continue;
                    foreach (var node in pair.GetComponentsInChildren<Transform>(true))
                    {
                        if (node.name != "Left") continue;
                        foreach (var part in node.GetComponentsInChildren<Renderer>(true))
                            cuffs.Add(new Cuff {source=part});
                    }
                }
            }
            return true;
        }

        // Match the arm to the inside of its watchband, not the camera.
        // The turning wrist used to show a gap under the watch and break
        // through the ivory cuff. Only this instance's wrist is fitted.
        void FitWrist(MeshRenderer draw)
        {
            if (!draw || !draw.TryGetComponent<MeshFilter>(out var filter)) return;
            Mesh source = filter.sharedMesh;
            if (!source || !source.isReadable || source.subMeshCount == 0) return;
            var materials = draw.sharedMaterials;
            int index = System.Array.FindIndex(materials,m => m && m.name.Contains("fps_skin"));
            if (index < 0 || index >= source.subMeshCount) return;

            var pivot = new Vector3(.111759f,-.271424f,.592659f);
            var axis = Quaternion.LookRotation(new Vector3(.28387f,.18138f,.94155f),new Vector3(-.16108f,.97701f,-.13964f));
            var inv = Quaternion.Inverse(axis);
            var vertices = source.vertices;
            foreach (int i in new HashSet<int>(source.GetIndices(index)))
            {
                var point = inv * (vertices[i] - pivot);
                if (point.z >= .042f) continue;
                float center = Mathf.Clamp(.00705f - .136f*point.z,.005f,.00835f);
                var radius = new Vector2((point.x-center)/.0176f,(point.y+.00075f)/.0224f);
                radius /= Mathf.Max(.7f,radius.magnitude);
                var fitted = new Vector3(radius.x*.0243f,radius.y*.03155f,point.z);
                vertices[i] = pivot + axis * Vector3.Lerp(fitted,point,Ramp(.009f,.042f,point.z));
            }
            wrist = Instantiate(source);
            wrist.name = "Sleeve fit";
            wrist.vertices = vertices;
            wrist.RecalculateNormals();
            wrist.RecalculateBounds();
            filter.sharedMesh = wrist;
        }

        void Recolor(GameAppearance appearance)
        {
            if (hand) appearance.ApplyMaterialsToFpsHands(hand);
        }

        void OnEnable()
        {
            GameAppearance.OnAppearanceChanged += Recolor;
            Recolor(GameAppearance.Current);
        }

        void ReleaseHands()
        {
            foreach (var cuff in cuffs)
            {
                if (cuff.copy) cuff.copy.enabled = false;
                if (cuff.source && cuff.muted) cuff.source.forceRenderingOff = false;
                cuff.muted = false;
            }
        }

        // A paused fallback view can still be rendering the world. Mask
        // just our own meshes, without re-enabling a disabled steam curl.
        void Unmask()
        {
            foreach (var draw in hidden) if (draw) draw.forceRenderingOff = false;
            hidden.Clear();
        }

        void OnDisable()
        {
            GameAppearance.OnAppearanceChanged -= Recolor;
            Unmask();
            ReleaseHands();
        }

        void OnDestroy()
        {
            cup?.Release();
            if (wrist) Destroy(wrist);
            foreach (var material in skin) if (material) Destroy(material);
        }

        // Ease the free hand under the frame. Never displace the real hand:
        // other poses read it to solve their own camera-space clearance.
        float LowerEdge(Renderer src)
        {
            // In camera space the bottom plane is y = -z*tan(halfFov).
            // Project the whole oriented bounds on its normal, including
            // the part of the forearm that is nearer than the knuckles.
            var bounds = src.localBounds;
            Matrix4x4 toView = view.transform.worldToLocalMatrix * src.localToWorldMatrix;
            float tan = Mathf.Tan(view.fieldOfView * Mathf.Deg2Rad * .5f);
            Vector4 row = toView.GetRow(1) + tan * toView.GetRow(2);
            float limit = Vector3.Dot(row,bounds.center) + row.w;
            var axes = new Vector3(Mathf.Abs(row.x),Mathf.Abs(row.y),Mathf.Abs(row.z));
            return Mathf.Max(.225f, limit + Vector3.Dot(axes,bounds.extents) + .012f);
        }

        void Stow(float amount)
        {
            stowed = amount;
            if (amount <= 0f) { ReleaseHands(); return; }
            foreach (var cuff in cuffs)
            {
                var src = cuff.source;
                if (cuff.copy) cuff.copy.enabled = false;
                if (!src || !src.enabled || !src.gameObject.activeInHierarchy) continue;
                if (!cuff.muted)
                {
                    if (src.forceRenderingOff) continue;
                    src.forceRenderingOff = true;
                    cuff.muted = true;
                }
                if (amount >= 1f) continue;
                if (!cuff.copy)
                {
                    if (!src.TryGetComponent<MeshFilter>(out var filter) || !filter.sharedMesh) continue;
                    var obj = new GameObject("ReturningCuff") {layer = gameObject.layer};
                    obj.transform.SetParent(transform,false);
                    obj.AddComponent<MeshFilter>().sharedMesh = filter.sharedMesh;
                    cuff.copy = obj.AddComponent<MeshRenderer>();
                    var materials = src.sharedMaterials;
                    cuff.copy.sharedMaterials = materials;
                    cuff.copy.renderingLayerMask = src.renderingLayerMask;
                    cuff.copy.shadowCastingMode = ShadowCastingMode.Off;
                    cuff.slots = materials.Length;
                }
                var draw = cuff.copy;
                draw.enabled = true;
                draw.transform.SetPositionAndRotation(src.transform.position - view.transform.up*(LowerEdge(src)*amount),src.transform.rotation);
                draw.transform.localScale = src.transform.lossyScale;
                for (int i=0;i<cuff.slots;++i)
                {
                    src.GetPropertyBlock(tint,i);
                    draw.SetPropertyBlock(tint,i);
                }
            }
        }

        internal void Begin(bool drink)
        {
            bool active = gameObject.activeSelf;
            if (active && sip && !drink) return;
            // Repeated hotkeys blend from the current wrist pose; they don't
            // schedule or repeat any item, dialogue, sound or stat effects.
            start = active ? transform.localPosition : Below;
            startRotation = active ? transform.localRotation : Away;
            blendTime = active ? .21f : 0f;
            startStow = active ? stowed : 0f;
            startSwallow = active ? swallowed : 0f;
            startTilt = active ? tilt : 0f;
            startClink = active ? clink : 0f;
            startPhase = active ? .245f : 0f;
            if (!active)
            {
                steamTime = 0f;
                lastEye = view.transform.position;
                lastPitch = owner.CurrentPitch;
                lastYaw = owner.CurrentYaw;
                offset = rate = Vector3.zero;
            }
            age = 0f;
            sip = drink;
            duration = sip ? DrinkDuration : SaluteDuration;
            transform.SetLocalPositionAndRotation(start,startRotation);
            gameObject.SetActive(true);
        }

        static float Ramp(float a,float b,float t)
        {
            float x = Mathf.InverseLerp(a,b,t);
            return x*x*(3f-2f*x);
        }
        static float Pulse(float a,float b,float c,float t) => Ramp(a,b,t)*(1f-Ramp(b,c,t));

        // Carry inertia relative to this camera. The cup follows footsteps
        // and changes of direction without an independent looping walk cycle.
        void Carry(ref Vector3 local, ref Quaternion attitude, float weight, float drink, float dt)
        {
            Vector3 eye = view.transform.position;
            float yaw = owner.CurrentYaw;
            float pitch = owner.CurrentPitch;
            if (dt > 0f)
            {
                var delta = eye - lastEye;
                var velocity = owner.transform.InverseTransformDirection(delta) / dt;
                float turn = Mathf.Clamp(Mathf.DeltaAngle(lastYaw,yaw)/dt,-220f,220f);
                float look = Mathf.Clamp(Mathf.DeltaAngle(lastPitch,pitch)/dt,-140f,140f);
                var target = new Vector3(
                    -.0035f*velocity.x - .000082f*turn,
                    -.012f*velocity.y + .00008f*look,
                    -.0024f*velocity.z);
                if (delta.sqrMagnitude > 1f) { offset = rate = target = Vector3.zero; }
                offset = Vector3.SmoothDamp(offset,Vector3.ClampMagnitude(target,.032f),ref rate,.094f,.52f,dt);
                lastEye = eye;
                lastYaw = yaw;
                lastPitch = pitch;
            }
            float carry = weight * (1f - .95f*drink);
            local += carry * offset;
            attitude = Quaternion.Euler(145f*offset.y*carry,112f*offset.x*carry,165f*offset.x*carry) * attitude;
        }

        void LateUpdate()
        {
            var game = GameStateManager.Instance;
            if (!game || !view || !owner || owner.IsDowned || age >= duration)
            {
                gameObject.SetActive(false);
                return;
            }
            if (game.CurrentScreen != GameScreen.Playing || !owner.isActiveAndEnabled || !view.isActiveAndEnabled ||
                (anchor && !anchor.gameObject.activeInHierarchy) || Floor2.VibeCodePromptSystem.IsModalOpen)
            {
                if (Time.timeScale > 0f) gameObject.SetActive(false);
                else
                {
                    ReleaseHands();
                    if (hidden.Count == 0 && view.isActiveAndEnabled)
                    {
                        foreach (var draw in GetComponentsInChildren<Renderer>(true))
                        {
                            if (draw.forceRenderingOff) continue;
                            draw.forceRenderingOff = true;
                            hidden.Add(draw);
                        }
                    }
                }
                return;
            }

            if (hidden.Count != 0) Unmask();
            float dt = Time.deltaTime;
            float t = Mathf.Lerp(startPhase,1f,age/duration);
            float raise = Ramp(0f,.278f,t) * (1f-Ramp(.62f,1f,t));
            float touch = sip ? 0f : Pulse(.112f,.238f,.391f,t);
            float life = sip ? 0f : Pulse(.31f,.49f,.69f,t);
            float drink = sip ? Ramp(.183f,.445f,t) * (1f-Ramp(.54f,.795f,t)) : 0f;
            float swallow = sip ? Ramp(.432f,.588f,t) : 0f;
            float settle = sip ? Pulse(.442f,.519f,.612f,t) : 0f;
            Vector3 lifted = sip ? new Vector3(-.101f,-.156f,.32f) : new Vector3(-.19f,-.111f,.417f);
            Vector3 local = Vector3.Lerp(Below,lifted,raise);
            local += new Vector3(-.023f,.005f,-.017f)*Pulse(.042f,.138f,.25f,t) +
                new Vector3(.026f,.032f,.05f)*touch + new Vector3(-.003f,.006f,-.009f)*life;
            local = Vector3.Lerp(local,new Vector3(-.013f,-.114f,.144f),drink);
            local.y -= .004f*settle;
            Quaternion attitude = Quaternion.Euler(
                Mathf.Lerp(12f,sip ? -22f : -24f,raise) - 4f*touch - 2f*life,
                Mathf.Lerp(19f,sip ? -18f : -34f,raise) + 7f*touch + 4f*life,
                Mathf.Lerp(9f,sip ? 3f : 5f,raise) - 4f*touch - 4f*life);
            attitude = Quaternion.Slerp(attitude,Quaternion.Euler(-48f-2f*settle,-6f,2f),drink);
            Carry(ref local,ref attitude,raise,drink,dt);
            // Keep the toast upright under moderate camera pitch. Release
            // that compensation as the near rim reaches the player's mouth.
            var horizon = Vector3.RotateTowards(Vector3.up,view.transform.InverseTransformDirection(Vector3.up),
                .28f * raise * (1f-drink),0f);
            attitude = Quaternion.FromToRotation(Vector3.up,horizon) * attitude;
            float blend = blendTime > 0 ? Ramp(0f,blendTime,age) : 1f;
            transform.SetLocalPositionAndRotation(Vector3.Lerp(start,local,blend),Quaternion.Slerp(startRotation,attitude,blend));
            float entry = Mathf.Lerp(startStow,1f,Ramp(0f,.085f,age));
            Stow(entry*Ramp(0f,.108f,duration-age));
            swallowed = Mathf.Lerp(startSwallow,1f,swallow);
            // If another sip arrives near the lip, steam and the surface
            // continue with the same phase and easing as the interrupted wrist.
            tilt = Mathf.Lerp(startTilt,drink,blend);
            clink = Mathf.Lerp(startClink,touch,blend);
            cup.Settle(steamTime,clink,tilt,swallowed,horizon,rate*(1f-tilt));
            steamTime += dt;
            age += dt;
        }
    }
}
