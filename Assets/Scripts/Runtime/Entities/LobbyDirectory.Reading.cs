using HowToVibeCoder.Core;
using UnityEngine;

namespace HowToVibeCoder.Entities
{
    public sealed partial class LobbyDirectory
    {
        private Material _opal, _binding, _pages, _silk;

        private void ReadingLamp(Transform table, int arrangement = 0, float height = .44f)
        {
            if (!_opal)
            {
                _opal = Finish(new Color32(254, 211, 144, 255), true);
                _opal.SetFloat("_Metallic", 0);
                _opal.SetFloat("_Smoothness", .34f);
                _opal.EnableKeyword("_EMISSION");
                _opal.SetColor("_EmissionColor", new Color(1.48f, 1.17f, .81f));
                _binding = Finish(new Color32(37, 70, 67, 255), true);
                _binding.SetFloat("_Metallic", .075f);
                _binding.SetFloat("_Smoothness", .29f);
                _pages = Finish(new Color32(211, 191, 157, 255), true);
                _pages.SetFloat("_Metallic", 0);
                _pages.SetFloat("_Smoothness", .15f);
                _silk = Finish(new Color32(153, 43, 26, 255), true);
            }

            // Rechargeable brass standard, set into a weighted pad on the
            // walnut end. The opal bowl rolls under a shallow, stepped cap.
            bool right = arrangement == 2 || arrangement == 4 || arrangement == 5;
            float dir = right ? -1 : 1;
            var lamp = Node(table, "Reading light", new Vector3(-.382f * dir, height, .069f));
            var form = new ArchitecturalProfiles();
            var upright = Quaternion.Euler(-90, 0, 0);
            void Ring(Material mat, float bottom, float top, float radius, float bead) =>
                form.Rod(mat, Vector3.up * bottom, Vector3.up * top, radius, bead, 36);
            Ring(_ink, 0, .011f, .103f, .004f);
            Ring(_trim, .01f, .019f, .109f, .004f);
            Ring(_binding, .018f, .032f, .1f, .006f);
            Ring(_shell, .028f, .046f, .072f, .008f);
            Ring(_trim, .044f, .062f, .037f, .004f);
            Ring(_trim, .061f, .328f, .014f, .002f);
            Ring(_ink, .085f, .265f, .016f, .002f);
            Ring(_trim, .29f, .331f, .023f, .004f);
            form.Shell(_opal, Vector3.zero, upright,
                (.317f, .045f, .045f, .022f), (.319f, .065f, .065f, .032f),
                (.329f, .145f, .145f, .072f), (.349f, .218f, .218f, .108f),
                (.366f, .249f, .249f, .124f), (.381f, .257f, .257f, .128f),
                (.391f, .255f, .255f, .127f), (.397f, .245f, .245f, .122f));
            Ring(_trim, .389f, .402f, .143f, .005f);
            form.Shell(_shell, Vector3.zero, upright,
                (.401f, .271f, .271f, .135f), (.407f, .269f, .269f, .134f),
                (.425f, .219f, .219f, .109f), (.432f, .184f, .184f, .091f),
                (.436f, .157f, .157f, .078f));
            Ring(_trim, .434f, .444f, .052f, .004f);
            Ring(_binding, .443f, .454f, .03f, .005f);
            form.Install(lamp, "Opal bank light", false, renderOnly: true);
            GroundContact(lamp, Vector3.up * .0008f, .382f, .382f);
            float floor = arrangement is >= 1 and <= 4 ? -.012f : .002f;
            GroundContact(table, new Vector3(0, floor, 0), 1.86f, 1.17f);
            var light = Node(lamp, "Reading pool", new Vector3(0, .328f, 0)).gameObject.AddComponent<Light>();
            light.type = LightType.Point;
            light.range = 3.61f;
            light.color = new Color(1, .817f, .59f);
            light.intensity = .82f;
            light.shadows = LightShadows.None;

            if (arrangement is 1 or 3 or 5)
            {
                Coffee(table, new Vector3(arrangement == 5 ? -.271f : .155f, height,
                    arrangement == 3 ? -.112f : .038f), arrangement == 5 ? 211 : 37);
                if (arrangement == 3)
                    Coffee(table, new Vector3(.327f, height, .104f), -68);
                else if (arrangement == 1)
                    Pen(table, new Vector3(-.039f, height, -.088f), 72);
                return;
            }

            var book = Node(table, "Reading copy", new Vector3(.186f * dir, height, -.018f),
                arrangement == 6 ? 159 : table.position.x > 0 ? 11 : -14);
            var cover = new ArchitecturalProfiles();
            void Layer(Material mat, float x, float y, float z, float w, float h, float d, float r) =>
                cover.Panel(mat, new Vector3(x, y, z), new Vector3(w, h, d), r, d * .36f, upright);
            var cloth = arrangement == 2 ? _silk : arrangement == 6 ? _shell : _binding;
            Layer(cloth, 0, .002f, 0, .224f, .303f, .004f, .007f);
            Layer(_pages, .001f, .015f, 0, .214f, .291f, .022f, .004f);
            Layer(cloth, 0, .028f, 0, .224f, .303f, .004f, .007f);
            Layer(cloth, -.11f, .015f, 0, .013f, .303f, .03f, .006f);
            Layer(_trim, -.091f, .0302f, 0, .003f, .299f, .0007f, .001f);
            Layer(_trim, .009f, .0302f, .025f, .152f, .002f, .0007f, .0009f);
            Layer(_silk, .07f, .012f, -.16f, .014f, .046f, .001f, .001f);
            cover.Install(book, "Bound volume", false);
            GroundContact(book, Vector3.up * .0008f, .415f, .52f);
            var title = Node(book, "Cover title", new Vector3(.009f, .026f, .062f));
            title.localRotation = Quaternion.Euler(90, 0, 0);
            if (arrangement == 2)
                Letter(title, 0, .163f, .038f, Stop.None, "ТЕХДОЛГ", "TECH DEBT", "技术债");
            else if (arrangement == 4)
                Letter(title, 0, .159f, .038f, Stop.None, "ПЛАН Б", "PLAN B", "备选计划");
            else if (arrangement == 6)
                Letter(title, 0, .161f, .038f, Stop.None, "АРХИВ", "ARCHIVE", "档案");
            else Letter(title, 0, .151f, .038f, Stop.None, "СМЕНА", "SHIFT", "班次");

            if (arrangement == 4)
                Spectacles(book);
            if (arrangement == 2 || arrangement == 6)
                Pen(table, new Vector3(arrangement == 2 ? .074f : -.056f, height, .044f), arrangement == 2 ? 52 : 117);
        }
    }
}
