using HowToVibeCoder.Core;
using HowToVibeCoder.Player;
using UnityEngine;

namespace HowToVibeCoder.Floor3
{
    public sealed partial class Floor3TradingStaff
    {
        private bool _clerk, _seen;
        private Transform _sheet, _host, _head;
        private Quaternion _headRest;
        private Mesh _ledger;
        private float _gesture, _attention, _check;
        private const float LeadIn = .65f, End = 3.65f;

        private static void InstallClerk(Floor3Director floor, Transform host)
        {
            if (!host) return;
            Vector3 at = new(-5f, 0f, 14.4f);
            if (Physics.CheckCapsule(at + Vector3.up * .32f, at + Vector3.up * 1.49f,
                .24f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) return;
            var clerk = new GameObject("Exchange clerk").AddComponent<Floor3TradingStaff>();
            clerk.transform.SetParent(floor.transform, false);
            clerk.transform.SetPositionAndRotation(at, Quaternion.Euler(0, -8f, 0));
            clerk._host = host;
            clerk._clerk = true;
            clerk._floor = floor;
            if (clerk.Setup(null, null, false, 1.78f, new Color(.95f, 1f, 1.03f))) return;
            clerk.gameObject.SetActive(false);
            Destroy(clerk.gameObject);
        }

        private bool PrepareSheet(Transform head)
        {
            if (!head) return false;
            _head = head;
            _headRest = head.localRotation;
            var stack = RuntimeModelLoader.TryInstantiateModel("Floor1_AAA", "intake_folders", transform);
            if (!stack) return false;
            _sheet = stack.transform;
            // The archive model is a stack. Keep the top clip board and one
            // sheaf only. The clip sits at the far end, the paper on top.
            foreach (var node in stack.GetComponentsInChildren<Transform>())
            {
                if (node.name is "Folder" or "Folder.001" or "Documents") node.gameObject.SetActive(false);
                if (node.name == "Clip") node.localPosition = new Vector3(-.008f, .039f, .135f);
                if (node.name == "Documents.001") node.localPosition = new Vector3(-.008f, .032f, .005f);
            }
            GroundClerk();
            PrintLedger();
            ReviewSheet();
            return true;
        }

        // Use the same soft patch as the other people in the hall. It belongs
        // to the actor: a missing rig must not leave a mark on the carpet.
        private void GroundClerk()
        {
            var existing = GameObject.Find("Floor3FixtureContacts")?.GetComponent<MeshRenderer>();
            if (!existing || !existing.sharedMaterial) return;
            var quad = Resources.GetBuiltinResource<Mesh>("Quad.fbx");
            if (!quad) return;
            var patch = new GameObject("Foot contact");
            patch.transform.SetParent(transform, false);
            patch.transform.SetLocalPositionAndRotation(new Vector3(0, .005f, .045f), Quaternion.Euler(90, 0, 0));
            patch.transform.localScale = new Vector3(.94f, .84f, 1f);
            patch.AddComponent<MeshFilter>().sharedMesh = quad;
            var renderer = patch.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = existing.sharedMaterial;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
        }

        // One mesh on the archived stationery. No floating UI or text per row.
        private void PrintLedger()
        {
            var board = _sheet.Find("Clipboard");
            if (!board || !board.TryGetComponent<MeshRenderer>(out var cover)) return;
            var vertices = new System.Collections.Generic.List<Vector3>();
            var indices = new System.Collections.Generic.List<int>();
            void Rule(float x, float z, float w, float h)
            {
                int i = vertices.Count;
                vertices.Add(new Vector3(x, 0, z));
                vertices.Add(new Vector3(x, 0, z + h));
                vertices.Add(new Vector3(x + w, 0, z + h));
                vertices.Add(new Vector3(x + w, 0, z));
                indices.Add(i); indices.Add(i+1); indices.Add(i+2);
                indices.Add(i); indices.Add(i+2); indices.Add(i+3);
            }
            Rule(-.089f, .085f, .075f, .012f);
            Rule(-.089f, .072f, .178f, .003f);
            for (int i = 0; i < 7; i++)
            {
                float z = .052f - i * .023f;
                Rule(-.089f, z, .043f + i % 3 * .012f, .004f);
                Rule(.009f, z, .028f, .004f);
                Rule(.052f, z, .037f, .004f);
            }
            Rule(.023f, -.119f, .066f, .002f);
            _ledger = new Mesh { name = "Exchange register" };
            _ledger.SetVertices(vertices);
            _ledger.SetTriangles(indices, 0);
            _ledger.RecalculateNormals();
            var ink = new GameObject("Register");
            ink.transform.SetParent(_sheet, false);
            ink.transform.localPosition = new Vector3(-.008f, .035f, .005f);
            ink.AddComponent<MeshFilter>().sharedMesh = _ledger;
            var renderer = ink.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = cover.sharedMaterial;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        private void OnDestroy()
        {
            if (_ledger) Destroy(_ledger);
        }

        private void ReviewSheet()
        {
            if (!_host) { gameObject.SetActive(false); return; }
            float dt = CampaignLiftTransition.IsActive ? 0f : Time.deltaTime;
            var player = PlayerFPSController.Instance;
            bool pending = !_floor.Briefed && _floor.FuseMask == 0 && !_floor.PowerOnline;
            if (dt > 0f && !_seen && player)
            {
                _seen = true;
                var entry = player.transform.position - _floor.RespawnPosition;
                if (!pending || entry.sqrMagnitude > 20f) _gesture = End;
            }
            // The save may be applied after the first frame of the new scene.
            // Catch up to an existing greeting, never restart an old one.
            if (_seen && dt > 0f)
            {
                float now = _floor.Elapsed;
                _gesture = now - _gesture > .25f ? Mathf.Min(End, now) : Mathf.Min(End, _gesture + dt);
            }
            float Beat(float a, float b) => Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(a, b, _gesture));
            float greeting = Beat(.08f, .5f) * Beat(End, 2.85f);
            float show = Beat(LeadIn, 1.4f) * Beat(3.43f, 2.6f);
            float look = Beat(.4f, 1.03f) * Beat(2.84f, 2.32f);
            float t = _floor.Elapsed;
            float breath = Mathf.Sin(2.38f * t);
            float read = Mathf.Repeat(t, 9.5f);
            float check = Mathf.SmoothStep(0, 1, (read - 5.2f) * 1.9f) *
                          Mathf.SmoothStep(0, 1, (8.4f - read) * 1.7f);
            _check = Mathf.MoveTowards(_check, _floor.FeedOnline ? 1f : check, dt * 2f);
            if (player)
            {
                Vector3 guest = transform.InverseTransformPoint(player.transform.position);
                _attention = Mathf.MoveTowardsAngle(_attention, Mathf.Clamp(
                    Mathf.Atan2(guest.x, guest.z) * Mathf.Rad2Deg, -45f, 45f), 150f * dt);
            }

            var toward = Vector3.ProjectOnPlane(_host.position - transform.position, Vector3.up).normalized;
            float hostYaw = Vector3.SignedAngle(transform.forward, toward, Vector3.up);
            float yaw = Mathf.Lerp(8f - 43f * _check, Mathf.Lerp(_attention, hostYaw, look), greeting);
            float pitch = 38f * (1f - greeting) * (1f - _check) + breath;
            var chest = Quaternion.AngleAxis(yaw * .29f, Vector3.up);
            _spine.rotation = chest * Quaternion.AngleAxis(2f + .7f * breath, transform.right) * _spineRest;
            _neck.localRotation = _neckRest;
            _head.localRotation = _headRest;
            var aim = Quaternion.AngleAxis(yaw * .71f, Vector3.up) *
                      Quaternion.AngleAxis(pitch, chest * transform.right);
            var headRest = _head.rotation;
            _neck.rotation = Quaternion.Slerp(Quaternion.identity, aim, .56f) * _neck.rotation;
            _head.rotation = aim * headRest;

            var facing = chest * transform.rotation;
            Vector3 World(float x, float y, float z) => transform.position + facing * new Vector3(x, y, z);
            var tilt = facing * Quaternion.Euler(-26f + breath + _check * 10f, -8f, 0f);
            _sheet.SetPositionAndRotation(World(.085f, 1.20f + breath * .006f - _check * .045f, .537f), tilt);
            var right = facing * Vector3.right;
            _right.Present(_sheet.TransformPoint(.057f, -.019f, -.114f),
                tilt * Quaternion.Euler(16f, -14f, -31f), right, 1f, true);

            float scan = Mathf.PingPong(read * (6f / 9.5f), 3f);
            scan = Mathf.Floor(scan) + Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.72f, 1f, scan % 1f));
            Vector3 row = _sheet.TransformPoint(-.084f, .0425f, .0545f - .023f * scan);
            var indicate = transform.position + Vector3.up * 1.315f + toward * .65f - transform.right * .10f;
            var open = Quaternion.LookRotation(toward, Vector3.up) * Quaternion.Euler(-9, 0, 136);
            var page = tilt * Quaternion.Euler(24, 62, 8);
            var finger = Quaternion.Slerp(page, open, show);
            // The short arc between the two palm frames would turn the hand
            // against the sleeve. Unwind about the pointing axis, keeping the
            // same path for the fingertip and the same two endpoint poses.
            finger *= Quaternion.AngleAxis(-360f * show, Vector3.forward);
            var line = Vector3.Lerp(page * Vector3.forward, open * Vector3.forward, show).normalized;
            var straighten = Quaternion.FromToRotation(finger * Vector3.forward, line);
            finger = Quaternion.Slerp(Quaternion.identity, straighten, .5f) * finger;
            _left.Present(Vector3.Lerp(row, indicate, show) + Vector3.up * (.115f * Mathf.Sin(Mathf.PI * show)),
                finger, right, -1f, false, show);
        }
    }
}
