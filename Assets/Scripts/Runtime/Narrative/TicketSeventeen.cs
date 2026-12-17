using HowToVibeCoder.Audio;
using HowToVibeCoder.Core;
using HowToVibeCoder.UI;
using UnityEngine;
using static HowToVibeCoder.Core.LocalizationDB;

namespace HowToVibeCoder.Narrative
{
    // One paper original, one seal. Neither is money, a weapon slot or a network pickup.
    // The leg *is* the inventory: the sheet cannot be fed before the seal is docked.
    internal static class TicketSeventeen
    {
        internal enum Leg { Idle, Sent, Sheet, Unlocked, CarryBoth, Docked, Printed, Paid }
        internal enum View { Counter, Lock, Notes, Invite, Carbon }
        internal const int Fee = 250;
        const int State = 7 << 20;
        const int Series = 3 << 23;
        const int Shelved = 1 << 25;
        const int ReadLock = 1 << 26;
        const int Disputed = 1 << 27;
        internal static readonly bool Enabled = !System.Array.Exists(System.Environment.GetCommandLineArgs(),
            value => string.Equals(value, "-storyClassicDispatch", System.StringComparison.OrdinalIgnoreCase));

        internal static Leg Step(GameStateManager game) => (Leg)((game.StoryBeatsMask & State) >> 20);
        internal static bool Paused(GameStateManager game) => (game.StoryBeatsMask & Shelved) != 0;
        internal static bool SawLock(GameStateManager game) => (game.StoryBeatsMask & ReadLock) != 0;
        internal static bool Marked(GameStateManager game) => (game.StoryBeatsMask & Disputed) != 0;

        // The call is saved on the press, BEFORE the relay has answered.
        // A copy in the lobby is evidence, not an accepted office contract.
        internal static bool CanReadCarbon(GameStateManager game) =>
            Enabled && game && game.CurrentFloor == 1 && game.HasStartedShift && game.TriedLobbyLift &&
            !game.MetVeronika && !game.ElevatorRepaired && !game.BossDefeated && !game.BossEscapedPursuit && !game.IsFloor2Unlocked &&
            !game.HasHostWorld && !GameSaveSystem.PersonalSlotProtected &&
            (!Coop.LanCoopSession.Instance || !Coop.LanCoopSession.Instance.IsCoopActive) &&
            !GameSaveSystem.IsLoadPending && !CampaignLiftTransition.IsActive && !game.InOutage &&
            !(game.LobbyCall && game.LobbyCall.AwaitingFirstResponse) && HandsFree(game) &&
            game.ActiveContractIndex < 0 && Step(game) == Leg.Idle &&
            (game.ArrivalStage == GameStateManager.Arrival.FindStairs || Marked(game));
        internal static bool InOffice(GameStateManager game) =>
            Enabled && game && FloorOneShiftNote.HasPair && game.CurrentFloor == 1 && game.HasStartedShift && game.WestUnlocked &&
            !GameSaveSystem.IsLoadPending && !CampaignLiftTransition.IsActive && !GameSaveSystem.PersonalSlotProtected &&
            !game.ElevatorRepaired && !game.BossDefeated && !game.BossEscapedPursuit && !game.IsFloor2Unlocked;
        private static bool HandsFree(GameStateManager game)
        {
            var player = Player.PlayerFPSController.Instance;
            return !game.CarriedCoder && player && !player.IsDowned && !player.CarriedPartner;
        }

        internal static bool Available(GameStateManager game) =>
            InOffice(game) && !game.InOutage && HandsFree(game);

        // The shop can leave enough cash to bypass the corkboard altogether.
        // Offer the letter without taking the lift marker or interrupting a timed job.
        internal static bool CanInvite(GameStateManager game) =>
            Available(game) && Step(game) == Leg.Idle && game.ActiveContractIndex < 0 &&
            game.CodersCaughtThisShift > 0 && !game.TeachingFirstCatch && !game.NeedsTrackerVisit &&
            !(Entities.VeronikaBoothController.Instance && Entities.VeronikaBoothController.Instance.ExplainingLift);

