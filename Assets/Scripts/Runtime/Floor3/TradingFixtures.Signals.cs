using System.Collections.Generic;
using HowToVibeCoder.Core;
using UnityEngine;

namespace HowToVibeCoder.Floor3
{
    internal sealed partial class TradingFixtures
    {
        private void Signals()
        {
            if (!roots.TryGetValue("F3_Gameplay", out var network)) return;
            var p = new ArchitecturalProfiles();
            // Trace the very same paired vertices used by the directional
            // lights. The guide retains its original material and state.
            foreach (string route in new[] { "Exchange inlay", "Quote inlay" })
            {
                var lamp = network.Find(route);
                if (!lamp || !lamp.TryGetComponent<MeshFilter>(out var filter)) continue;
                var vertices = filter.sharedMesh.vertices;
                var path = new List<(Vector3 center, Vector3 outside)>(vertices.Length / 2);
                for (int i = 0; i + 1 < vertices.Length; i += 2)
                {
                    Vector3 middle = .5f * (vertices[i] + vertices[i + 1]);
                    middle.y = 0;
                    path.Add((middle, (vertices[i + 1] - vertices[i]).normalized));
                }
                p.Band(ink, path, -.001f, .013f, -.059f, .059f, .002f);
                p.Band(brass, path, .011f, .0142f, -.055f, -.049f, .001f);
                p.Band(brass, path, .011f, .0142f, .049f, .055f, .001f);
                p.Band(nickel, path, .012f, .0137f, -.045f, .045f, .0008f);
                var arrow = lamp.Find("Pointer");
                if (!arrow) continue;
                foreach (Transform wing in arrow)
                {
                    var centre = wing.position;
                    centre.y = .004f;
                    p.Panel(ink, centre, new(.48f, .114f, .009f), .021f, .003f, wing.rotation);
                    p.Panel(brass, centre + .0034f * Vector3.up,
                        new(.47f, .1f, .0026f), .015f, .0009f, wing.rotation);
                }
            }

            // The ash crossbeam is 61 mm deep here. Seat each ferrule on
            // its underside rather than leaving the stems through the wood.
            var board = network.Find("Exchange directory");
            if (board)
            {
                foreach (Transform post in board)
                {
                    if (post.name != "Profile" || !post.TryGetComponent<MeshRenderer>(out var skin) ||
                        skin.bounds.size.y < 1f || skin.bounds.size.x > .04f) continue;
                    float gap = skin.bounds.max.y - 4.395f;
                    if (gap > 0)
                    {
                        float factor = 1 - gap / skin.bounds.size.y;
                        var scale = post.localScale;
                        scale.y *= factor;
                        post.localScale = scale;
                        post.position -= Vector3.up * (.5f * gap);
                    }
                    var axis = post.position;
                    axis.y = 4.404f;
                    p.Panel(nickel, axis - .008f * Vector3.up, new(.132f, .06f, .019f), .012f, .003f, Flat);
                    p.Rod(ink, axis - .072f * Vector3.up, axis - .014f * Vector3.up, .029f);
                    p.Rod(brass, axis - .075f * Vector3.up, axis - .056f * Vector3.up, .033f);
                }
            }
            p.Install(structure, "Recessed trading guides and directory mounts");
        }
    }
}
