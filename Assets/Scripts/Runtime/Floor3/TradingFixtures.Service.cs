using System.Collections.Generic;
using HowToVibeCoder.Core;
using UnityEngine;

namespace HowToVibeCoder.Floor3
{
    internal sealed partial class TradingFixtures
    {
        private void Service()
        {
            var overflow = props.Find("DepartmentFunctionalFitout");
            if (overflow) Copier(overflow.Find("prop_xerox_printer"));
            var service = props.Find("West service wall");
            if (!service) return;
            var p = new ArchitecturalProfiles();
            foreach (Transform item in service)
            {
                if (item.name == "potted_plant_04" && Mathf.Abs(item.position.y - 1.025f) < .001f)
                    item.position -= .005f * Vector3.up;
                if (item.name is not ("Coffee wash" or "ToolSupply wash")) continue;
                // The slat tips are at X=-25.746, above the top shelf.
                // Run the stem to the trunnion behind the existing spot.
                var pivot = item.position - .13f * item.forward;
                var elbow = new Vector3(pivot.x, 3.071f, pivot.z);
                p.Panel(nickel, new(-25.731f, elbow.y, pivot.z), new(.166f, .221f, .065f),
                    .022f, .006f, Across);
                p.Panel(ink, new((-25.716f + pivot.x) * .5f, elbow.y, pivot.z),
                    new(pivot.x + 25.78f, .056f, .076f), .015f, .008f);
                p.Panel(brass, new((-25.693f + pivot.x) * .5f, elbow.y - .027f, pivot.z),
                    new(pivot.x + 25.699f, .006f, .046f), .002f, .001f);
                p.Rod(nickel, elbow, pivot, .023f);
                SpotHead(p, item);
            }
            // Silicone feet on the ceramic trays and on the upper tins.
            var tray = service.Find("Tea service");
            if (tray)
            {
                foreach (Transform item in tray)
                {
                    if (item.name != "f2_matcha_set") continue;
                    foreach (float x in new[] { -.12f, .12f })
                        p.Rod(ink, item.TransformPoint(x, .0155f, 0), item.TransformPoint(x, .021f, 0),
                            .038f, .001f, 20);
                }
            }
            var shelf = service.Find("f2_matcha_shelf");
            if (shelf)
                foreach (float x in new[] { -.90f, -.60f, -.20f, .60f, .90f })
                    p.Rod(ink, shelf.TransformPoint(x, 1.217f, .13f), shelf.TransformPoint(x, 1.2205f, .13f),
                        .049f, .001f, 20);
            p.Install(structure, "West aisle cantilevers and crockery pads");
        }

        // Turn the operating panel toward the aisle about the centre of
        // the actual footprint; the pivot is offset on the imported shell.
        private void Copier(Transform item)
        {
            if (!item || !item.TryGetComponent<BoxCollider>(out var footprint) ||
                !item.TryGetComponent<MeshFilter>(out var filter) || !filter.sharedMesh ||
                !filter.sharedMesh.isReadable) return;
            var mesh = keep.Own(Object.Instantiate(filter.sharedMesh));
            mesh.name = "West copier with aisle controls";
            var twice = 2 * footprint.center;
            var points = mesh.vertices;
            var normals = mesh.normals;
            var tangents = mesh.tangents;
            for (int i = 0; i < points.Length; ++i)
            {
                points[i].x = twice.x - points[i].x;
                points[i].z = twice.z - points[i].z;
                if (i < normals.Length) { normals[i].x *= -1; normals[i].z *= -1; }
                if (i < tangents.Length) { tangents[i].x *= -1; tangents[i].z *= -1; }
            }
            mesh.vertices = points;
            mesh.normals = normals;
            mesh.tangents = tangents;
            mesh.RecalculateBounds();
            filter.sharedMesh = mesh;
        }
    }
}
