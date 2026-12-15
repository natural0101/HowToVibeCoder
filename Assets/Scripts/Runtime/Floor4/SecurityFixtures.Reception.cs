using HowToVibeCoder.Core;
using UnityEngine;

namespace HowToVibeCoder.Floor4
{
    internal sealed partial class SecurityFixtures
    {
        private void Reception()
        {
            var p = new ArchitecturalProfiles();
            foreach (Transform item in props)
            {
                if (item.name.StartsWith("audit_terminal_", System.StringComparison.Ordinal))
                {
                    p.Panel(black, item.TransformPoint(0, 1.16125f, -.05f),
                        new(.19f, .17f, .004f), .015f, .001f, item.rotation * Flat);
                    p.Panel(black, item.TransformPoint(-.2f, 1.19875f, .16f),
                        new(.082f, .092f, .004f), .009f, .001f, item.rotation * Flat);
                }
                else if (item.name == "f4_biometric_reader")
                {
                    p.Panel(black, item.TransformPoint(0, 1.30f, .103f),
                        new(.278f, .258f, .008f), .021f, .002f, item.rotation);
                }
                else if (item.name is "F4_PersonalKeys" or "F4_ServiceReplay" or "F4_Polygraph" or
                    "F4_Archive" or "F4_Balcony")
                {
                    var sheet = item.Find(item.name + "SatinPlate");
                    if (sheet && sheet.TryGetComponent<MeshRenderer>(out var plate)) plate.sharedMaterial = enamel;
                }
            }

            // The polygraph sign stands off its black steel transom.
            foreach (float x in new[] { -14.118f, -15.882f })
                foreach (float y in new[] { 2.553f, 2.747f })
                    p.Rod(nickel, new(x, y, -3.902f), new(x, y, -3.893f), .008f, .001f);

            // A rolled, bronze-lined end on the partition at the office
            // entrance. Unlike reception, the opposite end is the back
            // wall. Keep the existing clear width and rail height.
            p.Panel(black, new(7.044f, 2.399f, 20.013f), new(.392f, 4.80f, .064f), .028f, .008f);
            p.Panel(nickel, new(7.044f, 2.445f, 20.043f), new(.34f, 4.659f, .027f), .025f, .006f);
            p.Panel(black, new(7.044f, 2.446f, 20.058f), new(.309f, 4.619f, .019f), .021f, .005f);
            p.Panel(bronze, new(7.044f, 1.04f, 20.071f), new(.32f, .057f, .016f), .012f, .004f);
            foreach (float x in new[] { 6.938f, 7.15f })
                p.Panel(opal, new(x, 2.731f, 20.070f), new(.021f, 3.153f, .014f), .008f, .004f);
            p.Panel(black, new(7.044f, .069f, 20.037f), new(.393f, .138f, .103f), .015f, .004f);
            p.Install(hall, "Reception end caps and instrument gaskets");

            var waiting = hall.Find("AuditIsland");
            if (!waiting) return;
            var loop = waiting.Find("porcelain_cup/Torus.012");
            if (loop && loop.TryGetComponent<MeshFilter>(out var filter) &&
                loop.TryGetComponent<MeshRenderer>(out var ceramic) && !ceramic.isPartOfStaticBatch)
            {
                // Both ends meet the tapered sidewall, not the espresso.
                var grip = new ArchitecturalProfiles();
                var path = new Vector3[27];
                path[0] = new(-.0346f, .027f, 0);
                for (int i = 0; i <= 24; ++i)
                {
                    float a = Mathf.PI * i / 24;
                    path[i + 1] = new Vector3(-.046f - .023f * Mathf.Sin(a), .052f - .025f * Mathf.Cos(a), 0);
                }
                path[^1] = new(-.038f, .077f, 0);
                grip.Rail(ceramic.sharedMaterial, path, Vector3.forward, .0056f);
                filter.sharedMesh = keep.Own(grip.CreateMesh("Bound porcelain loop"));
                ceramic.lightmapIndex = -1;
                loop.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
            }
            var source = waiting.Find("WaitingTable");
            if (source && source.TryGetComponent<Light>(out var first))
            {
                float energy = first.intensity;
                source.position = new Vector3(-21.08f, 2.138f, 18.9f);
                source.LookAt(new Vector3(-20.87f, .43f, 18.857f));
                first.intensity = energy * .41f;
                var second = Object.Instantiate(first, waiting);
                second.name = "High pendant";
                second.transform.position = new Vector3(-19.92f, 2.358f, 18.9f);
                second.transform.LookAt(new Vector3(-20.09f, .43f, 18.901f));
                second.intensity = energy * .59f;
            }
        }
    }
}
