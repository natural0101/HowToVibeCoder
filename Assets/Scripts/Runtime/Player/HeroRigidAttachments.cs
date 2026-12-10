using System;
using System.Collections.Generic;
using UnityEngine;

namespace HowToVibeCoder.Player
{
    /// <summary>Rigid sewn hardware follows nine skinned support points. No mesh baking.</summary>
    [DefaultExecutionOrder(1000)]
    public sealed class HeroRigidAttachments : MonoBehaviour
    {
        [Serializable] public sealed class Influence { public string bone; public float weight; }
        [Serializable] public sealed class SupportVertex
        {
            public Vector3 position;
            public Influence[] influences;
        }
        [Serializable] public sealed class Attachment
        {
            public string module;
            public string supportModule;
            public Vector3 barycentric;
            public SupportVertex[] vertices;
        }
        private sealed class BoneBinding { public Transform[] Path; public Matrix4x4 RootMatrix; }
        private struct BoundInfluence
        {
            public BoneBinding Bone;
            public Vector3 BoneLocalPoint;
            public float Weight;
        }
        private sealed class Binding
        {
            public Transform Target;
            public SkinnedMeshRenderer Original;
            public MeshRenderer Rigid;
            public MeshFilter Filter;
            public bool OriginalEnabled;
            public Vector3 RestPosition, RestScale;
            public Quaternion RestRotation;
            public Vector3 Barycentric;
            public BoundInfluence[][] Vertices;
            public Matrix4x4 Offset;
            public Matrix4x4 SupportFrame;
            public Transform[] ParentPath;
            public readonly List<Material> Materials = new List<Material>(2);
            public readonly List<Material> MaterialScratch = new List<Material>(2);
        }
        private sealed class LodBinding { public LODGroup Group; public LOD[] Original, Rigid; }
        private LodBinding[] _lods;
        private bool _active;
        private Transform _root;
        private Binding[] _bindings;
        private BoneBinding[] _supportBones;
        public int AttachmentCount => _bindings == null ? 0 : _bindings.Length;
        public int SupportVertexCount => AttachmentCount * 3;
        public int UpdatedFrameCount { get; private set; }

