using HowToVibeCoder.Core;
using UnityEngine;

namespace HowToVibeCoder.Floor4
{
    // Physical fixtures only. The changing destination highlights a useful route,
    // but no interaction or save depends on following that order.
    public sealed class SecurityDirectory : OfficeDirectory<SecurityDirectory.Stop>
    {
        public enum Stop { None, Reception, Log1, Log2, Log3, Key1, Key2 }
        private Floor4Director _floor;
        private Material _signal;

        internal static void Install(Floor4Director director)
        {
            if (director.TryGetComponent<SecurityDirectory>(out _)) return;
            var signs = director.gameObject.AddComponent<SecurityDirectory>();
            signs._floor = director;
            signs.Build();
            signs.Refresh();
        }

        internal static Stop NextLog(int mask) =>
            (mask & 1) == 0 ? Stop.Log1 : (mask & 2) == 0 ? Stop.Log2 :
            (mask & 4) == 0 ? Stop.Log3 : Stop.Reception;

        protected override Stop Destination()
        {
            if (_floor.Finished || _floor.IdentityVerified) return Stop.None;
            if (!_floor.LeaksSealed) return _floor.Briefed ? NextLog(_floor.AuditMask) : Stop.Reception;
            return (_floor.KeyMask & 1) == 0 ? Stop.Key1 : (_floor.KeyMask & 2) == 0 ? Stop.Key2 : Stop.None;
        }

        private void Build()
        {
            _latin = Typeface(RuntimeModelLoader.LoadFontOrBuiltin("01_Unbounded.ttf"));
            _shell = Finish(new Color32(41, 54, 60, 255), true);
            _trim = Finish(new Color32(174, 193, 195, 255), true);
            _ink = Finish(new Color32(19, 34, 41, 255), false);
            _signal = Finish(Amber, false);

            // The first rib has a clear opening up to y=4.17 m. Mount to its inner edge.
            var gate = Pendant("Visitor reception", new Vector3(0, 3.28f, 16), 180, 2.92f, .43f, 4.19f);
            var arrival = Face(gate, 0, .079f);
            Letter(arrival, -.20f, 2.27f, .30f, Stop.Reception, "БЮРО ДОПУСКА", "RECEPTION", "访客接待");
            Arrow(arrival, 1, _signal, 1.15f);
            var departure = Face(gate, 1, .079f);
            Letter(departure, .20f, 2.27f, .30f, Stop.Reception, "БЮРО ДОПУСКА", "RECEPTION", "访客接待");
            Arrow(departure, -1, _signal, 1.15f);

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
                bool key = station.Kind == Floor4StationKind.BiometricKey;
                if (!key && station.Kind != Floor4StationKind.AuditTerminal) continue;
                var t = station.transform;
                var mount = t.position - t.forward * (key ? .30f : .50f);
                var index = station.Index;
                var stop = key ? (index == 0 ? Stop.Key1 : Stop.Key2) : (Stop)((int)Stop.Log1 + index);
                Mast(mount, key, stop, index + 1, t.eulerAngles.y);
            }
        }

        // A short double-sided flag grows from the back of each terminal. Its base
        // stays outside the player ray to the screen and contains no colliders.
        private void Mast(Vector3 mount, bool key, Stop stop, int number, float yaw)
        {
            var post = Node(transform, "Audit mast " + stop, mount, yaw + 180f);
            float top = key ? 1.47f : 1.59f;
            float offset = key ? .07f : .14f;
            float mid = key ? 1.84f : 2.09f;
            float width = key ? .78f : 1.06f;
            Plate(post, new Vector3(0, top, offset), .16f, .035f, .092f, _shell);
            Plate(post, new Vector3(0, (mid + top) * .5f, offset), .045f, mid - top, .04f, _trim);
            var head = Node(post, "Nameplate", new Vector3(0, mid, offset));
            Plate(head, Vector3.zero, width, .266f, .098f, _trim);
            for (int i = 0; i < 2; i++)
            {
                var side = Face(head, i, .05f);
                Plate(side, Vector3.zero, width - .019f, .247f, .005f, _ink);
                Letter(side, 0, width - .08f, .17f, stop, (key ? "КЛЮЧ " : "ЖУРНАЛ ") + number,
                    (key ? "KEY " : "LOG ") + number, (key ? "密钥 " : "日志 ") + number);
            }
        }
    }
}
