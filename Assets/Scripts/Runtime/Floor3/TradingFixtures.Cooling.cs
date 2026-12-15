using System.Collections.Generic;
using HowToVibeCoder.Core;
using UnityEngine;

namespace HowToVibeCoder.Floor3
{
    internal sealed partial class TradingFixtures
    {
        private void Cooling()
        {
            var copper = Finish("Drawn copper", 173, 101, 69, .76f, .52f, .08f);
            var p = new ArchitecturalProfiles();
            foreach (Transform item in props)
            {
                if (item.name == "f3_coolant_tank") TankConnections(p, item, copper);
                if (item.name == "f3_power_cabinet")
                {
                    Vector3 On(float x, float y, float z) => item.TransformPoint(x, y, z);
                    p.Panel(ink, On(0, 1.04f, .176f), new(.772f, 1.801f, .005f), .015f, .002f, item.rotation);
                    p.Panel(nickel, On(.16f, 1.72f, .205f), new(.383f, .057f, .01f), .011f, .003f, item.rotation);
                    p.Panel(ink, On(-.24f, 1.65f, .207f), new(.141f, .272f, .015f), .019f, .004f, item.rotation);
                }
                if (item.name == "f3_valve_body") Elbows(p, item, copper);
                if (!item.TryGetComponent<Floor3Station>(out var station) ||
                    station.Kind != Floor3StationKind.CryoValve || !station.ValveHandle) continue;
                // All four spokes are identical, so a quarter turn used to
                // look unchanged. A ferrule on just one turns with the axle.
                var wheel = new ArchitecturalProfiles();
                wheel.Rod(brass, new(0, .076f, 0), new(0, .179f, 0), .017f, .003f);
                wheel.Panel(lining, new(0, .134f, .016f), new(.026f, .082f, .008f), .006f, .002f);
                wheel.Panel(ink, new(0, .156f, .021f), new(.022f, .009f, .003f), .003f, .001f);
                wheel.Install(station.ValveHandle, "Handwheel position key");
            }
            p.Install(structure, "Pump return lines and isolator seats");

            var ends = new ArchitecturalProfiles();
            foreach (var cable in props.GetComponentsInChildren<MeshFilter>())
            {
                if (cable.name != "f3_live_cable") continue;
                foreach (float x in new[] { -1.41f, 1.51f })
                {
                    Vector3 End(float dx) => cable.transform.TransformPoint(x + dx, .026f, 0);
                    ends.Rod(ink, End(-.024f), End(.024f), .021f, .002f);
                    ends.Rod(copper, End(-.013f), End(.013f), .022f, .002f);
                }
            }
            ends.Install(structure, "Crimps at the four cut ends");
        }

        private void TankConnections(ArchitecturalProfiles p, Transform tank, Material copper)
        {
            Vector3 Valve(float dx) => tank.TransformPoint(dx, .35f, 0);
            p.Rod(nickel, Valve(-.843f), Valve(-.743f), .073f, .006f, 12);
            p.Rod(brass, Valve(-.855f), Valve(-.821f), .066f, .004f, 6);
            p.Rod(ink, Valve(-.857f), Valve(-.85f), .034f, .002f, 6);

            // The straight trunk ends short of both the curved vessel and
            // the service doors. Stagger the couplings like the cast sockets.
            foreach (int side in new[] { -1, 1 })
            {
                Vector3 At(float z) => new(tank.position.x + side * .22f, .21f, z);
                p.Rod(copper, At(-18.613f), At(-18.275f), .055f);
                p.Rod(nickel, At(-18.418f), At(-18.27f), .088f, .008f, 20);
                p.Rod(brass, At(-18.451f), At(-18.411f), .073f, .004f, 8);
                p.Rod(ink, At(-18.637f), At(-18.576f), .066f, .005f);
                p.Rod(copper, At(-23.264f), At(-22.591f), .055f);
                p.Rod(ink, At(-22.631f), At(-22.566f), .066f, .005f);
                p.Rod(nickel, At(-23.26f), At(-23.213f), .103f, .006f, 20);
                p.Rod(brass, At(-23.224f), At(-23.164f), .072f, .004f, 8);
            }
        }

        private void Elbows(ArchitecturalProfiles p, Transform body, Material copper)
        {
            if (body.position.z < -19) TrimHatchFeet(body);
            foreach (int s in new[] { -1, 1 })
            {
                Vector3 At(float x, float y) => body.TransformPoint(x * s, y, 0);
                var bend = new Vector3[11];
                bend[0] = At(.649f, .12f);
                for (int i = 0; i <= 8; ++i)
                {
                    float angle = i * (Mathf.PI / 16);
                    bend[i + 1] = At(.702f + .088f * Mathf.Sin(angle), .032f + .088f * Mathf.Cos(angle));
                }
                bend[10] = At(.79f, 0);
                p.Rail(copper, bend, Vector3.forward, .055f);
                p.Rod(nickel, At(.648f, .12f), At(.704f, .12f), .067f, .004f);
                p.Rod(ink, At(.79f, -.002f), At(.79f, .031f), .099f, .005f, 20);
                p.Rod(brass, At(.79f, .023f), At(.79f, .047f), .071f, .003f, 12);
            }
        }

        private void TrimHatchFeet(Transform body)
        {
            if (!body.TryGetComponent<MeshFilter>(out var filter) || !filter.sharedMesh ||
                !filter.sharedMesh.isReadable || !body.TryGetComponent<MeshRenderer>(out var skin)) return;
            int slot = System.Array.FindIndex(skin.sharedMaterials,
                m => m && m.name.StartsWith("Gunmetal anodized", System.StringComparison.Ordinal));
            if (slot < 0 || slot >= filter.sharedMesh.subMeshCount) return;
            var trim = keep.Own(Object.Instantiate(filter.sharedMesh));
            trim.name = "Pump feet clear of hatch ring";
            var points = trim.vertices;
            foreach (int i in new HashSet<int>(trim.GetIndices(slot)))
                if (points[i].z > .14f && points[i].y < .081f)
                    points[i].z -= .106f;
            trim.vertices = points;
            trim.RecalculateBounds();
            filter.sharedMesh = trim;
        }
    }
}
