using HowToVibeCoder.Core;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace HowToVibeCoder.Entities
{
    // One sign on the cabinet, another on the wall visible when leaving HR.
    public sealed partial class LobbyDirectory : OfficeDirectory<LobbyDirectory.Stop>
    {
        public enum Stop { None, Deposit, Wireless, Stairs, Contracts }

        internal static void Install(Scene scene)
        {
            foreach (var root in scene.GetRootGameObjects())
            {
                if (root.name != "Floor1_Props_And_Stations") continue;
                if (root.TryGetComponent<LobbyDirectory>(out _)) return;
                var directory = root.AddComponent<LobbyDirectory>();
                directory.Build();
                directory.FitStairHall();
                directory.SeatCounterProps();
                directory.FinishWorksurfaces();
                directory.BuildHrTurn();
                directory.BuildNorthWay();
                directory.BuildEastWay();
                directory.FitWestService();
                directory.FurnishBays();
                directory.BuildSeatIndicators();
                if (Narrative.TicketSeventeen.Enabled) directory.FitDispatch();
                Millwork.FitOffice(root.transform);
                directory.Refresh();
                if (Application.isPlaying) root.AddComponent<OutageCircuit>();
                // Only our placed copies, and only after all furniture fitting.
                // Keep source assets readable for other desks and future visits.
                if (Application.isPlaying)
                    foreach (var mesh in directory._mounted.Values)
                        mesh.UploadMeshData(true);
                return;
            }
        }

        protected override Stop Destination()
        {
            var game = GameStateManager.Instance;
            RefreshSeatIndicators(game);
            if (Narrative.TicketSeventeen.Enabled) RefreshDispatch(game);
            if (!game || game.CurrentFloor != 1) return Stop.None;
            if (game.ArrivalStage == GameStateManager.Arrival.FindStairs) return Stop.Stairs;
            if (Narrative.TicketSeventeen.Running(game)) return Stop.None;
            if (Narrative.TicketSeventeen.Interrupted(game))
                return Narrative.TicketSeventeen.NearWestRack ? Stop.None : Stop.Deposit;
            if (game.NeedsTrackerVisit) return Stop.Deposit;
            if (game.CarriedCoder || game.NorthUnlocked || game.SuggestedShopItem >= 0 || game.CanFundIronAtHr) return Stop.None;
            if (game.CanSuggestBoard) return Stop.Contracts;
            return game.WestUnlocked && !game.FreeWifiBaitActive && game.Onboarding <= OnboardingStep.ActivateBait
                ? Stop.Wireless : Stop.None;
        }

        // A print belongs to the archive, never to the active route. Use the same
        // dynamic font atlases and language refresh as the hall, with dark ink on paper.
        private void PrintDispatch(Transform hall)
        {
            var archive = hall.Find("StairHallFinish/ShiftCorkboard/Dispatch");
            if (!archive) return;
            var chat = archive.Find("Chat");
            var ticket = archive.Find("Ticket");

            void Row(Transform sheet, float left, float y, float width, float height, string ru,
                string en = null, string zh = null, bool stamp = false)
            {
                string color = stamp ? "#71331E" : "#182532";
                string Ink(string text) => "<align=left><color=" + color + ">" + text + "</color></align>";
                // Letter places its face at -5 mm. The print surface is at -1 to -2 mm.
                var line = Node(sheet, "Print", new Vector3(left + width / 2f, y, .0015f));
                Letter(line, 0, width, height, Stop.None, Ink(ru), Ink(en ?? ru), Ink(zh ?? ru));
            }

            // The first message and the badge fields match the chat opened with E.
            Row(chat, -.125f, .188f, .191f, .026f, "ЭНТРОПИК", "ENTROPIC", "熵能");
            Row(chat, .092f, .188f, .082f, .025f, "09:00");
            Row(chat, -.174f, .098f, .348f, .060f, "ЧАТ СМЕНЫ", "SHIFT CHAT", "班次群聊");
            Row(chat, -.174f, .035f, .348f, .032f, "Вероника, HR", "Veronika, HR", "维罗妮卡，人力资源", true);
            Row(chat, -.174f, -.018f, .348f, .040f, "Петрович, нашла", "Petrovich, I found", "彼得罗维奇，");
            Row(chat, -.174f, -.066f, .348f, .040f, "ваш пропуск.", "your badge.", "找到您的工牌了。");
            Row(chat, -.164f, -.171f, .086f, .036f, "1998", stamp: true);
            Row(chat, -.057f, -.151f, .220f, .025f, "Завод электроники", "Electronics factory", "电子厂");
            Row(chat, -.057f, -.191f, .220f, .025f, "Совладелец", "Co-owner", "股东");

            // Same ticket as the call panel and the six copies at the office printer.
            // Neither the fault nor the alternate route is disclosed at the entrance.
            Row(ticket, -.140f, .120f, .280f, .029f, "ДИСПЕТЧЕРСКАЯ", "FACILITIES", "物业服务台", true);
            Row(ticket, -.140f, .032f, .171f, .035f, "ЗАЯВКА", "TICKET", "工单");
            Row(ticket, .049f, .032f, .091f, .073f, "17");
            Row(ticket, -.140f, -.040f, .280f, .036f, "Входной холл", "Entrance hall", "入口大厅");
            Row(ticket, -.140f, -.116f, .100f, .025f, "08:42");
            Row(ticket, -.015f, -.116f, .160f, .025f, "КОПИЯ 1/6", "COPY 1/6", "副本 1/6", true);
        }

        // A projecting sign on the right-hand pier: the stair exit sees
        // the wall almost edge-on. Face 0 looks west, so its left is +Z.
        private void BuildHrTurn()
        {
            var facade = transform.Find("Floor1_OfficeEntranceFacade");
            if (!facade) return;

            // Above the card reader and the KYC hologram on the return. The wall
            // face is at 5.06; the two short steel arms end inside the casing.
            var mount = Node(facade, "HR turn from stairs", new Vector3(2.18f, 3.02f, 5.06f));
            Plate(mount, Vector3.back * .012f, .176f, .432f, .024f, _shell);
            for (int i = -1; i <= 1; i += 2)
                Plate(mount, new Vector3(0, i * .13f, -.053f), .061f, .055f, .072f, _trim);

            var sign = Node(mount, "HR blade", Vector3.back * 1.09f, 90f);
            Plate(sign, Vector3.zero, 2.04f, .416f, .082f, _shell);
            Plate(sign, Vector3.zero, 2.018f, .394f, .090f, _trim);
            Plate(sign, Vector3.zero, 1.994f, .370f, .096f, _ink);
            var ivory = Finish(Ivory, false);
            for (int i = 0; i < 2; i++)
            {
                var face = Face(sign, i, .051f);
                int dir = i == 0 ? -1 : 1;
                Arrow(face, dir, ivory, .775f);
                Letter(face, -dir * .18f, 1.51f, .238f, Stop.None,
                    "ОТДЕЛ КАДРОВ", "HUMAN RESOURCES", "人力资源部");
            }
        }

        private void Build()
        {
            _latin = Typeface(RuntimeModelLoader.LoadFontOrBuiltin("01_Unbounded.ttf"));
            var bay = transform.Find("f1_exchange_bay");
            if (bay)
            {
                // The GLB is installed facing the carpet. Its front in Unity is +Z.
                var label = Node(bay, "Exchange label", new Vector3(0, 1.89f, -.207f), 180);
                Letter(label, 0, .962f, .163f, Stop.Deposit, "БАГ-ТРЕКЕР", "BUG TRACKER", "漏洞追踪器");
                var price = Node(bay, "Price inlay", new Vector3(0, 1.67f, -.207f), 180);
                Letter(price, .099f, .677f, .122f, Stop.Deposit, "ЖАБЫЧ  $1", "BUG-FROG  $1", "漏洞蛙  $1");
            }
            var alcove = transform.Find("f1_coffee_alcove");
            _shell = Finish(new Color32(41, 28, 21, 255), true);
            _trim = Finish(new Color32(201, 152, 81, 255), true);
            _ink = Finish(new Color32(32, 27, 21, 255), false);
            // A two-clip header belongs only to the live jobs board at reception.
            // Other dry-erase boards share the same GLB and keep their original print.
            var jobs = transform.Find("Contract_Board");
            if (jobs)
            {
                var header = Node(jobs, "Contracts header", new Vector3(0, 2.033f, .013f), 180f);
                for (int i = -1; i <= 1; i += 2)
                    Plate(header, new Vector3(i * .49f, -.133f, .016f), .047f, .117f, .033f, _trim);
                Plate(header, Vector3.zero, 1.41f, .255f, .044f, _trim);
                Plate(header, Vector3.back * .023f, 1.38f, .227f, .008f, _ink);
                Letter(Face(header, 0, .027f), 0, 1.223f, .177f, Stop.Contracts,
                    "КОНТРАКТЫ", "CONTRACTS", "合约");
                var target = header.gameObject.AddComponent<BoxCollider>();
                target.isTrigger = true;
                target.size = new Vector3(1.41f, .255f, .055f);
            }
            Stockroom();
            var hall = transform.Find("Floor1_GroundHallAndTechStairs");
            if (hall)
            {
                PrintDispatch(hall);
                var pendant = Pendant("Stair return", new Vector3(-5.89f, -1.16f, -.57f), -90f, 1.64f, .35f, -.42f);
                var stair = Face(pendant, 0, .079f);
                Letter(stair, -.17f, 1.19f, .217f, Stop.Stairs, "ЛЕСТНИЦА", "STAIRS", "楼梯");
                var turn = Node(stair, "Turn", new Vector3(.595f, 0, 0));
                turn.localScale = Vector3.one * .82f;
                Arrow(turn, 1, RouteInk(Stop.Stairs, Ivory), 0);
                var lift = Face(pendant, 1, .079f);
                Letter(lift, -.142f, 1.09f, .202f, Stop.None, "ЛИФТ", "LIFT", "电梯");
                var straight = Node(lift, "Straight on", new Vector3(.51f, 0, 0));
                straight.localRotation = Quaternion.Euler(0, 0, 90);
                straight.localScale = Vector3.one * .70f;
                Arrow(straight, 1, Finish(Ivory, false), 0);
            }
            if (!alcove) return;
            var board = Node(transform, "West aisle", alcove.localPosition + new Vector3(-2.31f, 2.32f, .041f), 180);
            Plate(board, Vector3.zero, 2.18f, .418f, .081f, _shell);
            Plate(board, Vector3.back * .042f, 2.144f, .383f, .009f, _trim);
            Plate(board, Vector3.back * .048f, 2.12f, .36f, .006f, _ink);
            var side = Face(board, 0, .052f);
            Letter(side, -.222f, 1.49f, .238f, Stop.Wireless, "WI-FI", "WI-FI", "无线网络");
            Arrow(side, 1, Finish(Ivory, false), .761f);
        }
    }
}