        internal static bool Pending(GameStateManager game) =>
            InOffice(game) && Step(game) is > Leg.Idle and < Leg.Paid;

        // P1 blocks the paper and the keypad, not the underlying assignment.
        // A deliberately shelved ticket must not divert a player from the lift.
        internal static bool Interrupted(GameStateManager game) =>
            game && game.InOutage && Pending(game) && !Paused(game) && HandsFree(game);

        internal static bool NearWestRack =>
            Player.PlayerFPSController.Instance && Player.PlayerFPSController.Instance.transform.position is
                { x: < -9.75f, y: >= -.34f, z: < 8f };

        internal static bool Running(GameStateManager game) =>
            Available(game) && Step(game) is > Leg.Idle and < Leg.Paid && !Paused(game);

        // Pick a solvable constraint on taking the sheet, not on examining the lock.
        // 1,7 are from the job number. 4,2 are the minutes the lift actually stopped.
        internal static int Sum(GameStateManager game) => ((game.StoryBeatsMask & Series) >> 23) switch
        {
            1 => 5, 2 => 8, _ => 9
        };

        internal static bool Fits(string code, int sum)
        {
            if (code == null || code.Length != 4) return false;
            foreach (char digit in "1742")
                if (code.IndexOf(digit) < 0) return false;
            return code[0] - '0' + (code[1] - '0') == sum && (code[1] - '0') * 2 == code[3] - '0';
        }

        static void Set(GameStateManager game, Leg step) =>
            game.StoryBeatsMask = (game.StoryBeatsMask & ~(State | Shelved)) | ((int)step << 20);

        internal static bool Pin(GameStateManager game)
        {
            if (!Available(game) || game.CurrentScreen != GameScreen.Contracts || Step(game) == Leg.Paid) return false;
            Set(game, Step(game) == Leg.Idle ? Leg.Sent : Step(game));
            game.SetScreen(GameScreen.Playing);
            return true;
        }

        internal static View? DiaryView(GameStateManager game)
        {
            if (!game || game.CurrentScreen != GameScreen.Playing) return null;
            if (CanReadCarbon(game)) return View.Carbon;
            if (!Available(game)) return null;
            if (Step(game) != Leg.Idle) return View.Notes;
            return CanInvite(game) ? View.Invite : null;
        }

        internal static bool Diary(GameStateManager game)
        {
            if (DiaryView(game) is not View page) return false;
            GameUIManager.Instance?.OpenDispatch(page);
            return true;
        }

        internal static bool CanRead(GameStateManager game, View view) =>
            view == View.Carbon ? CanReadCarbon(game) && game.CurrentScreen == GameScreen.Dispatch :
            Available(game) && game.CurrentScreen == GameScreen.Dispatch &&
            (view switch
            {
                View.Lock => Step(game) == Leg.Sheet && SawLock(game),
                View.Counter => Step(game) <= Leg.Sent,
                View.Invite => CanInvite(game),
                View.Notes => Step(game) != Leg.Idle,
                _ => false
            });

        internal static bool Confirm(GameStateManager game, View view, string entered)
        {
            if (!CanRead(game, view)) return false;
            switch (view)
            {
                case View.Carbon:
                    if (!Marked(game))
                    {
                        game.StoryBeatsMask |= Disputed;
                        return true; // Show the reply on the same piece of paper.
                    }
                    break;
                case View.Invite:
                    Set(game, Leg.Sent); // Only the copier can issue the paper and select the PIN.
                    break;
                case View.Counter:
                    game.StoryBeatsMask = (game.StoryBeatsMask & ~(Series | ReadLock)) |
                        (((Time.frameCount & int.MaxValue) % 3) << 23);
                    Set(game, Leg.Sheet);
                    break;
                case View.Lock:
                    if (!Fits(entered, Sum(game))) return false;
                    Set(game, Leg.Unlocked);
                    break;
                case View.Notes:
                    if (Step(game) == Leg.Paid) return false;
                    game.StoryBeatsMask ^= Shelved;
                    break;
                default: return false;
            }
            game.SetScreen(GameScreen.Playing);
            return true;
        }

