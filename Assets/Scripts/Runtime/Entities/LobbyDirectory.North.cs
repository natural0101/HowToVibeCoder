using System.Collections.Generic;
using HowToVibeCoder.Core;
using UnityEngine;

namespace HowToVibeCoder.Entities
{
    public sealed partial class LobbyDirectory
    {
        private void BuildNorthWay()
        {
            var gateRoot = transform.Find("NorthQuarantineGate");
            if (!gateRoot || !gateRoot.TryGetComponent<QuarantineGateController>(out var gate)) return;

            // The enamel stays in place. Only the amber lens follows the actual
            // interlock (including a restored game), not the HUD or an inventory event.
            var signals = new List<GameObject>(gate.ClearedSigns ?? System.Array.Empty<GameObject>());
            var standby = Finish(new Color32(145, 123, 92, 255), false);
            var lit = Finish(Amber, false);

            Transform Enamel(string name, Vector3 center, float width, float height)
            {
                var sign = Node(transform, name, center, 180f);
                Plate(sign, Vector3.zero, width, height, .042f, _shell);
                Plate(sign, Vector3.back * .022f, width - .018f, height - .018f, .008f, _trim);
                Plate(sign, Vector3.back * .027f, width - .041f, height - .041f, .006f, _ink);
                return Face(sign, 0, .031f);
            }

            void Direction(Transform face, float x, float y, int dir, bool turn)
            {
                var lens = Node(face, "Direction", new Vector3(x, y, 0));
                Plate(lens, Vector3.zero, .424f, .32f, .004f, standby);
                var light = Plate(lens, Vector3.back * .004f, .424f, .32f, .002f, lit).gameObject;
                light.SetActive(gate.IsOpen);
                signals.Add(light);
                var arrow = Node(lens, "Arrow", new Vector3(0, turn ? .04f : 0, -.009f));
                arrow.localScale = Vector3.one * .86f;
                Arrow(arrow, dir, _ink, 0);
                if (turn)
                    Plate(arrow, new Vector3(-dir * .1335f, -.072f, 0), .038f, .178f, .003f, _ink);
            }

            void Route(Transform face, int dir)
            {
                Letter(face, -dir * .235f, 2.084f, .257f, Stop.None,
                    "СЕВЕРНЫЙ ЛИФТ", "NORTH LIFT", "北侧电梯");
                Direction(face, dir * 1.095f, 0, dir, true);
            }

            // Coming out of reception, first go through the doorway and then left.
            // A right arrow here would send the player into the enclosed stairwell.
            Route(Enamel("North lift from HR", new Vector3(0, 3.18f, 5.36f), 2.76f, .452f), -1);

            // The ribbed walnut inset by KYC is 1.01 m wide. Its face is at
            // 0.56825 + 0.798 * 0.35 m after the stair landing fit.
            var corner = Enamel("North lift past KYC", new Vector3(3.73f, 1.858f, .868f), .956f, .837f);
            Letter(Node(corner, "North", Vector3.up * .278f), 0, .824f, .15f,
                Stop.None, "СЕВЕРНЫЙ", "NORTH", "北侧");
            Letter(Node(corner, "Lift", Vector3.up * .099f), 0, .804f, .215f,
                Stop.None, "ЛИФТ", "LIFT", "电梯");
            Direction(corner, 0, -.192f, -1, false);

            // Each return points inwards AFTER crossing its gate. Hang the
            // signs from the fixed lintels, clear of the moving glass and lens.
            foreach (int side in new[] { -1, 1 })
            {
                var sign = Enamel("North lift return", new Vector3(side * 7.05f, 2.908f, -7.195f), 2.76f, .452f);
                Route(sign, side);
                foreach (int clip in new[] { -1, 1 })
                    Plate(sign, new Vector3(clip * 1.08f, .265f, .091f), .036f, .146f, .119f, _trim);
            }
            gate.ClearedSigns = signals.ToArray();
        }
    }
}
