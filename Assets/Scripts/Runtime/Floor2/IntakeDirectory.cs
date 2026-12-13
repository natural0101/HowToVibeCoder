using HowToVibeCoder.Core;
using UnityEngine;

namespace HowToVibeCoder.Floor2
{
    // At the glass junction the existing door labels are edge-on to the visitor.
    public sealed class IntakeDirectory : OfficeDirectory<IntakeDirectory.Stop>
    {
        public enum Stop { None, Reception, Tray, Kitchen }
        private Floor2Director _floor;

        internal static void Install(Floor2Director floor)
        {
            if (!floor || !floor.EntryAnchor || floor.TryGetComponent<IntakeDirectory>(out _)) return;
            var signs = floor.gameObject.AddComponent<IntakeDirectory>();
            signs._floor = floor;
            signs.Build(floor.EntryAnchor.parent);
            signs.Refresh();
        }

        protected override Stop Destination() => _floor ? _floor.Wayfinding : Stop.None;

        private void Build(Transform props)
        {
            _latin = Typeface(RuntimeModelLoader.LoadFontOrBuiltin("01_Unbounded.ttf"));
            _shell = Finish(new Color32(32, 54, 43, 255), true);
            _trim = Finish(new Color32(194, 154, 95, 255), true);
            _ink = Finish(new Color32(18, 46, 37, 255), false);
            var ivory = Finish(Ivory, false);
            var board = Pendant("Intake junction", new Vector3(0, 3.09f, 11.6f), 180, 4.22f, .51f, 4.40f);
            for (int face = 0; face < 2; face++)
            {
                var side = Face(board, face, .079f);
                int dir = face == 0 ? 1 : -1;
                Arrow(side, dir, ivory, 1.80f);
                Arrow(side, -dir, ivory, 1.80f);
                Plate(side, Vector3.zero, .012f, .306f, .004f, _trim);
                Letter(side, .843f * dir, 1.40f, .316f, Stop.Reception, "АЛИСА", "ALICE", "爱丽丝");
                Letter(side, -.843f * dir, 1.40f, .316f, Stop.Kitchen, "КУХНЯ", "KITCHEN", "茶水间");
            }

            var tray = props ? props.Find("f2_intake_tray") : null;
            if (!tray) return;
            var lip = Node(transform, "Tray legend", tray.position + new Vector3(0,.078f,-.200f));
            Letter(lip, 0, .352f, .074f, Stop.Tray, "ЖАБЫЧИ  $1", "BUG-FROGS  $1", "漏洞蛙  $1");
            // Mounted directly to the flat mineral front, not to the curved end cap.
            var badge = Node(transform, "Onboarding", new Vector3(-11.34f, .826f, 9.359f));
            // Looking at the physical badge and looking into the tray address the same station.
            var intake = props.Find("F2_Station_intake");
            if (intake)
            {
                var target = Node(intake, "Onboarding front", intake.InverseTransformPoint(badge.position));
                var hit = target.gameObject.AddComponent<BoxCollider>();
                hit.isTrigger = true;
                hit.size = new Vector3(1.028f, .219f, .035f);
            }
            Plate(badge, Vector3.zero, 1.028f, .219f, .024f, _trim);
            Plate(badge, Vector3.back*.012f, 1.012f, .203f, .006f, _ink);
            var front = Face(badge, 0, .016f);
            Letter(front, 0, .937f, .15f, Stop.Tray, "ОНБОРДИНГ", "ONBOARDING", "入职办理");
        }
    }
}
