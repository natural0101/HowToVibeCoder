using System.Collections.Generic;
using HowToVibeCoder.Core;
using UnityEngine;

namespace HowToVibeCoder.Entities
{
    public sealed partial class VibeCoderNPC
    {
        // Fit this instance to the swept hair, not to the wardrobe mannequin.
        // On this rig the head joint already leans forward by about 17 degrees.
        private static void FitGuruCrown(Transform crown)
        {
            var surface = crown.GetComponentInChildren<MeshRenderer>();
            if (!surface) return;
            var finishes = surface.sharedMaterials;
            int lining = System.Array.FindIndex(finishes, m => m && m.name == "CrownCardboardIn");
            if (lining < 0) return;

            var turn = Quaternion.Euler(-10f, 0f, 0f);
            var seat = new Vector3(.001f, .191f, -.076f);
            crown.SetLocalPositionAndRotation(seat + turn * Vector3.up * .025f, turn);
            crown.localScale = new Vector3(1.15f, 1f, 1.12f);

            var owner = crown.gameObject.AddComponent<ProfileResources>();
            var felt = owner.Own(RuntimeModelLoader.CreateUrpLitMaterial(
                new Color32(102, 27, 38, 255), .02f, .24f, new Color(.032f, .003f, .003f)));
            var gilt = owner.Own(RuntimeModelLoader.CreateUrpLitMaterial(
                new Color32(236, 173, 68, 255), .62f, .46f, new Color(.09f, .04f, .006f)));
            if (!felt || !gilt) return;
            finishes[lining] = felt;
            surface.sharedMaterials = finishes;

            // Rolled lower edge, soft sweatband and inner back to the gem seats.
            var path = new List<(Vector3 center, Vector3 outside)>(65);
            for (int i = 0; i < 64; ++i)
            {
                float a = i * (Mathf.PI / 32);
                float x = Mathf.Sin(a), z = Mathf.Cos(a);
                path.Add((new Vector3(.095f * x, 0, .114f * z),
                    new Vector3(.114f * x, 0, .095f * z).normalized));
            }
            path.Add(path[0]);
            var p = new ArchitecturalProfiles();
            p.Band(felt, path, -.040f, -.023f, -.023f, .004f, .005f);
            p.Band(gilt, path, -.029f, -.019f, -.005f, .0075f, .0034f);
            p.Band(felt, path, -.023f, .026f, -.012f, -.003f, .002f);
            p.Band(gilt, path, .024f, .029f, -.014f, .009f, .002f);
            p.Install(crown, "Bound coronet");
        }
    }
}
