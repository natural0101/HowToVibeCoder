using System.Collections.Generic;
using HowToVibeCoder.Core;
using UnityEngine;

namespace HowToVibeCoder.Entities
{
    public sealed partial class LobbyDirectory
    {
        private void FinishWorksurfaces()
        {
            // Light from the mullion lamps and office grid used to burn out
            // whole lines of the screen print. Preserve the CAD mesh, UVs,
            // emission, off-state and glass bevel. Only the OLED face gets
            // the satin coating, shared by every display of that model.
            var films = new Dictionary<Material, Material>();
            Mesh grip = null;
            foreach (var root in gameObject.scene.GetRootGameObjects())
            {
                if (root != gameObject && root.name != "HR_Veronika_SanctuaryArchitecture") continue;
                foreach (var renderer in root.GetComponentsInChildren<MeshRenderer>(true))
                {
                    if (renderer.name == "Torus.012" && renderer.transform.parent &&
                        renderer.transform.parent.name == "porcelain_cup")
                    {
                        if (!renderer.TryGetComponent<MeshFilter>(out var handle) || renderer.isPartOfStaticBatch) continue;
                        if (!grip) grip = PorcelainHandle(renderer.sharedMaterial);
                        handle.sharedMesh = grip;
                        // The C section has no inner part submerged in the drink,
                        // so use probes, not the original complete torus' atlas.
                        renderer.lightmapIndex = -1;
                        handle.transform.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
                        continue;
                    }
                    if (renderer.name != "OLED assembly") continue;
                    var board = renderer.sharedMaterials;
                    for (int i = 0; i < board.Length; i++)
                    {
                        var display = board[i];
                        if (!display || !display.name.StartsWith("Screen_", System.StringComparison.Ordinal)) continue;
                        if (!films.TryGetValue(display, out var film))
                        {
                            film = new Material(display) { name = display.name + " low glare" };
                            if (film.HasProperty("roughnessFactor")) film.SetFloat("roughnessFactor", .54f);
                            if (film.HasProperty("_Smoothness")) film.SetFloat("_Smoothness", .46f);
                            _owned.Add(film);
                            films.Add(display, film);
                        }
                        board[i] = film;
                    }
                    renderer.sharedMaterials = board;
                }
            }
        }

        private Mesh PorcelainHandle(Material glaze)
        {
            var handle = new ArchitecturalProfiles();
            const int count = 24;
            var grip = new Vector3[count + 3];
            // Tapered porcelain, R35.6 at the heel and R39 at the lip.
            grip[0] = new Vector3(-.0346f, .027f, 0);
            for (int i = 0; i <= count; i++)
            {
                float a = Mathf.PI * i / count;
                grip[i + 1] = new Vector3(-.046f - .023f * Mathf.Sin(a), .052f - .025f * Mathf.Cos(a), 0);
            }
            grip[^1] = new Vector3(-.038f, .077f, 0);
            handle.Rail(glaze, grip, Vector3.forward, .0056f, 16);
            var mesh = handle.CreateMesh("Espresso / C loop");
            _owned.Add(mesh);
            return mesh;
        }
    }
}
