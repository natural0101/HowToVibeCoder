using HowToVibeCoder.Core;
using UnityEngine;

namespace HowToVibeCoder.Floor4
{
    // Physical fixtures only. The changing destination highlights a useful route,
    // but no interaction or save depends on following that order.
    public sealed partial class SecurityDirectory : OfficeDirectory<SecurityDirectory.Stop>
    {
        public enum Stop { None, Reception, Log1, Log2, Log3, Key1, Key2, Node1, Node2, Node3, Archive, Compare, Polygraph }
        private Floor4Director _floor;
        private Material _signal;
        // The nine instrument screens and forms share this atlas with the signs.
        // Allocate only on the first request for Chinese, retaining one texture.
        protected override int ChineseAtlasSize => 2048;

        internal static void Install(Floor4Director director)
        {
            if (director.TryGetComponent<SecurityDirectory>(out _)) return;
            var signs = director.gameObject.AddComponent<SecurityDirectory>();
            signs._floor = director;
            signs.Build();
            signs.Instruments();
            signs.Refresh();
        }

        internal static Stop NextLog(int mask) =>
            (mask & 1) == 0 ? Stop.Log1 : (mask & 2) == 0 ? Stop.Log2 :
            (mask & 4) == 0 ? Stop.Log3 : Stop.Reception;

        internal static Stop NextNode(int mask) =>
            (mask & 1) == 0 ? Stop.Node1 : (mask & 2) == 0 ? Stop.Node2 :
            (mask & 4) == 0 ? Stop.Node3 : Stop.Archive;

        protected override Stop Destination()
        {
            if (_floor.Finished || _floor.BossActive || (_floor.Boss && _floor.Boss.Defeated)) return Stop.None;
            if (AuditFile.Enabled) return AuditFile.Guided(_floor);
            if (!_floor.LeaksSealed) return _floor.Briefed ? NextLog(_floor.AuditMask) : Stop.Reception;
            if (_floor.IdentityVerified) return NextNode(_floor.LaserMask);
            return (_floor.KeyMask & 1) == 0 ? Stop.Key1 : (_floor.KeyMask & 2) == 0 ? Stop.Key2 : Stop.None;
        }

        protected override bool PointsTo(Stop sign, Stop next) =>
            base.PointsTo(sign, next) || (next == Stop.Compare && sign == Stop.Reception);