        public static bool TryCreate(GameObject root, Attachment[] rows,
            Dictionary<string, Transform> map, HashSet<Transform> joints, out HeroRigidAttachments result, out string error)
        {
            result = null; error = null;
            if (root == null || rows == null || rows.Length != 3 || map == null || joints == null ||
                root.GetComponent<HeroRigidAttachments>() != null)
            { error = "Three unique rigid torso attachments are required."; return false; }
            var names = new HashSet<string>(StringComparer.Ordinal);
            var bindings = new Binding[3];
            var supportBones = new Dictionary<Transform, BoneBinding>();
            for (int i = 0; i < rows.Length; i++)
            {
                var row = rows[i];
                if (row == null || (row.module != "MODULE_Button_7" && row.module != "MODULE_Button_8" && row.module != "MODULE_Button_9") ||
                    !names.Add(row.module) || row.supportModule != "MODULE_JacketBody" ||
                    !map.TryGetValue(row.module, out var module) || module == null || module == root.transform ||
                    !module.IsChildOf(root.transform) || !map.ContainsKey(row.supportModule) ||
                    row.vertices == null || row.vertices.Length != 3 || !Finite(row.barycentric) ||
                    row.barycentric.x < -.0001f || row.barycentric.y < -.0001f || row.barycentric.z < -.0001f ||
                    Mathf.Abs(row.barycentric.x + row.barycentric.y + row.barycentric.z - 1f) > .0001f)
                { error = "Invalid rigid attachment module or support triangle."; return false; }
                var skins = module.GetComponentsInChildren<SkinnedMeshRenderer>(true);
                if (skins.Length != 1 || skins[0].sharedMesh == null ||
                    skins[0].GetComponent<MeshRenderer>() != null || skins[0].GetComponent<MeshFilter>() != null)
                { error = "Rigid hardware must have one original skinned mesh: " + row.module; return false; }
                var vertices = new BoundInfluence[3][];
                for (int j = 0; j < 3; j++)
                {
                    var point = row.vertices[j];
                    if (point == null || !Finite(point.position) || point.influences == null ||
                        point.influences.Length == 0 || point.influences.Length > 4)
                    { error = "Invalid rigid support skin point."; return false; }
                    vertices[j] = new BoundInfluence[point.influences.Length];
                    float total = 0f; var used = new HashSet<string>(StringComparer.Ordinal);
                    for (int k = 0; k < point.influences.Length; k++)
                    {
                        var influence = point.influences[k];
                        if (influence == null || string.IsNullOrEmpty(influence.bone) || !used.Add(influence.bone) ||
                            !map.TryGetValue(influence.bone, out var bone) || bone == null || !joints.Contains(bone) ||
                            !bone.IsChildOf(root.transform) || !Finite(influence.weight) ||
                            influence.weight <= 0f || influence.weight > 1f)
                        { error = "Invalid rigid support bone weight."; return false; }
                        total += influence.weight;
                        if (!supportBones.TryGetValue(bone, out var supportBone))
                        {
                            supportBone = new BoneBinding { Path = PathToRoot(bone, root.transform) };
                            if (!TryRelativeMatrix(supportBone.Path, out supportBone.RootMatrix))
                            { error = "Missing rigid support transform."; return false; }
                            supportBones.Add(bone, supportBone);
                        }
                        Matrix4x4 inverseBind = Matrix4x4.identity;
                        if (!Matrix4x4.Inverse3DAffine(supportBone.RootMatrix, ref inverseBind))
                        { error = "Singular rigid support bone transform."; return false; }
                        vertices[j][k] = new BoundInfluence { Bone = supportBone, Weight = influence.weight,
                            BoneLocalPoint = inverseBind.MultiplyPoint3x4(point.position) };
                    }
                    if (Mathf.Abs(total - 1f) > .0001f)
                    { error = "Rigid support weights are not normalized."; return false; }
                }
                if (!TryFrame(row.vertices[0].position, row.vertices[1].position, row.vertices[2].position,
                    row.barycentric, out var frame))
                { error = "Degenerate rigid support triangle."; return false; }
                var skin = skins[0]; var target = skin.transform;
                if (!TryRelativeMatrix(PathToRoot(target, root.transform), out var restMatrix))
                { error = "Missing rigid hardware transform."; return false; }
                bindings[i] = new Binding { Target = target, Original = skin, OriginalEnabled = skin.enabled,
                    RestPosition = target.localPosition, RestRotation = target.localRotation, RestScale = target.localScale,
                    Barycentric = row.barycentric, Vertices = vertices,
                    SupportFrame = frame,
                    Offset = frame.inverse * restMatrix,
                    ParentPath = PathToRoot(target.parent, root.transform) };
            }
            // All data is validated before changing a renderer. Original meshes,
            // bones, materials and bind poses remain intact for exact teardown.
            result = root.AddComponent<HeroRigidAttachments>(); result._root = root.transform;
            result._bindings = bindings; result._supportBones = new List<BoneBinding>(supportBones.Values).ToArray();
            foreach (var binding in bindings)
            {
                binding.Filter = binding.Target.gameObject.AddComponent<MeshFilter>();
                binding.Filter.sharedMesh = binding.Original.sharedMesh;
                binding.Rigid = binding.Target.gameObject.AddComponent<MeshRenderer>();
                binding.Original.GetSharedMaterials(binding.Materials);
                binding.Rigid.SetSharedMaterials(binding.Materials);
                binding.Rigid.shadowCastingMode = binding.Original.shadowCastingMode;
                binding.Rigid.receiveShadows = binding.Original.receiveShadows;
                binding.Rigid.lightProbeUsage = binding.Original.lightProbeUsage;
                binding.Rigid.reflectionProbeUsage = binding.Original.reflectionProbeUsage;
                binding.Rigid.enabled = false;
            }
            var groups = new HashSet<LODGroup>(root.GetComponentsInChildren<LODGroup>(true));
            foreach (var group in root.GetComponentsInParent<LODGroup>(true)) groups.Add(group);
            var lods = new List<LodBinding>();
            foreach (var group in groups)
            {
                var original = group.GetLODs(); var rigid = group.GetLODs(); bool changed = false;
                for (int l = 0; l < rigid.Length; l++)
                {
                    var renderers = (Renderer[])rigid[l].renderers.Clone();
                    for (int k = 0; k < renderers.Length; k++)
                        foreach (var binding in bindings)
                            if (renderers[k] == binding.Original) { renderers[k] = binding.Rigid; changed = true; }
                    rigid[l].renderers = renderers;
                }
                if (changed) lods.Add(new LodBinding { Group = group, Original = original, Rigid = rigid });
            }
            result._lods = lods.ToArray();
            if (result.isActiveAndEnabled) result.OnEnable();
            return true;
        }

