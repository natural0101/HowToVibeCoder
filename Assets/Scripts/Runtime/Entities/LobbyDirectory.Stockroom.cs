using HowToVibeCoder.Core;
using UnityEngine;

namespace HowToVibeCoder.Entities
{
    public sealed partial class LobbyDirectory
    {
        private void Stockroom()
        {
            var counter = transform.Find("Arsenal_Shop_Counter");
            var board = transform.Find("Contract_Board");
            if (!counter || !board) return;
            // The imported 1.96 m wheeled easel went through the end of
            // the marble top. Fit the print and uprights to their own bay.
            // Keep the 1.60 m interaction shape and both header clips in situ.
            if (board.TryGetComponent<MeshFilter>(out var print) && print.sharedMesh &&
                board.TryGetComponent<MeshRenderer>(out var poster))
            {
                var easel = Node(board, "Reception easel", Vector3.zero);
                easel.localScale = new Vector3(.775f, 1, 1);
                easel.gameObject.layer = board.gameObject.layer;
                easel.gameObject.AddComponent<MeshFilter>().sharedMesh = print.sharedMesh;
                var copy = easel.gameObject.AddComponent<MeshRenderer>();
                copy.sharedMaterials = poster.sharedMaterials;
                copy.lightmapIndex = poster.lightmapIndex;
                copy.lightmapScaleOffset = poster.lightmapScaleOffset;
                copy.shadowCastingMode = poster.shadowCastingMode;
                poster.enabled = false;
            }

            var tray = new ArchitecturalProfiles();
            var paper = Finish(new Color32(211, 191, 157, 255), true);
            paper.SetFloat("_Metallic", 0);
            paper.SetFloat("_Smoothness", .21f);
            var calf = Finish(new Color32(55, 74, 65, 255), true);
            calf.SetFloat("_Metallic", .035f);
            var brass = _trim;
            var rubber = Finish(new Color32(43, 40, 37, 255), true);
            rubber.SetFloat("_Metallic", .06f);
            var flat = Quaternion.Euler(-90, 0, 0);
            var title = new Vector3(0, 3.202f, .14f);
            tray.Panel(_shell, title, new Vector3(2.612f, .401f, .11f), .077f, .016f);
            tray.Panel(brass, title + Vector3.back * .052f, new Vector3(2.585f, .379f, .02f), .07f, .006f);
            tray.Panel(_ink, title + Vector3.back * .062f, new Vector3(2.555f, .349f, .012f), .059f, .005f);
            Letter(Node(counter, "Stockroom fascia", title + Vector3.back * .068f), 0, 2.391f, .235f,
                Stop.None, "АРСЕНАЛ ВЕРОНИКИ", "VERONIKA'S ARSENAL", "维罗妮卡军火箱");

            // The five cream tags are already pitched into the counter top.
            // Pair them to the two shelf levels, without inventing retail prices.
            for (int i = 0; i < 5; i++)
            {
                string number = (i + 1).ToString();
                var tag = Node(counter, "Picking index", new Vector3((i - 2) * .83f, 1.1145f, -.5356f));
                tag.localRotation = Quaternion.Euler(110, 0, 0);
                Letter(tag, 0, .224f, .033f, Stop.None,
                    "<color=#261C14>A" + number + " / B" + number + "</color>");
                for (int j = 0; j < 2; j++)
                {
                    Vector3 pin = new((i - 2) * .816f, 1.68f + j * .64f, .209f);
                    tray.Panel(brass, pin, new Vector3(.142f, .054f, .012f), .008f, .003f);
                    tray.Panel(calf, pin + Vector3.back * .006f, new Vector3(.13f, .044f, .006f), .005f, .002f);
                    Letter(Node(counter, "Rack index", pin + Vector3.back * .007f), 0, .111f, .039f,
                        Stop.None, (j == 0 ? "A" : "B") + number);
                }
            }

            // Weighted letter trays with leather floors and a lowered front
            // scoop. A filled order, then an empty tray for the next order.
            for (int side = 0; side < 2; side++)
            {
                var at = new Vector3((side - 1) * 1.66f, 1.108f, -.275f);
                void Layer(Material m, Vector3 shift, float w, float d, float h, float r, float b) =>
                    tray.Panel(m, at + shift, new Vector3(w, d, h), r, b, flat);
                Layer(rubber, Vector3.up * .004f, .411f, .258f, .008f, .034f, .003f);
                Layer(_shell, Vector3.up * .014f, .437f, .283f, .014f, .042f, .006f);
                Layer(calf, Vector3.up * .022f, .421f, .267f, .006f, .038f, .002f);
                foreach (float x in new[] { -.211f, .211f })
                    Layer(_shell, new Vector3(x, .033f, .009f), .015f, .219f, .038f, .007f, .005f);
                Layer(_shell, new Vector3(0, .033f, .127f), .41f, .029f, .038f, .014f, .006f);
                Layer(brass, new Vector3(0, .025f, -.134f), .358f, .014f, .016f, .006f, .004f);
                if (side == 1) continue;
                Layer(paper, Vector3.up * .036f, .308f, .214f, .022f, .005f, .002f);
                Layer(calf, Vector3.up * .048f, .31f, .215f, .0025f, .004f, .001f);
                Layer(paper, new Vector3(-.078f, .050f, 0), .049f, .216f, .002f, .001f, .0006f);
                var folio = Node(counter, "Issue slip", at + new Vector3(.041f, .046f, 0));
                folio.localRotation = Quaternion.Euler(90, 0, 0);
                Letter(folio, 0, .135f, .038f, Stop.None, "ВЫДАЧА", "ISSUE", "发放");
            }

            // Counterfoil printer. The receipt is fed from the slot over
            // the roller; no fake active controls or gameplay markers.
            var origin = new Vector3(-.83f, 1.108f, -.264f);
            void PlateAt(Material finish, float y, float z, float w, float d, float h, float r, float bead) =>
                tray.Panel(finish, origin + new Vector3(0, y, z), new Vector3(w, d, h), r, bead, flat);
            PlateAt(rubber, .004f, 0, .238f, .225f, .008f, .032f, .003f);
            PlateAt(calf, .071f, 0, .264f, .252f, .128f, .037f, .017f);
            PlateAt(rubber, .134f, 0, .245f, .228f, .008f, .026f, .003f);
            PlateAt(calf, .154f, .026f, .252f, .182f, .034f, .026f, .009f);
            PlateAt(brass, .161f, -.063f, .171f, .013f, .014f, .006f, .003f);
            PlateAt(rubber, .167f, -.062f, .152f, .01f, .007f, .004f, .002f);
            var stub = origin + new Vector3(0, .166f, -.062f);
            var tilt = Quaternion.Euler(19, 0, 0);
            tray.Panel(paper, stub + tilt * (Vector3.up * .054f), new Vector3(.11f, .108f, .0012f),
                .002f, .0004f, tilt);
            var receipt = Node(counter, "Counterfoil", stub + tilt * new Vector3(0, .071f, .003f));
            receipt.localRotation = tilt;
            Letter(receipt, 0, .097f, .019f, Stop.None, "<color=#211914>HR / 01</color>");
            var slot = origin + Vector3.back * .126f;
            tray.Panel(brass, slot + Vector3.up * .08f, new Vector3(.175f, .031f, .012f), .014f, .004f);
            tray.Panel(rubber, slot + new Vector3(0, .08f, -.006f), new Vector3(.154f, .015f, .006f), .007f, .002f);
            tray.Install(counter, "Issue desk fittings");
        }
    }
}
