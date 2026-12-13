using System.Collections.Generic;
using HowToVibeCoder.Core;
using UnityEngine;

namespace HowToVibeCoder.Entities
{
    public sealed partial class LobbyDirectory
    {
        private void BuildEastWay()
        {
            var root = transform.Find("EastQuarantineGate");
            if (!root || !root.TryGetComponent<QuarantineGateController>(out var gate)) return;

            var signals = new List<GameObject>(gate.ClearedSigns ?? System.Array.Empty<GameObject>());
            var standby = Finish(new Color32(145, 123, 92, 255), false);
            var amber = Finish(Amber, false);

            Transform Plaque(string name, Vector3 center, float yaw, float width, float height)
            {
                var sign = Node(root, name, center, yaw);
                Plate(sign, Vector3.zero, width, height, .042f, _shell);
                Plate(sign, Vector3.back * .022f, width - .018f, height - .018f, .008f, _trim);
                Plate(sign, Vector3.back * .027f, width - .041f, height - .041f, .006f, _ink);
                return Face(sign, 0, .031f);
            }

            // A closed gate shows a dash instead of directing players at the glass.
            // ClearedSigns switches only after the leaves clear, including on load.
            void Lens(Transform face, float x, float scale, bool straight)
            {
                var lens = Node(face, "Direction", Vector3.right * x);
                lens.localScale = Vector3.one * scale;
                Plate(lens, Vector3.zero, .424f, .32f, .004f, standby);
                Plate(lens, Vector3.back * .003f, .171f, .033f, .002f, _ink);
                var lit = Plate(lens, Vector3.back * .006f, .424f, .32f, .002f, amber);
                var arrow = Node(lit, "Arrow", Vector3.back * .005f);
                arrow.localScale = Vector3.one * .86f;
                if (straight) arrow.localRotation = Quaternion.Euler(0, 0, 90);
                Arrow(arrow, 1, _ink, 0);
                lit.gameObject.SetActive(gate.IsOpen);
                signals.Add(lit.gameObject);
            }

            // Lobby side of the travertine pier over the cooler. From here the
            // arch plaque is hidden; right (-Z) leads past the pier to EastLineRack.
            var east = Plaque("East services", new Vector3(6.879f, 2.26f, 9.2f), 90f, 1.53f, .474f);
            Letter(Node(east, "Wing", Vector3.up * .101f), -.168f, .94f, .124f,
                Stop.None, "ВОСТОК", "EAST", "东翼");
            Letter(Node(east, "Service", Vector3.down * .067f), -.168f, 1.064f, .178f,
                Stop.None, "СЕРВЕРЫ", "SERVERS", "服务器");
            Lens(east, .532f, .84f, false);

            // Readable from either direction. Brackets meet the fixed lintel.
            var hr = Plaque("HR from east", new Vector3(9.805f, 2.908f, 14.5f), -90f, 2.57f, .452f);
            Letter(hr, -.223f, 1.935f, .257f, Stop.None, "ОТДЕЛ КАДРОВ", "HUMAN RESOURCES", "人力资源部");
            Lens(hr, 1.01f, 1f, true);
            var wing = Face(hr.parent, 1, .031f);
            Plate(wing, Vector3.forward * .009f, 2.552f, .434f, .008f, _trim);
            Plate(wing, Vector3.forward * .004f, 2.529f, .411f, .006f, _ink);
            Letter(wing, -.223f, 1.935f, .227f, Stop.None, "ВОСТОЧНОЕ КРЫЛО", "EAST WING", "东翼");
            Lens(wing, 1.01f, 1f, true);
            foreach (int side in new[] { -1, 1 })
                Plate(hr, new Vector3(side * 1.01f, .265f, .091f), .036f, .146f, .119f, _trim);

            gate.ClearedSigns = signals.ToArray();
        }
    }
}
