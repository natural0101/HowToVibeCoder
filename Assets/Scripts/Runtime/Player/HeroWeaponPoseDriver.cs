using System;
using System.Collections.Generic;
using HowToVibeCoder.Core;
using UnityEngine;

namespace HowToVibeCoder.Player
{
    /// <summary>
    /// Explicitly ticked by RemotePartnerAvatar. Owns only the two arm chains and
    /// their common Chest aim transform while the reviewed shotgun pose is active.
    /// The wardrobe and all other weapons keep their existing animation paths.
    /// </summary>
    public sealed class HeroWeaponPoseDriver
    {
        public const string ConfigKey = "hero_shotgun_grip_v16";

        [Serializable]
        public sealed class BonePose
        {
            public string name;
            public string parent;
            public Vector3 restPosition;
            public Quaternion restRotation;
            public Quaternion rotationDelta;
            public bool driven;
        }

        [Serializable]
        public sealed class Profile
        {
            public int version;
            public HeroRigidAttachments.Attachment[] rigidAttachments;
            public string model;
            public string modelSha256;
            public string[] modules;
            public BonePose[] bones;
            public Vector3 mountPosition;
            public Quaternion mountRotation;
            public Vector3 mountScale;
        }

        private struct Binding
        {
            public Transform Bone;
            public Quaternion Rest;
            public Quaternion Target;
        }

        private readonly Transform _root;
        private readonly Transform _chest;
        private readonly Transform _socket;
        private readonly Quaternion _chestRest;
        private readonly Binding[] _arms;
        private readonly Profile _profile;
        private readonly HeroRigidAttachments _rigid;
        public bool IsActive { get; private set; }
        public int DrivenBoneCount => _arms.Length;

        private HeroWeaponPoseDriver(Transform root, Transform chest, Transform socket,
            Binding[] arms, Profile profile, HeroRigidAttachments rigid)
        {
            _root = root;
            _chest = chest;
            _socket = socket;
            _chestRest = chest.localRotation;
            _arms = arms;
            _profile = profile;
            _rigid = rigid;
        }

        public static bool TryCreate(GameObject root, Transform socket,
            out HeroWeaponPoseDriver driver, out string error)
        {
            string json = GameAssetRegistry.Instance?.GetConfigText(ConfigKey);
            return TryCreate(root, socket, json, out driver, out error);
        }

        public static bool TryCreate(GameObject root, Transform socket, string json,
            out HeroWeaponPoseDriver driver, out string error)
        {
            driver = null;
            error = null;
            if (root == null || socket == null || string.IsNullOrWhiteSpace(json))
            {
                error = "Neutral hero, weapon socket or shotgun profile is missing.";
                return false;
            }
            Profile profile;
            try { profile = JsonUtility.FromJson<Profile>(json); }
            catch (Exception ex) { error = "Invalid shotgun profile: " + ex.Message; return false; }
            if (profile == null || (profile.version != 1 && profile.version != 2) || profile.model != "Hero90s_Unity" ||
                profile.bones == null || profile.bones.Length != 49 ||
                profile.modules == null || profile.modules.Length != 33 ||
                !Finite(profile.mountPosition) || !Unit(profile.mountRotation) || !Finite(profile.mountScale) ||
                (profile.mountScale - Vector3.one).sqrMagnitude > 1e-10f)
            {
                error = "Shotgun profile does not match the neutral 49-bone/33-module contract.";
                return false;
            }

            // Refuse conflicting animation ownership rather than silently disabling
            // another controller. The canonical neutral GLB contains no animation.
            foreach (var a in root.GetComponentsInChildren<Animator>(true))
                if (a.enabled && a.runtimeAnimatorController != null)
                { error = "An Animator already owns the hero rig."; return false; }
            foreach (var a in root.GetComponentsInChildren<Animation>(true))
                if (a.enabled && a.GetClipCount() > 0)
                { error = "A legacy Animation already owns the hero rig."; return false; }

            var transforms = new Dictionary<string, Transform>(StringComparer.Ordinal);
            var duplicates = new HashSet<string>(StringComparer.Ordinal);
            foreach (var t in root.GetComponentsInChildren<Transform>(true))
            {
                if (transforms.ContainsKey(t.name)) duplicates.Add(t.name);
                else transforms.Add(t.name, t);
            }
            var modules = new HashSet<string>(StringComparer.Ordinal);
            foreach (string name in profile.modules)
                if (string.IsNullOrEmpty(name) || !modules.Add(name) || duplicates.Contains(name) ||
                    !transforms.ContainsKey(name))
                { error = "Missing or ambiguous hero module: " + name; return false; }

            var joints = new HashSet<Transform>();
            var names = new HashSet<string>(StringComparer.Ordinal);
            var bindings = new List<Binding>(36);
            foreach (var entry in profile.bones)
            {
                if (entry == null || string.IsNullOrEmpty(entry.name) || !names.Add(entry.name) ||
                    duplicates.Contains(entry.name) || !transforms.TryGetValue(entry.name, out var bone))
                { error = "Missing or ambiguous hero bone: " + entry?.name; return false; }
                // glTFast may expose Armature as the imported prefab root, which
                // RuntimeModelLoader renames to Hero90s_Unity. Only Hips may use
                // that exact root reference instead of its authored parent name.
                bool importedRootParent = entry.name == "Hips" && entry.parent == "Armature" &&
                    bone.parent == root.transform;
                if (bone.parent == null || (!importedRootParent && bone.parent.name != entry.parent) ||
                    !Finite(entry.restPosition) || !Unit(entry.restRotation) || !Unit(entry.rotationDelta) ||
                    (bone.localPosition - entry.restPosition).sqrMagnitude > 2.5e-9f ||
                    Quaternion.Angle(bone.localRotation, entry.restRotation) > 0.1f ||
                    (bone.localScale - Vector3.one).sqrMagnitude > 1e-8f ||
                    entry.driven != IsArmBone(entry.name))
                { error = "Hero is not in the expected neutral bind pose: " + entry.name; return false; }
                joints.Add(bone);
                if (entry.driven)
                    bindings.Add(new Binding { Bone = bone, Rest = bone.localRotation,
                        Target = bone.localRotation * entry.rotationDelta });
            }
            if (bindings.Count != 36 || !transforms.TryGetValue("Chest", out var chest) ||
                !transforms.TryGetValue("RightHand", out var hand) ||
                !transforms.TryGetValue("Socket_Weapon_R", out var exportedSocket) ||
                exportedSocket != socket || !socket.IsChildOf(hand))
            { error = "The arm chains or exported weapon socket do not match the profile."; return false; }

            var skins = root.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            if (skins.Length == 0) { error = "The neutral hero has no skinned renderers."; return false; }
            foreach (var skin in skins)
            {
                if (skin.sharedMesh == null || skin.bones == null || skin.bones.Length == 0 ||
                    skin.sharedMesh.bindposes.Length != skin.bones.Length)
                { error = "Invalid skin binding on " + skin.name; return false; }
                foreach (var bone in skin.bones)
                    if (bone == null || !joints.Contains(bone))
                    { error = "A hero renderer references a different skeleton: " + skin.name; return false; }
            }
            HeroRigidAttachments rigid = null;
            if (profile.version == 2 && !HeroRigidAttachments.TryCreate(root, profile.rigidAttachments,
                transforms, joints, out rigid, out error)) return false;
            driver = new HeroWeaponPoseDriver(root.transform, chest, socket, bindings.ToArray(), profile, rigid);
            return true;
        }