        private void Build()
        {
            _latin = Typeface(RuntimeModelLoader.LoadFontOrBuiltin("01_Unbounded.ttf"));
            _shell = Finish(new Color32(41, 54, 60, 255), true);
            _trim = Finish(new Color32(174, 193, 195, 255), true);
            _ink = Finish(new Color32(19, 34, 41, 255), false);
            _signal = Finish(Amber, false);

            var duty = Node(transform, "Duty desk lettering", new Vector3(-6.587f, 2.207f, 14), 270);
            Letter(duty, 0, 1.83f, .206f, Stop.None,
                "ДЕЖУРНЫЙ СБ", "SECURITY DESK", "安保值班台");

            // The first rib has a clear opening up to y=4.17 m. Mount to its inner edge.
            var gate = Pendant("Visitor reception", new Vector3(0, 3.28f, 16), 180, 2.92f, .43f, 4.19f);
            var arrival = Face(gate, 0, .079f);
            Letter(arrival, -.20f, 2.27f, .30f, Stop.Reception, "БЮРО ДОПУСКА", "RECEPTION", "访客接待");
            Arrow(arrival, 1, _signal, 1.15f);
            var departure = Face(gate, 1, .079f);
            Letter(departure, .20f, 2.27f, .30f, Stop.Reception, "БЮРО ДОПУСКА", "RECEPTION", "访客接待");
            Arrow(departure, -1, _signal, 1.15f);

            var archive = Pendant("Archive access", new Vector3(0, 3.62f, -8), 180, 2.26f, .37f, 4.19f);
            Letter(Face(archive, 0, .079f), 0, 2.05f, .26f, Stop.Archive, "АРХИВ NDA", "NDA ARCHIVE", "保密档案室");

            // Seal both cut ends of the powder-coated wall at the new 4 m opening.
            var frame = Node(transform, "West reveal", new Vector3(-7, 0, 18), 90);
            foreach (float x in new[] { -1.97f, 1.97f })
            {
                Plate(frame, new Vector3(x, 2.4f, .04f), .095f, 4.80f, .375f, _shell);
                Plate(frame, new Vector3(x, 1.68f, .232f), .028f, 3.29f, .014f, _signal);
            }
            Plate(frame, new Vector3(0, 4.72f, .04f), 3.9f, .16f, .36f, _shell);
            Plate(frame, new Vector3(0, 4.63f, .04f), 3.64f, .025f, .095f, _signal);
            var spot = Node(frame, "Visitor wash", new Vector3(0, 4.60f, .04f)).gameObject.AddComponent<Light>();
            spot.transform.LookAt(new Vector3(-7, 0, 17.9f));
            spot.type = LightType.Spot;
            spot.color = new Color(1f, .80f, .54f);
            spot.range = 5.85f;
            spot.spotAngle = 72;
            spot.innerSpotAngle = 36;
            spot.intensity = 12f;

            // Both cables terminate in the oak acoustic cloud, not the distant ceiling.
            var desk = Pendant("Viktoria desk", new Vector3(-12.28f, 2.69f, 14.22f), 245, 2.16f, .36f, 3.88f);
            Letter(Face(desk, 0, .079f), 0, 1.95f, .25f, Stop.Reception, "ВИКТОРИЯ", "VIKTORIA", "维多利亚");
            Letter(Face(desk, 1, .079f), 0, 1.95f, .25f, Stop.Reception, "АУДИТ", "AUDIT", "审计");

            foreach (var station in FindObjectsByType<Floor4Station>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (station.gameObject.scene != gameObject.scene) continue;
                bool reader = station.Kind is Floor4StationKind.BiometricKey or Floor4StationKind.LaserNode;
                if (!reader && station.Kind != Floor4StationKind.AuditTerminal) continue;
                var t = station.transform;
                var mount = t.position - t.forward * (reader ? .30f : .50f);
                var index = station.Index;
                var first = station.Kind switch
                {
                    Floor4StationKind.BiometricKey => Stop.Key1,
                    Floor4StationKind.LaserNode => Stop.Node1,
                    _ => Stop.Log1
                };
                Mast(mount, first, index, t.eulerAngles.y);
            }
        }

        // A short double-sided flag grows from the back of each terminal. Its base
        // stays outside the player ray to the screen and contains no colliders.
        private void Mast(Vector3 mount, Stop first, int index, float yaw)
        {
            bool reader = first != Stop.Log1;
            var stop = (Stop)((int)first + index);
            int number = index + 1;
            var words = first switch
            {
                Stop.Key1 => ("КЛЮЧ ", "KEY ", "密钥 "),
                Stop.Node1 => ("УЗЕЛ ", "NODE ", "节点 "),
                _ => ("ЖУРНАЛ ", "LOG ", "日志 ")
            };
            var post = Node(transform, "Audit mast " + stop, mount, yaw + 180f);
            float top = reader ? 1.47f : 1.59f;
            float offset = reader ? .07f : .063f;
            float mid = reader ? 1.84f : 2.09f;
            float width = reader ? .78f : 1.06f;
            Plate(post, new Vector3(0, top, offset), .16f, .035f, .092f, _shell);
            Plate(post, new Vector3(0, (mid + top) * .5f, offset), .045f, mid - top, .04f, _trim);
            var head = Node(post, "Nameplate", new Vector3(0, mid, offset));
            Plate(head, Vector3.zero, width, .266f, .098f, _trim);
            for (int i = 0; i < 2; i++)
            {
                var side = Face(head, i, .05f);
                Plate(side, Vector3.zero, width - .019f, .247f, .005f, _ink);
                Letter(side, 0, width - .08f, .17f, stop, words.Item1 + number,
                    words.Item2 + number, words.Item3 + number);
            }
        }
    }
}
