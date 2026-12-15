using System.Collections.Generic;
using HowToVibeCoder.Core;
using UnityEngine;

namespace HowToVibeCoder.Floor3
{
    internal sealed partial class TradingFixtures
    {
        // Keep the original material slots and transforms. The console uses
        // property blocks on these same renderers for the live quote chart.
        private void Exchange()
        {
            var pads = new Dictionary<Mesh, Mesh>();
            foreach (Transform item in props.GetComponentsInChildren<Transform>())
            {
                if (item.name is "f3_trading_terminal_0" or "f3_trading_terminal_1")
                    DeskPad(item, pads);
                else if (item.name == "memo_pad" && Mathf.Abs(item.position.y - .795f) < .0005f)
                    item.position += Vector3.up * .0035f;
                else if (item.name == "TapeHanger")
                    item.position -= Vector3.forward * .002f;
            }
            var p = new ArchitecturalProfiles();
            if (roots.TryGetValue("F3_Gameplay", out var gameplay))
            {
                foreach (Transform top in gameplay)
                {
                    bool rail = top.name == "Trading task rail";
                    if (!rail && top.name is not ("Exchange counter" or "Exchange feed")) continue;
                    foreach (Transform hanger in top)
                    {
                        if (hanger.name != "Profile" || !hanger.TryGetComponent<MeshRenderer>(out var stem) ||
                            stem.bounds.size.y < 1f || stem.bounds.size.x > .05f) continue;
                        var axis = hanger.position;
                        // Service panels are recessed 75 mm in the first two
                        // rows. The last row has a flat mineral ceiling.
                        bool recessed = rail && axis.z > 1f && (axis.x < -20 || Mathf.Abs(axis.x + 12.42f) < .01f);
                        axis.y = recessed ? 4.14f : 4.065f;
                        float bottom = rail ? 3.118f : stem.bounds.min.y;
                        float end = axis.y - .011f;
                        hanger.localScale = new Vector3(1, (end - bottom) / stem.bounds.size.y, 1);
                        hanger.position = new Vector3(axis.x, (end + bottom) * .5f, axis.z);
                        p.Panel(nickel, axis - .009f * Vector3.up, new(.094f, .094f, .018f), .015f, .004f, Flat);
                        p.Rod(ink, axis - .071f * Vector3.up, axis - .017f * Vector3.up, .029f);
                        p.Rod(brass, axis - .074f * Vector3.up, axis - .059f * Vector3.up, .033f);
                    }
                }
            }

            var key = structure.Find("ExchangeConcourse/RegisterWash");
            if (key)
            {
                var joint = key.position - key.forward * .13f;
                var crown = new Vector3(joint.x, 4.665f, joint.z);
                p.Rod(ink, crown, crown - .043f * Vector3.up, .106f, .008f, 24);
                p.Rod(nickel, crown - .04f * Vector3.up, joint, .018f);
                SpotHead(p, key);
            }
            if (roots.TryGetValue("Floor3_LocalTaskLighting", out var lamps))
            {
                var pin = lamps.Find("KristinaBriefingKey");
                if (pin)
                {
                    var eye = pin.position;
                    p.Rod(ink, eye + .067f * Vector3.up, eye + .032f * Vector3.up, .127f, .005f, 24);
                    p.Rod(nickel, eye + .034f * Vector3.up, eye + .023f * Vector3.up, .097f, .004f, 24);
                    p.Rod(glow, eye + .024f * Vector3.up, eye + .019f * Vector3.up, .079f, .002f, 24);
                }
                LightReadingLamps(lamps);
            }
            p.Install(structure, "Dealing floor ferrules and desk spot housings");
        }

        private void LightReadingLamps(Transform lampsRoot)
        {
            var lights = lampsRoot.GetComponentsInChildren<Light>();
            Light sample = System.Array.Find(lights, lamp => lamp.name == "TradingDeskLamp");
            if (!sample) return;
            var overflow = props.Find("DepartmentFunctionalFitout");
            if (!overflow) return;
            foreach (Transform lamp in overflow)
            {
                if (lamp.name != "f1_cad_desk_lamp") continue;
                var lens = lamp.TransformPoint(0, .200f, .042f);
                if (System.Array.Exists(lights, light => (light.transform.position - lens).sqrMagnitude < .0001f)) continue;
                var spot = Object.Instantiate(sample, lens, sample.transform.rotation, lampsRoot);
                spot.name = sample.name;
            }
        }

        private void SpotHead(ArchitecturalProfiles p, Transform lamp)
        {
            Vector3 Behind(float d) => lamp.position - lamp.forward * d;
            p.Rod(ink, Behind(.191f), Behind(.022f), .088f, .012f, 24);
            p.Rod(nickel, Behind(.054f), Behind(.029f), .091f, .004f, 24);
            p.Rod(glow, Behind(.026f), Behind(.016f), .071f, .003f, 24);
            var axis = lamp.right * .104f;
            p.Rod(brass, Behind(.13f) - axis, Behind(.13f) + axis, .023f);
        }

        private void DeskPad(Transform desk, Dictionary<Mesh, Mesh> pads)
        {
            if (!desk.TryGetComponent<MeshFilter>(out var filter) || !desk.TryGetComponent<MeshRenderer>(out var skin)) return;
            var original = filter.sharedMesh;
            if (!original || !original.isReadable) return;
            if (!pads.TryGetValue(original, out var updated))
            {
                var slot = System.Array.FindIndex(skin.sharedMaterials,
                    m => m && m.name.StartsWith("Deep forest upholstery", System.StringComparison.Ordinal));
                if (slot < 0 || slot >= original.subMeshCount) return;
                // The leather skin belongs under the mouse, not across the
                // key bed and monitor foot. Preserve edge radii in plan.
                var points = original.vertices;
                var ids = new HashSet<int>(original.GetIndices(slot));
                foreach (int i in ids)
                {
                    var v = points[i];
                    float x = Mathf.Clamp01((v.x + .61f) / .52f);
                    float z = Mathf.Clamp01((v.z + .115f) / .35f);
                    v.x += Mathf.Lerp(.08f, -.144f, x);
                    v.z += Mathf.Lerp(.125f, .091f, z);
                    v.y = .795f + (v.y - .7955f) / 7f;
                    points[i] = v;
                }
                updated = keep.Own(Object.Instantiate(original));
                updated.name = original.name + " with flush leather";
                updated.vertices = points;
                pads.Add(original, updated);
            }
            filter.sharedMesh = updated;
        }
    }
}