        public void MountShotgun(Transform weapon)
        {
            if (weapon == null) return;
            weapon.SetParent(_socket, false);
            weapon.localPosition = _profile.mountPosition;
            weapon.localRotation = _profile.mountRotation;
            weapon.localScale = _profile.mountScale;
        }

        /// <summary>Returns true only when this driver owns the arm assignments.</summary>
        public bool Apply(bool useShotgunPose, float pitchDegrees, float blend)
        {
            if (!useShotgunPose) { Release(); return false; }
            IsActive = true;
            if (!Finite(blend) || blend <= 0f) return true;
            blend = Mathf.Clamp01(blend);
            foreach (var binding in _arms)
                binding.Bone.localRotation = Quaternion.Slerp(binding.Bone.localRotation, binding.Target, blend);

            // Both shoulders, both arms and the mounted gun share Chest. Aim in
            // hero-root X, converted to Chest's actual parent basis; never assume
            // imported bone-local X is Unity world X or move only the firing arm.
            // Pitch comes directly from a remote snapshot. Keep the last aim
            // on a bad sample; the hand grip can still settle independently.
            if (Finite(pitchDegrees))
            {
                Vector3 axis = _chest.parent.InverseTransformDirection(_root.TransformDirection(Vector3.right));
                Quaternion aim = Quaternion.AngleAxis(Mathf.Clamp(pitchDegrees, -45f, 45f), axis) * _chestRest;
                _chest.localRotation = Quaternion.Slerp(_chest.localRotation, aim, blend);
            }
            _rigid?.RefreshNow();
            return true;
        }

        public void Release()
        {
            if (!IsActive) return;
            foreach (var binding in _arms) binding.Bone.localRotation = binding.Rest;
            _chest.localRotation = _chestRest;
            _rigid?.RefreshNow();
            IsActive = false;
        }

        private static bool IsArmBone(string name)
        {
            string side = name.StartsWith("Left", StringComparison.Ordinal) ? "Left" :
                name.StartsWith("Right", StringComparison.Ordinal) ? "Right" : null;
            if (side == null) return false;
            string suffix = name.Substring(side.Length);
            return suffix == "UpperArm" || suffix == "LowerArm" || suffix == "Hand" ||
                suffix.StartsWith("Thumb", StringComparison.Ordinal) || suffix.StartsWith("Index", StringComparison.Ordinal) ||
                suffix.StartsWith("Middle", StringComparison.Ordinal) || suffix.StartsWith("Ring", StringComparison.Ordinal) ||
                suffix.StartsWith("Little", StringComparison.Ordinal);
        }

        private static bool Finite(Vector3 v) => Finite(v.x) && Finite(v.y) && Finite(v.z);
        private static bool Finite(float v) => !float.IsNaN(v) && !float.IsInfinity(v);
        private static bool Unit(Quaternion q) => Finite(q.x) && Finite(q.y) && Finite(q.z) && Finite(q.w) &&
            Mathf.Abs(q.x * q.x + q.y * q.y + q.z * q.z + q.w * q.w - 1f) < 0.001f;
    }
}
