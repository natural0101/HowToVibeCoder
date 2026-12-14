using HowToVibeCoder.Core;
using UnityEngine;

namespace HowToVibeCoder.Entities
{
    public sealed partial class LobbyDirectory
    {
        private Material _china, _coffee;

        private void BindRug(Transform sofa)
        {
            if (!_galleryRug) return;
            var rug = new ArchitecturalProfiles();
            var across = Quaternion.Euler(-90, 0, 0);
            void Weave(Material mat, float inset, float thickness, float radius) =>
                rug.Panel(mat, new Vector3(0, -.02f + thickness / 2, .674f),
                    new Vector3(3.38f - inset, 2.98f - inset, thickness), radius, .0008f, across);
            // Bind the cut pile with a narrow double return. Only the raised
            // face is visible where the furniture compresses the seven mm nap.
            Weave(_shell, 0, .003f, .233f);
            Weave(_galleryRug, .021f, .004f, .222f);
            Weave(_trim, .145f, .005f, .16f);
            Weave(_galleryRug, .167f, .006f, .149f);
            rug.Install(sofa, "Bound wool", false);
        }

        private void Pen(Transform table, Vector3 location, float yaw)
        {
            var form = new ArchitecturalProfiles();
            Vector3 P(float x) => new Vector3(x, .007f, 0);
            form.Rod(_shell, P(-.071f), P(.073f), .0065f, .002f);
            form.Rod(_trim, P(-.073f), P(-.066f), .007f);
            form.Rod(_trim, P(.021f), P(.026f), .007f, .001f);
            form.Rod(_binding, P(.026f), P(.079f), .007f);
            form.Rod(_trim, P(.077f), P(.081f), .0068f, .001f);
            form.Panel(_trim, new Vector3(.054f, .014f, 0), new Vector3(.047f, .002f, .0035f), .0009f, .0007f);
            var pen = Node(table, "Capped pen", location, yaw);
            form.Install(pen, "Lacquer and clip", false);
            GroundContact(pen, Vector3.up * .0008f, .284f, .036f);
        }

        private void Spectacles(Transform volume)
        {
            var wire = new ArchitecturalProfiles();
            var at = Node(volume, "Spectacles", new Vector3(.008f, .032f, -.048f), -8);
            for (int s = -1; s <= 1; s += 2)
            {
                var rim = new Vector3[33];
                for (int i = 0; i <= 32; ++i)
                {
                    float t = (i % 32) * Mathf.PI / 16;
                    rim[i] = new Vector3(.035f * s + .027f * Mathf.Cos(t), 0, .021f * Mathf.Sin(t));
                }
                wire.Rail(_trim, rim, Vector3.up, .0017f, 8);
                float y = s < 0 ? .004f : .008f;
                wire.Rod(_trim, new Vector3(.062f * s, 0, 0), new Vector3(.063f * s, y, 0), .002f, .0007f, 10);
                wire.Rail(_shell, new[] {
                    new Vector3(.063f * s, y, 0), new Vector3(.025f * s, y, -.009f),
                    new Vector3(-.039f * s, y, -.01f), new Vector3(-.049f * s, y, -.018f)
                }, Vector3.up, .002f, 8);
            }
            wire.Rail(_trim, new[] { new Vector3(-.009f, 0, .004f), Vector3.forward * .007f,
                new Vector3(.009f, 0, .004f) }, Vector3.up, .0016f, 8);
            wire.Install(at, "Folded wire frame", false);
        }

        private void Coffee(Transform table, Vector3 location, float yaw)
        {
            if (!_china)
            {
                _china = Finish(new Color32(239, 230, 215, 255), true);
                _china.SetFloat("_Metallic", .035f);
                _china.SetFloat("_Smoothness", .56f);
                _coffee = Finish(new Color32(72, 38, 21, 255), true);
                _coffee.SetFloat("_Metallic", .015f);
                _coffee.SetFloat("_Smoothness", .73f);
            }
            var cup = new ArchitecturalProfiles();
            var up = Quaternion.Euler(-90, 0, 0);
            cup.Shell(_china, Vector3.zero, up, (0, .077f, .077f, .038f),
                (.0025f, .096f, .096f, .0478f), (.006f, .141f, .141f, .07f),
                (.011f, .16f, .16f, .0798f), (.014f, .162f, .162f, .0808f),
                (.015f, .159f, .159f, .0793f), (.014f, .151f, .151f, .0753f),
                (.009f, .122f, .122f, .0609f), (.006f, .086f, .086f, .0428f));
            cup.Shell(_china, Vector3.zero, up,
                (.006f, .051f, .051f, .025f), (.01f, .056f, .056f, .0278f),
                (.013f, .054f, .054f, .0268f), (.016f, .06f, .06f, .0299f),
                (.026f, .073f, .073f, .0364f), (.04f, .083f, .083f, .0414f),
                (.067f, .089f, .089f, .0443f), (.076f, .092f, .092f, .0459f),
                (.078f, .09f, .09f, .0448f), (.077f, .086f, .086f, .0429f),
                (.068f, .084f, .084f, .0419f), (.062f, .082f, .082f, .0409f));
            cup.Rod(_coffee, Vector3.up * .062f, Vector3.up * .066f, .0419f, .0012f, 36);
            var handle = new Vector3[15];
            for (int i = 0; i < handle.Length; ++i)
            {
                float t = Mathf.PI * i / (handle.Length - 1);
                handle[i] = new Vector3(.036f + .029f * Mathf.Sin(t) + .004f * Mathf.Cos(t),
                    .048f + .017f * Mathf.Cos(t), 0);
            }
            cup.Rail(_china, handle, Vector3.forward, .0052f, 12);
            var china = Node(table, "Espresso", location, yaw);
            cup.Install(china, "Cup and saucer", false);
            GroundContact(china, Vector3.up * .0008f, .281f, .281f);
        }
    }
}
