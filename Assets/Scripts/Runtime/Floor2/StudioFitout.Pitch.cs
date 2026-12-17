using HowToVibeCoder.Core;
using UnityEngine;

namespace HowToVibeCoder.Floor2
{
    internal sealed partial class StudioFitout
    {

        private void Pitch()
        {
            if (!roots.TryGetValue("DepartmentArenaAuthored", out var court)) return;
            // Aim one of the real track lights through the landing zone.
            // Find by name: the authored socket label itself contains a slash.
            if (roots.TryGetValue("Floor2_HR_Architecture", out var hall) && hall.Find("PitchTrack") is Transform track)
                foreach (var lamp in track.GetComponentsInChildren<Light>())
                {
                    if (lamp.name != "Stage crosslight 1/1" || lamp.type != LightType.Spot) continue;
                    lamp.transform.rotation = Quaternion.LookRotation(new Vector3(0, 1.24f, -15f) - lamp.transform.position);
                    lamp.range = 9.4f;
                    lamp.intensity = 39f;
                    lamp.spotAngle = 91f;
                    lamp.innerSpotAngle = 38f;
                    DepartmentLighting.KeyLight(lamp, new Color(.90f, .945f, 1f));
                    // A monitor can pass between this lamp and the actor.
                    lamp.shadowStrength = .52f;
                }
            foreach (string gate in new[] { "PitchEntry", "PitchExit" })
                foreach (string section in new[] { "MovingLeafLeft", "MovingLeafRight" })
                {
                    var leaf = court.Find(gate + "/" + section);
                    var band = leaf ? leaf.Find("SafetyBand") : null;
                    if (!band) continue;
                    // Independent of the extending trim. The clips remain
                    // inside the ends of the shorter, retracted bar.
                    var clips = new ArchitecturalProfiles();
                    float z = Mathf.Sign(band.localPosition.z) * .06375f;
                    foreach (int side in new[] { -1, 1 })
                        clips.Panel(nickel, new(side * .4f, -1.425f, z), new(.059f, .026f, .029f), .006f, .002f);
                    clips.Install(leaf, "Safety strip stand-offs");
                }

            var trim = new ArchitecturalProfiles();
            var hide = Finish("Pine leather", 57, 78, 70, .06f, .37f);
            trim.Panel(charcoal, new(-.48f, 1.0225f, -11.3f), new(.714f, .309f, .0052f), .032f, .001f, Flat);
            trim.Panel(brass, new(.43f, 1.0225f, -11.006f), new(.803f, .14f, .0052f), .012f, .001f, Flat);
            foreach (int side in new[] { -1, 1 })
            {
                float x = side * 2;
                trim.Panel(hide, new(x, .7525f, -20.01f), new(1.134f, .583f, .0052f), .038f, .001f, Flat);
                // The raised centre fits between the two rear feet of the
                // sign and carries the stack at its authored elevation.
                trim.Panel(charcoal, new(x, .7575f, -20.022f), new(.302f, .374f, .0052f), .012f, .001f, Flat);
                trim.Panel(brass, new(x, .7548f, -19.75f), new(1.054f, .005f, .0016f), .002f, .0005f, Flat);
            }
            trim.Install(props, "Intake feet and dossier blotters");
        }
    }
}