        internal static string Title => T("ЗАЯВКА 17", "TICKET 17", "工单 17");
        internal static string CopierReply => T("Ксерокс: Сделать ещё пять копий?\nПетрович: Сначала скажи, за них тоже платят?",
            "Copier: Five more copies?\nPetrovich: Do I get paid for those too?",
            "复印机：再印五份？\n彼得罗维奇：先说好，这五份也给钱吗？");
        internal static string Heading => T("ЗАЯВКА 17     [N] ЗАПИСКИ", "TICKET 17     [N] NOTES", "工单 17     [N] 便条");
        internal static string InviteHeading => T("НАВЕРХ     [N] ЗАЯВКА 17   +$250", "GO UP     [N] TICKET 17   +$250", "前往二楼     [N] 工单 17   +$250");
        internal static string PowerHeading => T("ЗАЯВКА 17     АВАРИЯ P1", "TICKET 17     P1 OUTAGE", "工单 17     P1 故障");
        internal static string ShelvedHeading => T("НА ВТОРОЙ ЭТАЖ     [N] ЗАЯВКА 17", "REACH FLOOR 2     [N] TICKET 17", "前往二楼     [N] 工单 17");
        internal static string Prompt(GameStateManager game, bool cabinet)
        {
            Leg step = Step(game);
            if (!Available(game))
                return game.InOutage
                    ? T("Сначала устрани аварию P1.", "Resolve P1 first.", "先解决 P1 故障。")
                    : T("Сначала освободи руки.", "Free your hands first.", "请先腾出双手。");
            if (Moving(cabinet, step)) return MotionText(step);
            if (step == Leg.Paid)
                return T("[E] Прочитать квитанцию по заявке 17", "[E] Read ticket 17 receipt", "[E] 阅读 17 号工单回执");
            if (cabinet)
                return step switch
                {
                    Leg.Sheet => T("[E] Ячейка 17. Записка и ПИН", "[E] Locker 17. Read note and enter PIN", "[E] 17 号柜：阅读便条并输入密码"),
                    Leg.Unlocked => T("[E] Взять ключ-печать", "[E] Take the stamp key", "[E] 取出印章钥匙"),
                    < Leg.Sheet when !Running(game) => T("[E] Ячейка 17. Где взять бланк?", "[E] Locker 17. Find the form", "[E] 17 号柜：去哪里取表格？"),
                    _ => T("[E] Ячейка 17. Перечитать записки", "[E] Locker 17. Read notes", "[E] 17 号柜：重读便条")
                };
            return step switch
            {
                Leg.Idle or Leg.Sent => T("[E] Прочитать записку на ксероксе", "[E] Read the note on the copier", "[E] 阅读复印机上的便条"),
                Leg.CarryBoth => T("[E] Вставить ключ-печать в ксерокс", "[E] Insert stamp key into copier", "[E] 将印章钥匙插入复印机"),
                Leg.Docked => T("[E] Вложить бланк в лоток ксерокса", "[E] Feed form into copier tray", "[E] 将表格放入复印机纸盘"),
                Leg.Printed => T("[E] Забрать акт сверки", "[E] Collect the signed report", "[E] 取走核对单"),
                _ => T("[E] Перечитать заявку 17", "[E] Read ticket 17 again", "[E] 重读 17 号工单")
            };
        }

        static bool Moving(bool cabinet, Leg step) =>
            (cabinet ? step == Leg.Unlocked : step is Leg.Docked or Leg.Printed) &&
            Entities.LobbyDirectory.DispatchMoving(step);

