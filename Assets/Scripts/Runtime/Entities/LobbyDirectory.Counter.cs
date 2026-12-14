using HowToVibeCoder.Core;
using UnityEngine;

namespace HowToVibeCoder.Entities
{
    public sealed partial class LobbyDirectory
    {
        private void SeatCounterProps()
        {
            foreach (var root in gameObject.scene.GetRootGameObjects())
            {
                if (root.name != "HR_Veronika_TarotBooth") continue;
                // The actual travertine surface of the imported counter is
                // 967.27 mm above the floor. Use the same datum as the phone,
                // light, stamps and folders. Keep the existing typing targets.
                foreach (string part in new[] { "f1_keyboard_75", "f1_mouse" })
                {
                    Transform equipment = root.transform.Find(part);
                    if (!equipment) continue;
                    Vector3 pos = equipment.position;
                    pos.y = .96728f;
                    pos.z = part == "f1_mouse" ? 14.291f : 14.337f;
                    equipment.position = pos;
                }
                Register(root.transform);
                LayPass(root.transform, new Vector3(.74f, 1.09752f, .11f), -22f);
                break;
            }
        }

        private MeshRenderer[] _vacancy;
        private Material _free, _assigned;

        // A low staff-facing terminal connected to the existing keyboard.
        // Four read-only annunciators mirror the existing desk reservations;
        // the register cannot claim a desk or receive an input event.
        private void Register(Transform counter)
        {
            var stem = Node(counter, "Staff register", new Vector3(-.442f, .94228f, -.142f));
            var shell = Finish(new Color32(55, 53, 49, 255), true);
            var rim = Finish(new Color32(197, 149, 99, 255), true);
            var screen = Finish(new Color32(25, 45, 50, 255), false);
            _free = Finish(new Color32(83, 200, 156, 255), false);
            _assigned = Finish(new Color32(224, 164, 87, 255), false);
            var stand = new ArchitecturalProfiles();
            stand.Panel(shell, new Vector3(0, .007f, 0), new Vector3(.164f, .134f, .014f), .032f,
                .005f, Quaternion.Euler(90, 0, 0));
            stand.Rod(rim, Vector3.up * .01f, Vector3.up * .046f, .032f, .004f, 24);
            var housing = Node(stem, "Reservation register", new Vector3(-.018f, .255f, -.032f));
            housing.localRotation = Quaternion.Euler(19, -36, 0);
            Vector3 hinge = housing.localPosition + housing.localRotation * Vector3.forward * .038f;
            Vector3 shaft = housing.localRotation * Vector3.right * .047f;
            stand.Rod(shell, Vector3.up * .043f, hinge, .019f, .004f, 20);
            stand.Rod(rim, hinge - shaft, hinge + shaft, .023f, .004f);
            stand.Install(stem, "Desk stand");
            var casework = new ArchitecturalProfiles();
            casework.Panel(shell, Vector3.zero, new Vector3(.397f, .244f, .033f), .022f, .011f, default, 7);
            casework.Panel(rim, Vector3.back * .016f, new Vector3(.372f, .219f, .006f), .014f, .002f, default, 6);
            casework.Panel(screen, Vector3.back * .019f, new Vector3(.362f, .21f, .005f), .012f, .002f);
            for (int i = 0; i < 10; ++i)
                casework.Panel(_ink, new Vector3((i - 4.5f) * .015f, .087f, .0167f),
                    new Vector3(.006f, .022f, .002f), .0029f, .0007f, default, 3, 1);
            casework.Install(housing, "Workstation / enamel and smoked glass");
            var title = Node(housing, "Roster", new Vector3(0, .059f, -.018f));
            Letter(title, 0, .302f, .04f, Stop.None, "РАБОЧИЕ МЕСТА", "WORKSTATIONS", "工作站");
            _vacancy = new MeshRenderer[4];
            for (int i = 0; i < _vacancy.Length; ++i)
            {
                float x = (i - 1.5f) * .078f;
                var cell = Node(housing, "Station", new Vector3(x, -.011f, -.018f));
                Letter(cell, 0, .053f, .038f, Stop.None, (i + 1).ToString("00"));
                _vacancy[i] = Plate(cell, new Vector3(0, -.046f, -.005f), .053f, .009f, .003f, _free).GetComponent<MeshRenderer>();
            }
        }

        // The GLB has an imported axis conversion on the mesh child. The clip
        // is thicker than the card: a three degree pitch rests the clip and
        // far edge on the worksurface, printed face up.
        private static void LayPass(Transform desk, Vector3 contact, float yaw)
        {
            var badge = desk.Find("f1_acc_rfid_badge");
            if (!badge) return;
            var model = badge.Find("f1_acc_rfid_badge");
            if (!model) return;
            badge.SetLocalPositionAndRotation(contact,
                Quaternion.Euler(-86.99237f, yaw, 0) * Quaternion.Inverse(model.localRotation));
        }
    }
}
