using System.Collections.Generic;
using UnityEngine;

namespace HowToVibeCoder.Entities
{
    // The porcelain employees are rigid parts of four authored meshes, not hires.
    // Share the animation across rows, preserving the original two LOD thresholds,
    // the finger shapes, the hip sockets on the chairs and the feet on the floor.
    internal sealed class OfficeReaction
    {
        private sealed class Pose
        {
            public readonly Mesh source, moving;
            public readonly int group;
            private readonly Vector3[] _rest, _normals, _points, _directions;
            private readonly bool _far, _mouse;
            private readonly List<MeshFilter> _copies = new();
            private bool _visible;

            public Pose(Mesh mesh, int group)
            {
                source = mesh;
                this.group = group;
                _mouse = source.name.Contains("Mouse");
                _far = mesh.vertexCount == 1356;
                moving = Object.Instantiate(mesh);
                moving.MarkDynamic();
                moving.bounds = new Bounds(new Vector3(0f, .72f, .26f), new Vector3(1.34f, 1.53f, 1.24f));
                _rest = mesh.vertices;
                _normals = mesh.normals;
                _points = (Vector3[])_rest.Clone();
                _directions = (Vector3[])_normals.Clone();
            }

            public void Add(MeshFilter body) => _copies.Add(body);

            private void Apply(int first, int end, Matrix4x4 pose)
            {
                for (int i = first; i < end; i++)
                {
                    _points[i] = pose.MultiplyPoint3x4(_rest[i]);
                    _directions[i] = pose.MultiplyVector(_normals[i]);
                }
            }

            private static Matrix4x4 Turn(Vector3 pivot, Quaternion rotation) =>
                Matrix4x4.TRS(pivot - rotation * pivot, rotation, Vector3.one);

            // The import packs bisque first and ball joints second. Far meshes
            // omit the individual fingers and put joint shells next to the limb.
            private void RecoilArm(Matrix4x4 back, bool right, float weight)
            {
                float side = right ? 1f : -1f;
                var shoulder = new Vector3(.164f * side, .951f, .088f);
                var elbow = right && _mouse ? new Vector3(.235f, .79f, .27f) : new Vector3(side * .196f, .805f, .27f);
                var arm = back * Turn(shoulder, Quaternion.Euler(-14f * weight, side * weight * 6f, side * weight * 16f));
                var forearm = arm * Turn(elbow, Quaternion.Euler(-60f * weight, 0f, -side * weight * 12f));
                if (_far)
                {
                    int start = right ? 842 : 328;
                    Apply(start, start + 50, back);
                    Apply(start + 50, start + 150, arm);
                    Apply(start + 150, start + 282, forearm);
                }
                else
                {
                    int start = right ? 1334 : 554;
                    int joint = right ? 2606 : 2196;
                    Apply(start, start + 82, arm);
                    Apply(start + 82, start + 564, forearm);
                    Apply(joint, joint + 82, back);
                    Apply(joint + 82, joint + 164, arm);
                    Apply(joint + 164, joint + 246, forearm);
                }
            }

            public void Sample(float trip, float time)
            {
                float weight = Mathf.SmoothStep(0f, 1f, (trip - .13f * group) * 2.45f);
                bool show = weight > .001f;
                if (show != _visible)
                {
                    _visible = show;
                    foreach (var filter in _copies) if (filter) filter.sharedMesh = show ? moving : source;
                }
                if (!show) return;
                float phase = time * (2.1f + .27f * group) + 1.87f * group;
                float turn = Mathf.Sin(phase) * (_mouse ? -1f : 1f);
                float duck = .5f + .5f * Mathf.Cos(phase * 1.41f);
                var back = Turn(new Vector3(0f,.68f,.05f),
                    Quaternion.Euler((-11f + 5f * duck) * weight, turn * 6f * weight, turn * 3f * weight));
                var head = back * Turn(new Vector3(0f,1.103f,.14f),
                    Quaternion.Euler((14f * duck - 6f) * weight, 42f * turn * weight, -6f * turn * weight));
                if (_far)
                {
                    Apply(108, 230, back);
                    Apply(230, 328, head);
                }
                else
                {
                    Apply(130, 360, back);
                    Apply(360, 554, head);
                }
                RecoilArm(back, false, weight * (group == 1 ? .24f : .91f + .09f * turn));
                RecoilArm(back, true, weight * (group == 2 ? .27f : .91f - .09f * turn));
                moving.vertices = _points;
                moving.normals = _directions;
            }

            public void Release()
            {
                foreach (var filter in _copies)
                    if (filter && filter.sharedMesh == moving) filter.sharedMesh = source;
                Object.Destroy(moving);
            }
        }

        private readonly List<Pose> _poses = new();
        private float _next;

        public void Bind(Transform rows)
        {
            if (!rows) return;
            foreach (Transform desk in rows)
            {
                var chair = desk.Find("f1_ergo_chair/Desk form");
                if (!chair) continue;
                var pos = desk.position;
                int group = Mathf.Abs(Mathf.RoundToInt(pos.x * 1.3f + pos.z * 2.7f)) % 3;
                foreach (Transform child in chair)
                {
                    if (!child.TryGetComponent<MeshFilter>(out var filter)) continue;
                    var mesh = filter.sharedMesh;
                    if (!mesh || !mesh.isReadable || !mesh.HasVertexAttribute(UnityEngine.Rendering.VertexAttribute.Normal)) continue;
                    bool far = mesh.name == "F1DeskFormFar" || mesh.name == "F1DeskFormMouseFar";
                    bool near = mesh.name == "F1DeskFormType" || mesh.name == "F1DeskFormMouse";
                    if (!(far && mesh.vertexCount == 1356 || near && mesh.vertexCount == 3016)) continue;
                    Pose match = null;
                    foreach (var pose in _poses)
                        if (pose.source == mesh && pose.group == group) { match = pose; break; }
                    if (match == null) _poses.Add(match = new Pose(mesh, group));
                    match.Add(filter);
                }
            }
        }

        public void Play(float trip, float time)
        {
            if (trip > 0f && time < _next) return;
            _next = time + .04f;
            foreach (var pose in _poses) pose.Sample(trip, time);
        }

        public void Release()
        {
            foreach (var pose in _poses) pose.Release();
            _poses.Clear();
        }
    }
}
