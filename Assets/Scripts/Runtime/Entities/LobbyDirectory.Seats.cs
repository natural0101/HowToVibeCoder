using System.Collections.Generic;
using HowToVibeCoder.Core;
using UnityEngine;

namespace HowToVibeCoder.Entities
{
    public sealed partial class LobbyDirectory
    {
        private readonly List<(InteractableStation desk, GameObject idle, GameObject lit)> _deskSigns = new();

        private void BuildSeatIndicators()
        {
            // The brass uprights belong to the shared glass spine, not the individual desks.
            var posts = new List<Transform>();
            foreach (Transform child in transform)
                if (child.name == "BenchBrassPost") posts.Add(child);

            var lens = Finish(Amber, false);
            foreach (Transform desk in transform)
            {
                if (!desk.TryGetComponent<InteractableStation>(out var station) ||
                    station.Kind != StationKind.GalleyWorkstation || !desk.Find(InteractableStation.WorkSeat)) continue;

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
            // approach from the laptop without covering the monitors or the sightline over the rail.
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
            bool carrying = game && game.CurrentFloor == 1 && (game.CarriedCoder as VibeCoderNPC);
            foreach (var sign in _deskSigns)
            {
                if (!sign.desk) continue;
                bool available = carrying && sign.desk.isActiveAndEnabled && !sign.desk.IsOccupied;
                if (sign.lit.activeSelf == available) continue;
                sign.idle.SetActive(!available);
                sign.lit.SetActive(available);
            }
        }
    }
}
