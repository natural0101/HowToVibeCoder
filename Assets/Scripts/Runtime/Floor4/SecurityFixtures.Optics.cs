using HowToVibeCoder.Core;
using UnityEngine;

namespace HowToVibeCoder.Floor4
{
    internal sealed partial class SecurityFixtures
    {
        private void Optics()
        {
            // The original pin light was behind the barrel when viewed
            // from the floor. Use a single recessed annular light pipe on
            // the same submesh: one response, with the original timing.
            var lamp = keep.Own(new Material(Shader.Find("Universal Render Pipeline/Unlit"))
                { name = "Security interlock light guide" });
            Mesh shared = null;
            var metal = new ArchitecturalProfiles();
            foreach (Transform eye in hall)
            {
                if (eye.name != "f4_security_camera" ||
                    !eye.TryGetComponent<MeshFilter>(out var filter) ||
                    !eye.TryGetComponent<MeshRenderer>(out var face) ||
                    !filter.sharedMesh || !filter.sharedMesh.isReadable) continue;
                var inks = face.sharedMaterials;
                int slot = System.Array.FindIndex(inks, m => m &&
                    m.name.StartsWith("Security interlock", System.StringComparison.Ordinal));
                if (slot < 0 || slot >= filter.sharedMesh.subMeshCount) continue;
                if (!shared)
                {
                    var path = new Vector3[41];
                    for (int i = 0; i < path.Length; ++i)
                    {
                        float a = Mathf.PI * 2 * (i % 40) / 40;
                        path[i] = new(.066f * Mathf.Cos(a), .15f + .066f * Mathf.Sin(a), .398f);
                    }
                    var light = new ArchitecturalProfiles();
                    light.Rail(lamp, path, Vector3.forward, .006f, 10);
                    var ring = light.CreateMesh("Optical light pipe");
                    var parts = new CombineInstance[filter.sharedMesh.subMeshCount];
                    for (int i = 0; i < parts.Length; ++i)
                        parts[i] = new CombineInstance
                        {
                            mesh = i == slot ? ring : filter.sharedMesh,
                            subMeshIndex = i == slot ? 0 : i
                        };
                    shared = keep.Own(new Mesh { name = "Bound signal lens" });
                    shared.CombineMeshes(parts, false, false);
                    Object.Destroy(ring);
                }
                filter.sharedMesh = shared;
                inks[slot] = lamp;
                face.sharedMaterials = inks;

                // Physical compression flange, then a short focus collar.
                // The original optical glass at z .405 stays unobstructed.
                Vector3 Along(float depth) => eye.TransformPoint(0, .15f, depth);
                metal.Rod(black, Along(.323f), Along(.339f), .071f, .003f, 28);
                metal.Rod(nickel, Along(.337f), Along(.345f), .068f, .001f, 28);
                metal.Rod(black, Along(.364f), Along(.393f), .0685f, .002f, 32);
                metal.Rod(nickel, Along(.378f), Along(.382f), .069f, .0008f, 32);
            }
            metal.Install(hall, "Camera mounts and lens collars");
        }
    }
}
