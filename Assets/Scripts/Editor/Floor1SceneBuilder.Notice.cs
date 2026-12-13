using System.IO;
using UnityEngine;

namespace HowToVibeCoder.Editor
{
    public static partial class Floor1SceneBuilder
    {
        private const string ShiftBoardPath = "StairHallFinish/ShiftCorkboard";

        // Keep the baked backing, its grain and its E target. Replace only the old mock papers.
        internal static void FitShiftBoard(Transform hall)
        {
            var board = RequireChild(hall, ShiftBoardPath);
            if (board.Find("Dispatch")) return;
            foreach (string old in new[] { "ShiftRoster", "WorkOrder" })
            {
                var part = board.Find(old);
                if (part) Object.DestroyImmediate(part.gameObject);
            }
            DressShiftBoard(board, LobbyFinish("SatinBrass"));
        }

        internal static void VerifyShiftBoard(Transform hall)
        {
            var board = RequireChild(hall, ShiftBoardPath);
            var dispatch = RequireChild(board, "Dispatch");
            var chat = RequireChild(dispatch, "Chat");
            var ticket = RequireChild(dispatch, "Ticket");
            if (board.Find("ShiftRoster") || board.Find("WorkOrder") || !chat.Find("Letterhead") ||
                !ticket.Find("Counterfoil") || dispatch.GetComponentInChildren<Collider>(true) ||
                !dispatch.Find("Reading wash") || Vector3.Dot(chat.forward, board.forward) > -.999f ||
                Vector3.Dot(ticket.forward, board.forward) > -.999f)
                throw new InvalidDataException("Entrance correspondence has a missing, reversed or obstructed print.");
        }

        private static void DressShiftBoard(Transform board, Material brass)
        {
            var dispatch = FixtureRoot(board, "Dispatch", board.position, board.forward);
            var paper = LobbyFinish("A4Paper");
            var stock = LobbyFinish("BookCream");
            var ink = LobbyFinish("BookNavy");
            var oxide = LobbyFinish("BookTerra");
            // Work in the reader's coordinates: the wall faces +Z; TMP reads from -Z.
            Transform Sheet(string name, float x, float y, float tilt)
            {
                var sheet = FixtureRoot(dispatch, name, board.TransformPoint(-x, y, .056f), -board.forward);
                sheet.localRotation *= Quaternion.Euler(0, 0, tilt);
                return sheet;
            }

            void Clip(Transform sheet, float y)
            {
                // Folded brass bulldog clip with a hollow handle and a sprung jaw.
                FixtureBox(sheet, "Jaw", new Vector3(0, y - .007f, -.005f), new Vector3(.052f, .013f, .010f), brass);
                for (int side = -1; side <= 1; side += 2)
                    FixtureBox(sheet, "Bail", new Vector3(side * .015f, y + .009f, -.011f),
                        new Vector3(.003f, .024f, .003f), brass);
                FixtureBox(sheet, "Grip", new Vector3(0, y + .020f, -.011f), new Vector3(.032f, .003f, .003f), brass);
            }

            var chat = Sheet("Chat", -.206f, -.009f, -1.2f);
            FixtureBox(chat, "Backing", new Vector3(-.004f, -.004f, .003f), new Vector3(.401f, .509f, .004f), ink);
            FixtureBox(chat, "Letterhead", Vector3.zero, new Vector3(.396f, .504f, .002f), paper);
            // Entropic's stepped E, printed above the chat excerpt.
            FixtureBox(chat, "Spine", new Vector3(-.171f, .188f, -.0015f), new Vector3(.008f, .038f, .001f), ink);
            for (int i = 0; i < 3; i++)
            {
                float length = i == 1 ? .019f : .029f;
                FixtureBox(chat, "Stroke", new Vector3(-.167f + length / 2f, .203f - i * .015f, -.0015f),
                    new Vector3(length, .008f, .001f), i == 1 ? oxide : ink);
            }
            FixtureBox(chat, "Rule", new Vector3(0, .145f, -.0015f), new Vector3(.348f, .003f, .001f), ink);
            FixtureBox(chat, "Badge copy", new Vector3(0, -.171f, -.0016f), new Vector3(.348f, .100f, .001f), stock);
            FixtureBox(chat, "Badge stripe", new Vector3(-.069f, -.171f, -.0024f), new Vector3(.003f, .068f, .0005f), oxide);
            Clip(chat, .252f);

            var ticket = Sheet("Ticket", .224f, .011f, 2.4f);
            FixtureBox(ticket, "Carbon copy", new Vector3(.007f, -.006f, .003f), new Vector3(.328f, .364f, .004f), stock);
            FixtureBox(ticket, "Work slip", Vector3.zero, new Vector3(.328f, .364f, .002f), paper);
            FixtureBox(ticket, "Counterfoil", new Vector3(0, -.116f, -.0016f), new Vector3(.328f, .070f, .001f), stock);
            FixtureBox(ticket, "Index bar", new Vector3(-.162f, .034f, -.0016f), new Vector3(.004f, .212f, .001f), oxide);
            FixtureBox(ticket, "Rule", new Vector3(0, .086f, -.0015f), new Vector3(.282f, .002f, .001f), oxide);
            Clip(ticket, .182f);

            // A narrow wall-wash lobe from the existing recessed lens at (-5.94, -.60, -3.72).
            // No emissive sheets, additional shadows or change to the lift lighting.
            var light = new GameObject("Reading wash").AddComponent<Light>();
            light.transform.SetParent(dispatch, false);
            light.transform.localPosition = new Vector3(-.76f, 1.52f, 1.54f);
            light.transform.LookAt(board.TransformPoint(.05f, -.015f, .055f), board.up);
            light.type = LightType.Spot;
            light.shadows = LightShadows.None;
            light.lightmapBakeType = LightmapBakeType.Realtime;
            light.spotAngle = 39f;
            light.innerSpotAngle = 24f;
            SetFixtureLight(light, 3.15f, 3.5f, 4050f);
        }
    }
}
