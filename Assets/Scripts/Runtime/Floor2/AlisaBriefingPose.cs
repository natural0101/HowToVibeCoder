using HowToVibeCoder.Core;
using HowToVibeCoder.Player;
using UnityEngine;

namespace HowToVibeCoder.Floor2
{
    // One additive layer over Alisa's imported idle. Both LODs use this skeleton.
    [DisallowMultipleComponent]
    public sealed class AlisaBriefingPose : MonoBehaviour
    {
        private enum Joint { Chest, Neck, Head, LeftArm, LeftForearm, RightArm, RightForearm }
        private Transform[] _bones;
        private Quaternion[] _idle;
        private bool _applied;
        private EyePair _eyes;
        private float _reply = 1f;
        private const float Duration = 2.85f;
        private float _time = Duration, _yaw, _pitch;

        public static AlisaBriefingPose Install(Floor2Director director)
        {
            foreach (var root in director.gameObject.scene.GetRootGameObjects())
            {
                if (root.name != "Floor2_HR_Props") continue;
                var actor = root.transform.Find("f2_hr_alisa");
                if (!actor) break;
                if (actor.TryGetComponent<AlisaBriefingPose>(out var existing)) return existing;
                var chest = actor.Find("f2_hr_alisa_Rig/Root/Hips/Spine/Chest");
                if (!chest) break;
                var bones = new[] {
                    chest, chest.Find("Neck"), chest.Find("Neck/Head"),
                    chest.Find("LeftShoulder/LeftUpperArm"),
                    chest.Find("LeftShoulder/LeftUpperArm/LeftLowerArm"),
                    chest.Find("RightShoulder/RightUpperArm"),
                    chest.Find("RightShoulder/RightUpperArm/RightLowerArm")
                };
                if (System.Array.Exists(bones, bone => !bone)) break;
                var pose = actor.gameObject.AddComponent<AlisaBriefingPose>();
                pose._bones = bones;
                pose._eyes = EyePair.Bind(actor);
                pose._idle = new Quaternion[bones.Length];
                return pose;
            }
            Debug.LogWarning("Alisa: reception rig unavailable, keeping the imported idle.", director);
            return null;
        }

        public void IndicateTray()
        {
            // Repeated interaction must not snap the hand back across her body.
            if (_time >= Duration) _time = 0f;
            else if (_reply >= 1f) _reply = 0f;
        }

        // Remove only our local offsets before Animator sampling. Also handles a
        // paused or culled Animator that does not write new values this frame.
        private void Update() => Restore();
        private void OnDisable() => Restore();
        private void Restore()
        {
            if (!_applied) return;
            for (int i = 0; i < _bones.Length; i++)
                if (_bones[i]) _bones[i].localRotation = _idle[i];
            _applied = false;
        }

        private void Add(Joint joint, Quaternion delta)
        {
            int i = (int)joint;
            _idle[i] = _bones[i].localRotation;
            _bones[i].localRotation = _idle[i] * delta;
        }

        private float Ease(float from, float to) =>
            Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(from, to, _time));

        private void LateUpdate()
        {
            if (_bones == null) return;
            var game = GameStateManager.Instance;
            float dt = game && game.CurrentScreen == GameScreen.Playing ? Time.deltaTime : 0f;
            _time = Mathf.Min(Duration, _time + dt);
            _reply = Mathf.Min(1f, _reply + dt);
            var player = PlayerFPSController.Instance;
            var camera = player ? player.PlayerCamera : null;
            var eyes = _bones[(int)Joint.Head].position + transform.up * .092f;
            var guest = camera ? transform.InverseTransformDirection(camera.transform.position - eyes) : Vector3.zero;
            float angle = Mathf.Atan2(guest.x, guest.z) * Mathf.Rad2Deg;
            float attention = Mathf.InverseLerp(82f, 44f, Mathf.Abs(angle)) *
                              Mathf.InverseLerp(6.6f, 3.3f, guest.magnitude);
            float slope = -Mathf.Atan2(guest.y, new Vector2(guest.x, guest.z).magnitude) * Mathf.Rad2Deg;
            float follow = 1f - Mathf.Exp(-5.3f * dt);
            _yaw = Mathf.Lerp(_yaw, Mathf.Clamp(angle, -33f, 33f) * attention, follow);
            _pitch = Mathf.Lerp(_pitch, Mathf.Clamp(slope, -8f, 14f) * attention, follow);

            // Acknowledge, glance down to the tray on her left, then regain eye
            // contact while the hand is still open. Keep the ponytail off the hood.
            float nod = Ease(0f, .18f) * Ease(.48f, .20f);
            float look = Ease(.29f, .97f) * Ease(2.18f, 1.44f);
            float offer = Ease(.29f, 1.21f) * Ease(2.69f, 1.74f);
            float reach = Ease(.42f, 1.30f) * Ease(Duration, 1.82f);
            float reply = Mathf.SmoothStep(0f, 1f, _reply / .21f) *
                Mathf.SmoothStep(1f, 0f, Mathf.InverseLerp(.21f, .62f, _reply));
            float torso = Mathf.Lerp(.22f * _yaw, -16f, offer);
            float yaw = Mathf.Clamp(Mathf.Lerp(_yaw, -47.25f, look) - torso, -37f, 37f);
            float pitch = Mathf.Lerp(_pitch, 13.45f, look) + 4f * nod + 3.8f * reply;
            Add(Joint.Chest, Quaternion.Euler(offer, torso, 0f));
            Add(Joint.Neck, Quaternion.Euler(.58f * pitch, .62f * yaw, 0f));
            Add(Joint.Head, Quaternion.Euler(.42f * pitch, .38f * yaw, -1.2f * look));

            // Keep both cuffs clear of the jacket. The elbow starts the
            // gesture, followed by the open palm towards the tray.
            Add(Joint.RightArm, Quaternion.Euler(6f + .8f * reply, 30f, 30f));
            Add(Joint.RightForearm, Quaternion.Euler(47f + 2.8f * reply, 7f, 9f));
            Add(Joint.LeftArm, Quaternion.Euler(16f + 26f * offer, -31f + 33.5f * offer, -31f + 11f * offer));
            Add(Joint.LeftForearm, Quaternion.Euler(46f - 3.5f * reach, -11f + 35.8f * reach, -7f + 11f * reach)
                * Quaternion.AngleAxis(47f * reach, Vector3.up));
            _eyes?.Attend(dt, camera ? camera.transform.position : eyes + transform.forward,
                Ease(.17f, .87f) * Ease(2.05f, 1.34f), attention);
            _applied = true;
        }