        static string MotionText(Leg step) => step switch
        {
            Leg.Unlocked => T("Ящик с ключом выдвигается…", "Stamp drawer opening…", "钥匙抽屉正在打开…"),
            Leg.Docked => T("Ключ-печать встаёт в гнездо…", "Stamp key sliding into place…", "印章钥匙正在插入…"),
            _ => T("Ксерокс печатает акт…", "Printing the report…", "正在打印核对单…")
        };

        internal static string Directions(GameStateManager game)
        {
            var player = Player.PlayerFPSController.Instance;
            var step = Step(game);
            // At the right station the reticle already describes the next press
            // or the moving part. Keep the work order stable until the player turns away.
            if (game.CurrentScreen == GameScreen.Playing && player &&
                player.CurrentInteractable is FloorOneShiftNote station &&
                station.AtStation(step is Leg.Sheet or Leg.Unlocked) && !string.IsNullOrEmpty(player.CurrentPromptText))
                return T("Сверка дубликатов    $250", "Duplicate check    $250", "核对重复工单    $250");
            if (step is Leg.Unlocked or Leg.Docked or Leg.Printed && Entities.LobbyDirectory.DispatchMoving(step))
            {
                // Notes freeze the press. Waiting here cannot finish a movement,
                // and E on this screen shelves the ticket instead of using a prop.
                if (game.CurrentScreen != GameScreen.Dispatch) return MotionText(step);
                return step switch
                {
                    Leg.Unlocked => T("Закрой записки [N]. Когда ящик выдвинется, забери ключ-печать.",
                        "Close the notes [N]. Once the drawer opens, take the stamp key.", "按 [N] 合上便条。等抽屉打开，取走印章钥匙。"),
                    Leg.Docked => T("Закрой записки [N]. Когда ключ встанет в гнездо, вложи бланк в лоток ксерокса.",
                        "Close the notes [N]. Once the key slides into place, put the form in the copier tray.",
                        "按 [N] 合上便条。等钥匙插好，再把核对表放进复印机纸盘。"),
                    _ => T("Закрой записки [N]. Дождись конца печати и забери акт с ксерокса. За сверку заплатят $250.",
                        "Close the notes [N]. When printing stops, collect the report from the copier for $250.",
                        "按 [N] 合上便条。等复印机印完，取走核对单就能拿到 $250。")
                };
            }
            if (player && player.transform.position.y < -.34f)
                return T("Вернись к лестнице у входа.\nПоднимись в офис.",
                    "Take the stairs by the entrance\nback up to the office.", "回到入口旁的楼梯。\n上楼回到办公室。");
            if (player && step is Leg.Sheet or Leg.Unlocked && player.transform.position.z > -4.98f && player.transform.position.x < -9.75f)
                return step == Leg.Unlocked
                    ? T("Обойди шкаф 17 со стороны столов.\nЗабери ключ из открытого ящика [E].",
                        "Go around locker 17 past the desks.\nTake the key from the open drawer [E].",
                        "从工位一侧绕到 17 号柜正面。\n从打开的抽屉取出钥匙 [E]。")
                    : T("Обойди шкаф 17 со стороны столов.\nНа дверце записка и клавиши [E].",
                        "Go around locker 17 past the desks.\nRead the note on its front [E].",
                        "从工位一侧绕到 17 号柜正面。\n阅读柜门上的便条 [E]。");
            return Goal(step, player && player.transform.position.x > -9.75f);
        }