        private Vector3 Skin(BoundInfluence[] influences)
        {
            Vector3 point = Vector3.zero;
            for (int i = 0; i < influences.Length; i++)
                point += influences[i].Bone.RootMatrix.MultiplyPoint3x4(influences[i].BoneLocalPoint) * influences[i].Weight;
            return point;
        }
        public void RefreshNow()
        {
            if (!_active || _bindings == null) return;
            foreach (var bone in _supportBones)
            {
                if (!TryRelativeMatrix(bone.Path, out bone.RootMatrix))
                {
                    enabled = false; // A removed support bone invalidates the cached skin bindings.
                    return;
                }
            }
            foreach (var binding in _bindings)
            {
                if (binding.Target == null) continue;
                if (binding.Original == null || binding.Rigid == null)
                {
                    enabled = false;
                    return;
                }
                binding.Original.GetSharedMaterials(binding.MaterialScratch);
                bool materialsChanged = binding.MaterialScratch.Count != binding.Materials.Count;
                if (!materialsChanged) for (int i = 0; i < binding.Materials.Count; i++)
                    if (binding.MaterialScratch[i] != binding.Materials[i]) { materialsChanged = true; break; }
                if (materialsChanged) { binding.Rigid.SetSharedMaterials(binding.MaterialScratch); binding.Materials.Clear(); binding.Materials.AddRange(binding.MaterialScratch); }
                Vector3 a = Skin(binding.Vertices[0]), b = Skin(binding.Vertices[1]), c = Skin(binding.Vertices[2]);
                if (!TryFrame(a, b, c, binding.Barycentric, out var frame))
                {
                    // A folded seam can lose its normal. Keep the last orientation,
                    // but follow the stitch rather than leaving the button behind.
                    Vector3 weights = binding.Barycentric;
                    Vector3 anchor = a * weights.x + b * weights.y + c * weights.z;
                    if (!Finite(anchor)) continue;
                    frame = binding.SupportFrame;
                    frame.SetColumn(3, new Vector4(anchor.x, anchor.y, anchor.z, 1f));
                }
                binding.SupportFrame = frame;
                Matrix4x4 inverseParent = Matrix4x4.identity;
                if (!TryRelativeMatrix(binding.ParentPath, out var parent) ||
                    !Matrix4x4.Inverse3DAffine(parent, ref inverseParent)) continue;
                Matrix4x4 local = inverseParent * frame * binding.Offset;
                binding.Target.localPosition = local.GetColumn(3);
                binding.Target.localRotation = local.rotation;
                binding.Target.localScale = local.lossyScale;
            }
            UpdatedFrameCount++;
        }
        private void LateUpdate() { RefreshNow(); }

        // Orthonormal frame intentionally discards cloth stretch. Only the
        // anchor and surface orientation transfer to the rigid hardware.
        public static bool TryFrame(Vector3 a, Vector3 b, Vector3 c, Vector3 barycentric, out Matrix4x4 frame)
        {
            frame = Matrix4x4.identity;
            Vector3 x = b - a, normal = Vector3.Cross(x, c - a);
            float edgeLength = x.magnitude, doubleArea = normal.magnitude;
            if (!Finite(edgeLength) || !Finite(doubleArea) || edgeLength < 1e-6f || doubleArea < 1e-8f) return false;
            Vector3 p = a * barycentric.x + b * barycentric.y + c * barycentric.z;
            if (!Finite(p)) return false;
            // Vector3.Normalize discards lengths below 1e-5. A valid button
            // triangle's cross product is measured in square metres, not metres.
            x /= edgeLength;
            normal /= doubleArea;
            Vector3 y = Vector3.Cross(normal, x);
            frame.SetColumn(0, new Vector4(x.x, x.y, x.z, 0));
            frame.SetColumn(1, new Vector4(y.x, y.y, y.z, 0));
            frame.SetColumn(2, new Vector4(normal.x, normal.y, normal.z, 0));
            frame.SetColumn(3, new Vector4(p.x, p.y, p.z, 1));
            return true;
        }
        private void OnEnable()
        {
            if (_bindings == null) return;
            foreach (var binding in _bindings)
            {
                if (binding.Original == null || binding.Rigid == null) continue;
                binding.Original.enabled = false;
                binding.Rigid.enabled = binding.OriginalEnabled;
            }
            if (_lods != null) foreach (var lod in _lods) if (lod.Group != null) lod.Group.SetLODs(lod.Rigid);
            _active = true; RefreshNow();
        }
        private void OnDisable()
        {
            if (!_active) return;
            _active = false;
            // Disable replacements before exposing originals: Destroy is deferred
            // in Unity, so destroying them alone would allow a double-render frame.
            foreach (var binding in _bindings) if (binding.Rigid != null) binding.Rigid.enabled = false;
            if (_lods != null) foreach (var lod in _lods) if (lod.Group != null) lod.Group.SetLODs(lod.Original);
            foreach (var binding in _bindings)
            {
                if (binding.Target == null) continue;
                binding.Target.localPosition = binding.RestPosition;
                binding.Target.localRotation = binding.RestRotation;
                binding.Target.localScale = binding.RestScale;
                if (binding.Original != null) binding.Original.enabled = binding.OriginalEnabled;
            }
        }
        private void OnDestroy()
        {
            OnDisable();
            if (_bindings == null) return;
            foreach (var binding in _bindings)
            {
                if (binding.Rigid != null) Destroy(binding.Rigid);
                if (binding.Filter != null) Destroy(binding.Filter);
            }
        }
        private static Transform[] PathToRoot(Transform node, Transform root)
        {
            var path = new List<Transform>();
            for (var t = node; t != root; t = t.parent)
            {
                if (t == null) throw new InvalidOperationException("Support is outside the hero root.");
                path.Add(t);
            }
            return path.ToArray();
        }
        private static bool TryRelativeMatrix(Transform[] path, out Matrix4x4 result)
        {
            result = Matrix4x4.identity;
            for (int i = 0; i < path.Length; i++)
            {
                var t = path[i];
                if (t == null) return false;
                result = Matrix4x4.TRS(t.localPosition, t.localRotation, t.localScale) * result;
            }
            return true;
        }
        private static bool Finite(float v) => !float.IsNaN(v) && !float.IsInfinity(v);
        private static bool Finite(Vector3 v) => Finite(v.x) && Finite(v.y) && Finite(v.z);
    }
}