        // The source face has open sockets. The socket rims are skinned to
        // both the head and the neck; rigid parenting alone leaves a gap at
        // the outer corner when she turns to the tray.
        private sealed class EyePair
        {
            private readonly Transform head, neck;
            private readonly Matrix4x4 toHead, toNeck;
            private readonly Transform[] sockets = new Transform[2], pupils = new Transform[2];
            private readonly Transform[] upper = new Transform[2], lower = new Transform[2];
            private readonly Lid[] covers = new Lid[2];
            private float sinceBlink, blinkAge = 1f, wait = 3.74f;
            private int breath;
            private bool lookingDown;

            internal static EyePair Bind(Transform actor)
            {
                foreach (var renderer in actor.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                {
                    var mesh = renderer.sharedMesh;
                    if (!mesh || mesh.vertexCount != 206237 || !mesh.isReadable) continue;
                    var bones = renderer.bones;
                    if (bones.Length != 22 || !bones[4] || !bones[5] ||
                        bones[4].name != "Neck" || bones[5].name != "Head") continue;
                    return new EyePair(actor, bones, mesh.bindposes);
                }
                return null;
            }

            private EyePair(Transform actor, Transform[] bones, Matrix4x4[] bind)
            {
                head = bones[5]; neck = bones[4];
                toHead = bind[5]; toNeck = bind[4];
                var keep = actor.gameObject.AddComponent<ProfileResources>();
                var eye = keep.Own(RuntimeModelLoader.CreateUrpLitMaterial(Color.white, 0, .28f));
                var lid = keep.Own(RuntimeModelLoader.CreateUrpLitMaterial(new Color32(116, 62, 47, 255), 0, .19f));
                eye.SetTexture("_BaseMap", keep.Own(Iris()));
                var fringe = keep.Own(RuntimeModelLoader.CreateUrpLitMaterial(new Color32(38, 17, 15, 255), 0, .13f));
                var orb = keep.Own(Arc(.0155f, -180, 180, 48));
                var top = keep.Own(Arc(.01569f, 16f, 100f, 13));
                var bottom = keep.Own(Arc(.01562f, -100f, -17f, 13));
                Transform Part(string name, Transform parent, Mesh mesh, Material paint)
                {
                    var part = new GameObject(name) { layer = actor.gameObject.layer };
                    part.transform.SetParent(parent, false);
                    if (mesh)
                    {
                        part.AddComponent<MeshFilter>().sharedMesh = mesh;
                        var r = part.AddComponent<MeshRenderer>();
                        r.sharedMaterial = paint;
                        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    }
                    return part.transform;
                }
                for (int i = 0; i < 2; ++i)
                {
                    var socket = sockets[i] = Part(i == 0 ? "Left orbit" : "Right orbit", head, null, null);
                    pupils[i] = Part("Iris", socket, orb, eye);
                    upper[i] = Part("Upper lid", socket, top, lid);
                    lower[i] = Part("Lower lid", socket, bottom, lid);
                    var skin = keep.Own(new Mesh { name = "Blink fold" });
                    var fold = Part("Blink", socket, skin, lid);
                    var renderer = fold.GetComponent<MeshRenderer>();
                    renderer.sharedMaterials = new[] { lid, fringe };
                    covers[i] = new Lid(i == 0 ? -1 : 1, skin, renderer);
                }
            }

            // The pale lower rim is painted on the face outside the sockets.
            // Trace it with the moving edge of the lid rather than inflating
            // the eyeball through the cheek. Coordinates are in bind mm.
            private sealed class Lid
            {
                private static readonly Vector2[] Rim =
                {
                    new(16.6f, -4.9f), new(19.3f, -6.4f), new(22f, -7.3f),
                    new(26f, -7.45f), new(30f, -7.35f), new(35f, -6.2f),
                    new(40f, -4.9f), new(43f, -3.9f), new(45f, -2.55f),
                    new(47.3f, -.73f)
                };
                private readonly Mesh skin;
                private readonly Renderer renderer;
                private readonly Vector3[] xyz = new Vector3[Rim.Length * 6];
                private readonly int side;
                private float last = -1f;

                internal Lid(int side, Mesh skin, Renderer renderer)
                {
                    this.side = side;
                    this.skin = skin;
                    this.renderer = renderer;
                    renderer.enabled = false;
                    skin.MarkDynamic();
                    skin.vertices = xyz;
                    skin.subMeshCount = 2;
                    var face = Span(0, 2);
                    var rim = Span(4, 1);
                    var both = new int[face.Length + rim.Length];
                    System.Array.Copy(face, both, face.Length);
                    System.Array.Copy(rim, 0, both, face.Length, rim.Length);
                    skin.SetTriangles(both, 0);
                    skin.SetTriangles(Span(2, 1), 1);
                }

                private int[] Span(int start, int count)
                {
                    var faces = new int[(Rim.Length - 1) * count * 6];
                    int k = 0;
                    for (int j = start; j < start + count; j++)
                        for (int i = 0; i + 1 < Rim.Length; i++)
                        {
                            int a = i * 6 + j, b = a + 6;
                            if (side < 0) (a, b) = (b, a);
                            faces[k++] = a; faces[k++] = a + 1; faces[k++] = b;
                            faces[k++] = b; faces[k++] = a + 1; faces[k++] = b + 1;
                        }
                    return faces;
                }

                internal void Close(float cover)
                {
                    if (Mathf.Abs(last - cover) < .0001f) return;
                    last = cover;
                    renderer.enabled = true;
                    for (int i = 0; i < Rim.Length; i++)
                    {
                        float x = Rim[i].x;
                        float u = (x - 30f) * .1f;
                        float curve = Mathf.Clamp01(1f - .43f * u * u);
                        float top = 5.1f + .72f * u - 1.3f * u * u;
                        float bottom = Rim[i].y - 2.85f * curve;
                        float meet = Rim[i].y + 1.25f * curve;
                        float upper = Mathf.Lerp(top, meet, cover);
                        float lower = Mathf.Lerp(bottom + 2.75f * curve, meet + .16f, cover);
                        float line = (.35f + .98f * curve) * cover;
                        for (int j = 0; j < 6; j++)
                        {
                            float y = j == 0 ? top : j == 1 ? .5f * (top + upper) :
                                j == 2 ? upper + line * .5f : j == 3 ? upper - line * .5f :
                                j == 4 ? lower - line * .5f : bottom;
                            float z = 120.95f - 1.344f * u - .753f * u * u - .1515f * (y + 2f);
                            // Both lids meet on the same shallow arc. Leave an
                            // open interval between the upper lash and lower lid.
                            float sink = j == 0 ? 1.35f : j == 5 ? .25f :
                                j == 3 ? -.28f : j == 1 ? -.56f : -.22f;
                            xyz[6 * i + j] = new Vector3(side * (x - 30.5f), y, z - sink - 102.5f) * .001f;
                        }
                    }
                    skin.vertices = xyz;
                    skin.RecalculateNormals();
                    skin.RecalculateBounds();
                }
            }

            private static Mesh Arc(float radius, float from, float to, int rows)
            {
                const int cols = 32;
                var v = new Vector3[(cols + 1) * (rows + 1)];
                var normal = new Vector3[v.Length];
                var uv = new Vector2[v.Length];
                var tri = new int[cols * rows * 6];
                for (int y = 0; y <= rows; ++y)
                {
                    float b = Mathf.Lerp(from, to, y / (float)rows) * Mathf.Deg2Rad;
                    for (int x = 0; x <= cols; ++x)
                    {
                        float a = Mathf.Lerp(-.5f, .5f, x / (float)cols) * Mathf.PI;
                        int k = y * (cols + 1) + x;
                        var p = new Vector3(Mathf.Sin(a), Mathf.Cos(a) * Mathf.Sin(b), Mathf.Cos(a) * Mathf.Cos(b));
                        v[k] = p * radius;
                        normal[k] = p;
                        uv[k] = p.z < 0 ? Vector2.zero : new Vector2(.5f + p.x * .5f, .5f + p.y * .5f);
                        if (x == cols || y == rows) continue;
                        int j = (y * cols + x) * 6;
                        tri[j] = k; tri[j + 1] = k + 1; tri[j + 2] = k + cols + 1;
                        tri[j + 3] = k + cols + 1; tri[j + 4] = k + 1; tri[j + 5] = k + cols + 2;
                    }
                }
                var form = new Mesh { name = "Socket arc", vertices = v, normals = normal, uv = uv, triangles = tri };
                form.RecalculateBounds();
                form.UploadMeshData(true);
                return form;
            }

            private static Texture2D Iris()
            {
                const int size = 128;
                var map = new Texture2D(size, size, TextureFormat.RGBA32, true) {
                    name = "Chestnut", wrapMode = TextureWrapMode.Clamp
                };
                var pixels = new Color32[size * size];
                for (int i = 0; i < pixels.Length; ++i)
                {
                    float x = ((i % size + .5f) / size - .5f) * 31f;
                    float y = ((i / size + .5f) / size - .5f) * 31f;
                    float r = Mathf.Sqrt(x * x + y * y);
                    float ray = Mathf.Atan2(y, x);
                    float fibre = .44f + .18f * Mathf.Sin(43 * ray + r) + .13f * Mathf.Sin(57 * ray - r) - .055f * y;
                    Color inner = Color.Lerp(new Color32(53, 26, 19, 255), new Color32(142, 84, 36, 255), fibre);
                    Color color = r < 3.27f ? new Color32(14, 11, 14, 255) :
                        r < 5.89f ? inner : r < 6.6f ? new Color32(34, 24, 21, 255) :
                        Color.Lerp(new Color32(161, 151, 145, 255), new Color32(89, 72, 64, 255), Mathf.InverseLerp(6, 14, r));
                    if ((x - 1.65f) * (x - 1.65f) + (y - 1.95f) * (y - 1.95f) < .64f)
                        color = new Color32(252, 235, 205, 255);
                    pixels[i] = color;
                }
                map.SetPixels32(pixels);
                map.Apply(true, true);
                return map;
            }

            internal void Attend(float dt, Vector3 visitor, float glance, float weight)
            {
                if (!head || !neck) return;
                var h = head.localToWorldMatrix * toHead;
                var n = neck.localToWorldMatrix * toNeck;
                Vector3 Bend(Vector3 v) => Vector3.Lerp(h.MultiplyVector(v), n.MultiplyVector(v), .097f);
                var rotation = Quaternion.LookRotation(Bend(Vector3.forward), Bend(Vector3.up));
                sinceBlink += dt;
                blinkAge += dt;
                bool lowerGaze = glance > .06f;
                bool breakContact = lowerGaze && !lookingDown && sinceBlink > 1.65f;
                lookingDown = lowerGaze;
                if (sinceBlink > wait || breakContact)
                {
                    sinceBlink = blinkAge = 0f;
                    wait = ++breath % 3 == 0 ? 2.53f : (breath % 2 == 0 ? 4.23f : 3.37f);
                }
                float cover = Mathf.SmoothStep(0f, 1f, blinkAge / .081f)
                    * Mathf.SmoothStep(1f, 0f, Mathf.InverseLerp(.098f, .213f, blinkAge));
                for (int i = 0; i < 2; ++i)
                {
                    float side = i == 0 ? -1f : 1f;
                    var p = new Vector3(side * .0305f, 1.512f, .1025f);
                    var centre = Vector3.Lerp(h.MultiplyPoint3x4(p), n.MultiplyPoint3x4(p), .097f);
                    sockets[i].SetPositionAndRotation(centre, rotation);
                    var to = Vector3.Lerp(centre + rotation * Vector3.forward * 3, visitor, weight);
                    to = Vector3.Lerp(to, new Vector3(-11.718f, 1.173f, 11.158f), glance);
                    var aim = Quaternion.Inverse(rotation) * (to - centre);
                    var target = Quaternion.RotateTowards(Quaternion.identity, Quaternion.LookRotation(aim.sqrMagnitude < 1e-6f ? Vector3.forward : aim), 10f);
                    target = Quaternion.Euler(1.73f, side * 1.65f, 0f) * target;
                    pupils[i].localRotation = Quaternion.Slerp(pupils[i].localRotation, target, 1f - Mathf.Exp(-21 * dt));
                    upper[i].localRotation = Quaternion.Euler(23f * cover, 0, 0);
                    lower[i].localRotation = Quaternion.Euler(-13f * cover, 0, 0);
                    covers[i].Close(cover);
                }
            }
        }
    }
}
