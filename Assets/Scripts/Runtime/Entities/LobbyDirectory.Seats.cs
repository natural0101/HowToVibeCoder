using System.Collections.Generic;
using HowToVibeCoder.Core;
using UnityEngine;

namespace HowToVibeCoder.Entities
{
    public sealed partial class LobbyDirectory
    {
        private readonly List<(InteractableStation desk, GameObject idle, GameObject lit)> _deskSigns = new();

        // The regular office rows are scenery. No gameplay NPC, animator, update,
        // AI quota, earnings or save entry. Only the four marked desks accept hires.
        private void SeatOfficeForms()
        {
            var rows = transform.Find("OfficeProps_347");
            if (!rows || LevelDesignStageConfig.HideAllCharacters) return;
            var typing = Resources.Load<GameObject>("F1DeskFormType");
            var mouse = Resources.Load<GameObject>("F1DeskFormMouse");
            var distant = Resources.Load<GameObject>("F1DeskFormFar");
            var mouseFar = Resources.Load<GameObject>("F1DeskFormMouseFar");
            if (!typing || !mouse || !distant || !mouseFar)
            {
                Debug.LogError("Missing office mannequin meshes");
                return;
            }
            int index = 0;
            foreach (Transform desk in rows)
            {
                bool paired = desk.name.EndsWith("_DualMonitorDesk", System.StringComparison.Ordinal);
                if (paired || desk.name.EndsWith("_MeetingDesk", System.StringComparison.Ordinal))
                {
                    // Local datum of the 0.92-scale assembly. The badge clip
                    // clears the PC feet; forms retain their original anchors.
                    LayPass(desk, new Vector3(.46f, .752811f, -.18f), 158f);
                    var pad = desk.Find("memo_pad");
                    if (pad) pad.localPosition = new Vector3(-.531f, .7535f, -.282f);
                }
                if (!paired)
                {
                    if (desk.name.EndsWith("_MeetingDesk", System.StringComparison.Ordinal)) FitDesk(desk);
                    continue;
                }
                var chair = desk.Find("f1_ergo_chair");
                if (!chair || !desk.Find("f1_keyboard_75") || chair.Find("Desk form")) continue;
                var form = new GameObject("Desk form").transform;
                form.SetParent(desk, false);
                // Keep hands on the keys despite the small authored chair offset.
                form.localPosition = new Vector3(chair.localPosition.x * .3f, 0f, chair.localPosition.z);
                form.SetParent(chair, true);
                bool usingMouse = index++ % 3 == 1;
                FitDesk(desk, usingMouse, chair.localPosition.x);
                var near = Instantiate(usingMouse ? mouse : typing, form, false);
                var far = Instantiate(usingMouse ? mouseFar : distant, form, false);
                var lod = form.gameObject.AddComponent<LODGroup>();
                lod.SetLODs(new[] {
                    new LOD(.086f, near.GetComponentsInChildren<Renderer>()),
                    new LOD(.008f, far.GetComponentsInChildren<Renderer>())
                });
                lod.RecalculateBounds();
            }
        }

        private void BuildSeatIndicators()
        {
            SeatOfficeForms();
            // The brass uprights belong to the shared glass spine, not the individual desks.
            var posts = new List<Transform>();
            foreach (Transform child in transform)
                if (child.name == "BenchBrassPost") posts.Add(child);

            var lens = Finish(Amber, false);
            foreach (Transform desk in transform)
            {
                if (!desk.TryGetComponent<InteractableStation>(out var station) ||
                    station.Kind != StationKind.GalleyWorkstation || !desk.Find(InteractableStation.WorkSeat)) continue;

                FitDesk(desk);
                var anchor = desk.TransformPoint(new Vector3(-1.03f, 1.535f, .535f));
                foreach (var post in posts)
                {
                    if ((anchor - post.position).sqrMagnitude > .05f * .05f) continue;
                    BuildDeskSign(station, desk.InverseTransformPoint(post.position), lens);
                    break;
                }
            }
        }

        private void BuildDeskSign(InteractableStation station, Vector3 anchor, Material lens)
        {
            // Clamp the blade to the chair side of the upright. Turn it towards the
            // approach from the beacon without covering the monitors or the sightline over the rail.
            var mount = Node(station.transform, "Desk reservation", anchor);
            Plate(mount, Vector3.back * .043f, .046f, .13f, .018f, _trim);
            Plate(mount, Vector3.back * .071f, .032f, .096f, .043f, _shell);
            var hinge = Node(mount, "Swivel", Vector3.back * .091f, 50f);
            var blade = Plate(hinge, Vector3.right * .309f, .63f, .164f, .036f, _shell);
            Plate(blade, Vector3.back * .019f, .622f, .156f, .006f, _trim);
            Plate(blade, Vector3.back * .023f, .608f, .142f, .004f, _ink);

            var idle = Face(blade, 0, .025f);
            string number = (_deskSigns.Count + 1).ToString("00");
            string Etch(string title) => "<color=#CFA873>" + title + " " + number + "</color>";
            Letter(idle, 0, .43f, .083f, Stop.None, Etch("МЕСТО"), Etch("DESK"), Etch("工位"));

            var lit = Face(blade, 0, .025f);
            Plate(lit, new Vector3(-.278f, 0, -.002f), .018f, .103f, .006f, lens);
            Letter(lit, .018f, .521f, .113f, Stop.None, "СВОБОДНО", "AVAILABLE", "空闲");
            Plate(lit, new Vector3(0, -.081f, .025f), .38f, .006f, .017f, lens);
            var wash = Node(lit, "Task wash", new Vector3(0, -.088f, .025f));
            var target = station.transform.TransformPoint(new Vector3(-.44f, .75f, -.1f));
            wash.rotation = Quaternion.LookRotation(target - wash.position);
            var light = wash.gameObject.AddComponent<Light>();
            light.type = LightType.Spot;
            light.color = new Color32(255, 207, 142, 255);
            light.intensity = .09f;
            light.range = 1.12f;
            light.spotAngle = 72f;
            light.innerSpotAngle = 34f;
            light.shadows = LightShadows.None;
            lit.gameObject.SetActive(false);
            _deskSigns.Add((station, idle.gameObject, lit.gameObject));
        }

        private void RefreshSeatIndicators(GameStateManager game)
        {
            bool carrying = game && game.CurrentFloor == 1 && game.WestUnlocked && (game.CarriedCoder as VibeCoderNPC);
            for (int i = 0; i < _deskSigns.Count; i++)
            {
                var sign = _deskSigns[i];
                if (!sign.desk) continue;
                if (_vacancy != null && i < _vacancy.Length && _vacancy[i])
                {
                    var r = _vacancy[i];
                    var finish = sign.desk.IsOccupied ? _assigned : _free;
                    if (r.sharedMaterial != finish) r.sharedMaterial = finish;
                }
                bool available = carrying && sign.desk.isActiveAndEnabled && !sign.desk.IsOccupied;
                if (sign.lit.activeSelf == available) continue;
                sign.idle.SetActive(!available);
                sign.lit.SetActive(available);
            }
        }
    }
}