        internal static string Goal(Leg step, bool gate = false) => (step, gate) switch
        {
            (Leg.Sent, true) => T("Через западный шлюз к ксероксу.\nПрочитай записку на крышке [E].",
                "West gate, then the copier.\nRead the note on the lid [E].", "穿过西侧闸门，找到复印机。\n阅读机盖上的便条 [E]。"),
            (Leg.Sent, _) => T("Ксерокс 17 у серверной стойки.\nПрочитай записку и возьми бланк [E].",
                "Copier 17 by the server rack.\nRead the note and take the form [E].", "服务器机架旁的 17 号复印机。\n阅读便条并取走表格 [E]。"),
            (Leg.Sheet, _) => T("Иди к шкафу 17 в западном крыле.\nПрочитай записку и введи ПИН [E].",
                "Locker 17 in the west wing.\nRead the note and enter the PIN [E].", "去西翼的 17 号柜。\n阅读便条，输入密码 [E]。"),
            (Leg.Unlocked, _) => T("Ячейка 17 открыта.\nЗабери ключ-печать из ящика [E].",
                "Locker 17 is open.\nTake the stamp key from the drawer [E].", "17 号柜已打开。\n从抽屉里取出印章钥匙 [E]。"),
            (Leg.CarryBoth, _) => T("Вернись к западному ксероксу 17.\nВставь ключ-печать в гнездо [E].",
                "Return to west copier 17.\nInsert the stamp key in its slot [E].", "返回西翼 17 号复印机。\n将印章钥匙插入凹槽 [E]。"),
            (Leg.Docked, _) => T("Ключ в гнезде ксерокса 17.\nВложи бланк в его лоток [E].",
                "Key fitted in copier 17.\nFeed the form into its tray [E].", "钥匙已插入 17 号复印机。\n将表格放入纸盘 [E]。"),
            (Leg.Printed, _) => T("Забери акт с ксерокса 17 [E].\nЗа сверку заплатят $250.",
                "Collect the report at copier 17 [E].\nThe audit pays $250.", "在 17 号复印机取走核对单 [E]。\n核对报酬为 $250。"),
            _ => T("Акт принят. В работе одна заявка.\nЛифт всё ещё ждёт ремонта.",
                "Report filed. One ticket left open.\nThe lift still needs repairs.", "核对单已提交。只留下一张工单。\n电梯仍待维修。")
        };

        internal static void Use(GameStateManager game, bool cabinet)
        {
            if (!Available(game) || game.CurrentScreen != GameScreen.Playing ||
                game.ScreenChangedFrame == Time.frameCount) return;

            var step = Step(game);
            if (Moving(cabinet, step)) return;
            if (cabinet)
            {
                if (step < Leg.Sheet && !Running(game))
                {
                    Set(game, Leg.Sent);
                    StudioAudioSystem.Instance?.PlaySfx("ui_click", .6f, .84f);
                }
                else if (step == Leg.Sheet)
                {
                    game.StoryBeatsMask |= ReadLock;
                    GameUIManager.Instance?.OpenDispatch(View.Lock);
                }
                else if (step == Leg.Unlocked)
                {
                    Set(game, Leg.CarryBoth);
                    StudioAudioSystem.Instance?.PlaySfx("ui_click", .7f, 1.16f);
                }
                else Diary(game);
                return;
            }

            switch (step)
            {
                case Leg.Idle:
                case Leg.Sent:
                    GameUIManager.Instance?.OpenDispatch(View.Counter);
                    break;
                case Leg.CarryBoth:
                    Set(game, Leg.Docked);
                    StudioAudioSystem.Instance?.PlaySfx("ui_click", .84f, .73f);
                    break;
                case Leg.Docked:
                    Set(game, Leg.Printed);
                    StudioAudioSystem.Instance?.PlaySfx("comic_page_turn", .86f, .74f);
                    break;
                case Leg.Printed:
                    // Commit before any accounting observer (including nested contract payouts).
                    Set(game, Leg.Paid);
                    game.PayReport(Fee, T("Сверка дубликатов", "Duplicate check", "核对重复工单"));
                    game.QueueBanner(CopierReply, 4.2f);
                    break;
                default:
                    Diary(game);
                    break;
            }
        }
    }
}
