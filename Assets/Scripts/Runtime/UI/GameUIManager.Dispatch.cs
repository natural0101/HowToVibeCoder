using System;
using UnityEngine;
using UnityEngine.UI;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
#endif
using HowToVibeCoder.Audio;
using HowToVibeCoder.Core;
using HowToVibeCoder.Narrative;
using HowToVibeCoder.Player;
using static HowToVibeCoder.Core.LocalizationDB;
using Job = HowToVibeCoder.Narrative.TicketSeventeen;
using Leg = HowToVibeCoder.Narrative.TicketSeventeen.Leg;
using View = HowToVibeCoder.Narrative.TicketSeventeen.View;

namespace HowToVibeCoder.UI
{
    public sealed partial class GameUIManager
    {
        private GameObject _jobOffer, _jobSheet, _jobPad, _jobStub, _jobArrow;
        private Text _jobOfferLabel, _jobRule, _jobHelp, _jobPin, _jobAction, _jobPocket, _jobWhere, _jobSign;
        private Button _jobAccept, _jobPrimary;
        private RectTransform _jobChevron;
        private Text _jobSummary, _jobLimit, _jobReturn, _taskLeft, _taskRight;
        private GameObject _jobCorrection, _jobStamp;
        private float _jobInkTime = -1f;
        private Text _jobFee;
        private string _usualTaskLeft, _usualTaskRight;
        private bool _showingKit;
        private View _jobView;
        private enum Page17 { Note, Pin, Receipt }
        private Page17 _jobPage;
        private string _jobDigits = "";
        private int _jobHint, _jobFrame, _jobClick = -1;
        private bool _jobWrong, _replaceRejectedPin;
        private Button _jobFlip;
        private Text _jobBy, _jobFlipLabel;
        private const int Erase = 10, Send = 11, Assist = 12, Leave = 13, Flip = 14, PointerLeave = 15;

        private readonly int[] _lockKeys = new int[32];
        private int _lockCount;

        private void BuildDispatchSlip(Transform cork)
        {
            // Not a timed contract. Leave the existing fifth job and tally in place.
            _jobOffer = CreateBox(cork, "Dispatch17", new Vector2(1022, -354), new Vector2(417, 142),
                Vector2.up, Vector2.up, Vector2.up, new Color32(222, 237, 224, 255));
            TicketEdge.Cut(_jobOffer, IndieInk, 12, 2);
            var t = _jobOffer.transform;
            CreateIndieText(t, "Ticket", T("ЗАЯВКА 17   /   $250", "TICKET 17   /   $250", "工单 17   /   $250"),
                21, IndieInk, new Vector2(25, -13), new Vector2(368, 33));
            CreateIndieText(t, "Detail", T("Шесть заявок на один лифт", "Six tickets for one lift", "一台电梯，六张工单"),
                20, IndieMuted, new Vector2(25, -44), new Vector2(368, 30), heavy: false);
            _jobAccept = CreateIndieStickerButton(t, "TrackDispatch17", "", "indie_btn_amber.png",
                new Vector4(28, 36, 32, 28), IndieInk, new Vector2(19, -79), new Vector2(380, 54),
                () =>
                {
                    if (t && _jobOffer && _jobOffer.transform == t && t.gameObject.activeInHierarchy &&
                        !JobInputBlocked() && !Job.Pin(GameStateManager.Instance))
                        RefreshContractsScreen();
                }, fontSize: 18, align: TextAnchor.MiddleCenter);
            _jobOfferLabel = _jobAccept.transform.Find("Label").GetComponent<Text>();
        }

        private void RefreshDispatchSlip(GameStateManager game)
        {
            if (!_jobOffer) return;
            _jobOffer.SetActive(Job.Available(game));
            if (!_jobOffer.activeSelf) return;
            var step = Job.Step(game);
            _jobAccept.interactable = step != Leg.Paid;
            _jobOfferLabel.text = step == Leg.Paid ? T("АКТ СДАН", "FILED", "已提交") :
                step == Leg.Idle ? T("К ЗАПАДНОМУ КСЕРОКСУ", "FIND WEST COPIER", "前往西翼复印机") :
                T("ПРОДОЛЖИТЬ ЗАЯВКУ", "RESUME TICKET", "继续处理工单");
        }

        private void BuildDispatchScreen()
        {
            var root = CreateFullScreenPanel("Screen_Dispatch", new Color32(18, 16, 14, 173));
            _panels[GameScreen.Dispatch] = root;
            var mid = Vector2.one * .5f;
            var top = Vector2.up;
            var rim = new Vector4(28, 36, 32, 28);

            GameObject Panel(string name, float x, float w, Color tint)
            {
                var page = CreateBox(root.transform, name, new Vector2(x, 0), new Vector2(w, 754),
                    mid, mid, new Vector2(0, .5f), tint);
                TicketEdge.Cut(page, IndieInk, 18, 3);
                return page;
            }

            Button Key(Transform parent, string name, string label, int key, float x, float y, float w, float h,
                string face = "cream", int size = 22)
            {
                void Queue(int command)
                {
                    if (root && _jobSheet && root == _jobSheet && root.activeInHierarchy &&
                        Time.frameCount != _jobFrame && !JobInputBlocked() && (_jobClick < 0 || command == PointerLeave))
                        _jobClick = command;
                }
                var button = CreateIndieStickerButton(parent, name, label, "indie_btn_" + face + ".png", rim,
                    IndieInk, new Vector2(x, -y), new Vector2(w, h), () => Queue(key),
                    fontSize: size, align: TextAnchor.MiddleCenter);
                if (key == Leave)
                    button.GetComponent<MenuButtonHighlight>().PrimaryClick += () => Queue(PointerLeave);
                return button;
            }

            _jobSheet = root;
            var paper = Panel("DutySlip", -707, 815, IndieCream).transform;
            AddIndieTapeStrip(paper, "Clip", new Vector2(8, -5), new Vector2(.5f, 1), -3, 206);
            CreateIndieText(paper, "Ticket", Job.Title, 37, IndieInk, new Vector2(48, -45), new Vector2(448, 57));
            CreateIndieText(paper, "Archive", T("ДИСПЕТЧЕРСКАЯ", "FACILITIES", "物业服务台"), 19, ColStampRed,
                new Vector2(490, -55), new Vector2(275, 40), TextAnchor.MiddleRight);
            CreateBox(paper, "Rule", new Vector2(47, -118), new Vector2(721, 3), top, top, top, IndieInk);
            void LogLine(string hour, string line, int y, Color color)
            {
                CreateIndieText(paper, "Hour" + y, hour, 27, color, new Vector2(48, -y),
                    new Vector2(141, 45), overrideFont: LocalizationDB.GetMonoFont());
                CreateIndieText(paper, "Entry" + y, line, 26, color, new Vector2(185, -y),
                    new Vector2(582, 45), heavy: false);
            }
            LogLine("08:42", T("Входной холл. Лифт встал.", "Entrance hall. Lift stopped.", "入口大厅。电梯停运。"), 144, IndieInk);
            LogLine("08:43", T("Бот: «Исправлено».", "Bot: “Fixed.”", "机器人：“已修复。”"), 197, ColStampRed);
            LogLine("08:44", T("Напечатано: 6 копий.", "Six copies printed.", "打印了六份副本。"), 250, IndieInk);
            // Write on the duplicate, not on the time the player will need.
            _jobCorrection = CreateBox(paper, "CarbonMark", new(180, -219), new(262, 4), top, top,
                new Vector2(0f, .5f), IndieInk);
            _jobCorrection.transform.localRotation = Quaternion.Euler(0, 0, 1.3f);
            _jobStamp = CreateBox(paper, "CarbonStamp", new(633, -218), new(205, 48), top, top, mid, ColStampRed);
            _jobStamp.transform.localRotation = Quaternion.Euler(0, 0, 3f);
            TicketEdge.Cut(_jobStamp, IndieInk, 5, 2);
            CreateIndieText(_jobStamp.transform, "NotFixed", T("НЕ ЕДЕТ", "STILL STUCK", "仍未修好"), 19,
                IndieCream, Vector2.zero, new(193, 42), TextAnchor.MiddleCenter, mid, mid);
            var memo = CreateBox(paper, "Pencil", new Vector2(44, -325), new Vector2(727, 277), top, top, top,
                new Color32(250, 221, 143, 255));
            TicketEdge.Cut(memo, new Color32(174, 123, 53, 255), 8, 1.5f);
            memo.transform.localRotation = Quaternion.Euler(0, 0, -.75f);
            _jobBy = CreateIndieText(memo.transform, "By", T("ОТ ВЕРОНИКИ", "FROM VERONIKA", "维罗妮卡的留言"), 21,
                ColStampRed, new Vector2(32, -19), new Vector2(355, 42));
            _jobFlip = Key(memo.transform, "ReadOtherSide", "", Flip, 399, 10, 302, 50, "cream", 16);
            _jobFlipLabel = _jobFlip.transform.Find("Label").GetComponent<Text>();
            _jobRule = CreateIndieText(memo.transform, "Writing", "", 25, IndieInk, new Vector2(32, -65),
                new Vector2(663, 187), TextAnchor.UpperLeft, heavy: false);
            CreateIndieText(paper, "Inventory", T("ПРЕДМЕТЫ", "ITEMS", "任务物品"), 17, IndieMuted,
                new Vector2(48, -634), new Vector2(701, 32));
            _jobPocket = CreateIndieText(paper, "Contents", "", 23, IndieInk, new Vector2(48, -666), new Vector2(714, 53));

            _jobStub = Panel("WorkOrder", 143, 564, new Color32(214, 235, 222, 255));
            var stub = _jobStub.transform;
            _jobSummary = CreateIndieText(stub, "Step", "", 26, IndieInk,
                new Vector2(39, -57), new Vector2(485, 54));
            _jobFee = CreateIndieText(stub, "Sub", "",
                23, ShellTheme.Online, new Vector2(39, -127), new Vector2(485, 51));
            _jobLimit = CreateIndieText(stub, "Deadline",
                T("Пока лифт сломан", "While the lift is out of order", "电梯修好前"), 21, ColStampRed,
                new Vector2(39, -176), new Vector2(485, 42), heavy: false);
            _jobWhere = CreateIndieText(stub, "Next", "", 27, IndieInk, new Vector2(39, -223), new Vector2(485, 231),
                TextAnchor.UpperLeft, heavy: false);
            _jobReturn = CreateIndieText(stub, "Replay", "",
                21, IndieMuted, new Vector2(39, -466), new Vector2(485, 58), heavy: false);
            _jobPrimary = Key(stub, "DispatchConfirm", "", Send, 32, 551, 500, 79, "amber");
            _jobAction = _jobPrimary.transform.Find("Label").GetComponent<Text>();
            Key(stub, "DispatchClose", T("ЗАКРЫТЬ   [Esc]", "CLOSE   [Esc]", "关闭   [Esc]"), Leave, 32, 641, 500, 73);

            _jobPad = Panel("LockerKeypad", 143, 564, new Color32(35, 38, 40, 255));
            var pad = _jobPad.transform;
            CreateIndieText(pad, "Header", T("ЯЧЕЙКА 17    /    ПИН", "LOCKER 17    /    PIN", "17 号柜    /    密码"),
                23, IndieCream, new Vector2(43, -30), new Vector2(478, 45));
            var display = CreateBox(pad, "Glass", new Vector2(38, -88), new Vector2(486, 78), top, top, top, IndieInk);
            TicketEdge.Cut(display, new Color32(97, 108, 108, 255), 9, 2);
            _jobPin = CreateIndieText(display.transform, "Digits", "", 42, IndieEmerald, new Vector2(10, -5),
                new Vector2(468, 66), TextAnchor.MiddleCenter, overrideFont: LocalizationDB.GetMonoFont());
            _jobHelp = CreateIndieText(pad, "Feedback", "", 21, IndieCream, new Vector2(44, -176), new Vector2(471, 94),
                TextAnchor.MiddleLeft, heavy: false);
            for (int i = 0; i < 10; ++i)
            {
                int cell = i == 0 ? 10 : i - 1;
                Key(pad, "DispatchDigit" + i, i.ToString(), i, 36 + cell % 3 * 165, 286 + cell / 3 * 84, 155, 74, "cream", 29);
            }
            Key(pad, "DispatchDelete", T("СТЕРЕТЬ", "DELETE", "删除"), Erase, 36, 538, 155, 74, "cream", 18);
            Key(pad, "DispatchEnter", T("ВВОД", "ENTER", "确认"), Send, 366, 538, 155, 74, "amber");
            Key(pad, "DispatchHelp", T("ПОДСКАЗКА [H]", "HINT [H]", "提示 [H]"), Assist, 36, 646, 235, 65, "cream", 17);
            Key(pad, "DispatchExit", T("НАЗАД [Esc]", "BACK [Esc]", "返回 [Esc]"), Leave, 284, 646, 237, 65, "cream", 17);
            BuildDispatchArrow();
        }

        private void DrawCarbonInk()
        {
            float age = Time.unscaledTime - _jobInkTime;
            _jobCorrection.transform.localScale = new Vector3(Mathf.Clamp01(age / .18f), 1f, 1f);
            _jobStamp.transform.localScale = age < .18f ? Vector3.zero :
                Vector3.one * (1f + .22f * Mathf.Clamp01((.32f - age) / .14f));
            if (age >= .32f) _jobInkTime = -1f;
        }

        internal void OpenDispatch(View page)
        {
            var game = GameStateManager.Instance;
            if (!_jobSheet || !(page == View.Carbon ? Job.CanReadCarbon(game) : Job.Available(game)) ||
                game.CurrentScreen != GameScreen.Playing) return;
            _jobView = page;
            _jobPage = Job.Step(game) == Leg.Paid ? Page17.Receipt :
                page is not (View.Invite or View.Carbon) && Job.SawLock(game) ? Page17.Pin : Page17.Note;
            _jobDigits = "";
            _jobWrong = _replaceRejectedPin = false;
            _jobHint = 0;
            game.SetScreen(GameScreen.Dispatch);
        }

        // The PIN note is a physical find. An older save can have a paid
        // ticket but no record of reading the locker; don't invent a clue.
        private Page17 NextDispatchPage(GameStateManager game) => _jobPage switch
        {
            Page17.Note when _jobView is not (View.Invite or View.Carbon) && Job.SawLock(game) => Page17.Pin,
            Page17.Note or Page17.Pin when Job.Step(game) == Leg.Paid => Page17.Receipt,
            _ => Page17.Note
        };

        private static string DispatchRule(GameStateManager game, Page17 page)
        {
            if (page == Page17.Receipt)
                return T("Бот: За смену я починил пять лифтов.\nПетрович: Где ты их нашёл?\nБот: В отчёте.\nВероника: А Алиса ему вчера доверила протокол.",
                    "Bot: I fixed five lifts today.\nPetrovich: Where did you find them?\nBot: In the report.\nVeronika: Alice let it take the minutes yesterday.",
                    "机器人：我今天修好了五台电梯。\n彼得罗维奇：哪来的五台？\n机器人：报表里的。\n维罗妮卡：爱丽丝昨天还让它做会议记录呢。");
            if (page == Page17.Pin)
                return string.Format(T(
                    "Для ПИНа возьми номер заявки и минуты, когда лифт встал. Каждую цифру используй один раз.\nПервые две в сумме дают {0}.\nПоследняя вдвое больше второй.",
                    "Use the ticket number and the minutes when the lift stopped. Use each digit once.\nThe first two add up to {0}.\nThe last is twice the second.",
                    "取工单号和电梯停运时的分钟数。\n每个数字只能用一次。\n前两位之和是 {0}。\n最后一位是第二位的两倍。"), Job.Sum(game));
            return T("Петрович, бот завёл шесть заявок на одну поломку! Оставь одну.\nБери контрольный бланк. Ключ-печать в шкафу 17. На дверце записала, как вспомнить ПИН.",
                "Six tickets for one broken lift, Petrovich! Leave just one open.\nTake the control form. The stamp key is in locker 17. I left a PIN reminder on the door.",
                "一台电梯坏了，机器人开了六张工单！彼得罗维奇，保留一张就行。\n拿上核对表，去 17 号柜拿印章钥匙。柜门上有密码提示。");
        }

        private static string DispatchPocket(Leg step) => step switch
        {
            Leg.Sheet or Leg.Unlocked or Leg.Docked => T("Контрольный бланк", "Control form", "核对表"),
            Leg.CarryBoth => T("Контрольный бланк и ключ-печать", "Control form and stamp key", "核对表和印章钥匙"),
            Leg.Printed => T("Бланк и ключ в ксероксе", "Form and key in the copier", "核对表和钥匙已放入复印机"),
            Leg.Paid => T("Квитанция о сверке", "Filing receipt", "核对回执"),
            _ => T("Пока ничего", "Nothing yet", "暂无物品")
        };

        private void ShowDispatch(GameScreen screen)
        {
            _jobClick = -1;
            _jobFrame = Time.frameCount;
            ListenToLock(screen == GameScreen.Dispatch && _jobView == View.Lock && isActiveAndEnabled);
            if (!_jobSheet || screen != GameScreen.Dispatch) return;
            var game = GameStateManager.Instance;
            if (!Job.CanRead(game, _jobView)) return;
            var step = Job.Step(game);
            bool pad = _jobView == View.Lock;
            _jobStub.SetActive(!pad);
            _jobPad.SetActive(pad);
            bool marked = Job.Marked(game);
            _jobInkTime = -1f;
            _jobCorrection.SetActive(marked);
            _jobStamp.SetActive(marked);
            if (marked) DrawCarbonInk();
            _jobFee.text = _jobView == View.Carbon
                ? T("Копия 1 из 6", "Copy 1 of 6", "副本 1 / 6")
                : T("Сверка дубликатов    $250", "Duplicate check    $250", "核对重复工单    $250");
            _jobPocket.text = marked && step <= Leg.Sent
                ? T("Копия заявки 17 с пометкой", "Marked copy of ticket 17", "已标注的 17 号工单副本")
                : DispatchPocket(step);
            if (_jobView == View.Carbon)
            {
                _jobLimit.gameObject.SetActive(false);
                _jobFlip.gameObject.SetActive(false);
                _jobPrimary.gameObject.SetActive(true);
                _jobSummary.text = T("У ЛИФТА", "AT THE LIFT", "电梯口");
                _jobBy.text = marked ? T("ОТВЕТ БОТА", "BOT REPLY", "机器人回复") :
                    T("ОТ ВЕРОНИКИ", "FROM VERONIKA", "维罗妮卡的留言");
                _jobRule.text = marked
                    ? T("Петрович: Лифт не едет.\nБот: Уточните, на каком вы этаже.\nПетрович: Всё на том же.",
                        "Petrovich: The lift’s stuck.\nBot: Which floor are you on?\nPetrovich: Still the same one.",
                        "彼得罗维奇：电梯不动。\n机器人：请问您在哪一层？\n彼得罗维奇：还是刚才那层。")
                    : T("Петрович, я третий раз пешком поднимаюсь. А бот мне пишет: «Рады, что вы добрались. Закрываем заявку».",
                        "Petrovich, I’ve climbed the stairs three times today. The bot says, “Glad you made it. Closing ticket.”",
                        "彼得罗维奇，我今天第三次爬楼梯了。机器人却说：“很高兴您已抵达。工单已关闭。”");
                _jobWhere.text = marked
                    ? T("Время остановки лифта пригодится у шкафа 17.\n\nВероника наверху, за стойкой отдела кадров.",
                        "You’ll need the time the lift stopped at locker 17.\n\nVeronika is upstairs at the HR desk.",
                        "开 17 号柜需要电梯停运的时间。\n\n维罗妮卡在楼上的人事部前台。")
                    : T("Лифт так и не приехал. Зачеркни ответ бота на копии и забери её с собой.",
                        "The lift never came. Cross out the bot’s reply and take the copy with you.",
                        "电梯一直没来。划掉机器人在副本上的回复，把副本带走。");
                _jobReturn.text = T("[N] Убрать записку", "[N] Put note away", "[N] 收起便条");
                _jobAction.text = marked ? T("УБРАТЬ В КАРМАН   [E]", "POCKET COPY   [E]", "收起副本   [E]") :
                    T("ЗАЧЕРКНУТЬ   [E]", "CROSS IT OUT   [E]", "划掉回复   [E]");
                return;
            }
            _jobSummary.text = step == Leg.Paid ? T("КВИТАНЦИЯ", "RECEIPT", "回执") : T("ПОРУЧЕНИЕ", "ASSIGNMENT", "委托");
            _jobLimit.gameObject.SetActive(step != Leg.Paid);
            bool invite = _jobView == View.Invite;
            var next = NextDispatchPage(game);
            _jobBy.text = _jobPage switch
            {
                Page17.Receipt => T("ПОСЛЕ СВЕРКИ", "AFTER FILING", "核对后"),
                Page17.Pin => T("НА ДВЕРЦЕ", "ON THE LOCKER", "柜门上的便条"),
                _ => T("ОТ ВЕРОНИКИ", "FROM VERONIKA", "维罗妮卡的留言")
            };
            _jobFlip.gameObject.SetActive(next != _jobPage);
            _jobFlipLabel.text = next switch
            {
                Page17.Receipt => T("КВИТАНЦИЯ [Q]", "RECEIPT [Q]", "回执 [Q]"),
                Page17.Pin => T("ЗАПИСКА С ПИНОМ [Q]", "PIN REMINDER [Q]", "密码提示 [Q]"),
                _ => T("ПЕРВАЯ ЗАПИСКА [Q]", "FIRST NOTE [Q]", "第一张便条 [Q]")
            };
            _jobRule.text = invite
                ? T("Петрович, я пять раз написала боту, что лифт всё ещё стоит. Теперь у нас по документам шесть сломанных лифтов. Оставь мне один, ладно?",
                    "Petrovich, I told the bot five times the lift was still out. On paper we now have six broken lifts. Can you get me back down to one?",
                    "彼得罗维奇，我跟机器人说了五次，电梯还是坏的。现在账面上有六台坏电梯了。帮我把它们改回一台，好吗？")
                : DispatchRule(game, _jobPage);
            if (invite)
            {
                if (marked)
                    _jobRule.text = T("Петрович, видела твоё «Не едет». У меня ещё пять таких копий. Бот теперь думает, что у нас шесть лифтов. Оставь один, ладно?",
                        "Petrovich, I saw your “Still stuck.” I have five more copies. The bot thinks we’ve got six lifts. Get us back down to one?",
                        "彼得罗维奇，我看到你写的“仍未修好”了。我这儿还有五份。机器人以为我们有六台电梯，帮我改回一台吧。");
                _jobWhere.text = T("Стрелка приведёт к ксероксу за бланком. Разгадай ПИН по двум запискам и достань ключ-печать.",
                    "Follow the marker to the copier for a form. Use two notes to work out the PIN and get the stamp key.",
                    "跟随标记去复印机取表格。根据两张便条推算密码，拿到印章钥匙。");
                _jobReturn.text = T("[N] Вернуться в офис", "[N] Return to the office", "[N] 返回办公室");
                _jobPrimary.gameObject.SetActive(true);
                _jobAction.text = T("ПРИНЯТЬ ЗАЯВКУ   [E]", "ACCEPT TICKET   [E]", "接受工单   [E]");
                return;
            }
            if (pad) RefreshDispatchPin(game);
            else
            {
                _jobWhere.text = step == Leg.Paid ? Job.Goal(step) : _jobView == View.Counter
                    ? T("Возьми бланк с ксерокса. Маршрут приведёт к шкафу 17 за ключом-печатью.",
                        "Take the form from the copier. Follow the marker to locker 17 for the stamp key.",
                        "取走复印机上的核对表。跟随标记前往 17 号柜取印章钥匙。")
                    // This is a reminder, not the interaction prompt. Here E
                    // toggles tracking; only at the actual device does E use it.
                    : Job.Directions(game).Replace(" [E]", "");
                _jobReturn.text = _jobView == View.Counter
                    ? T("В офисе [N] откроет записки", "In the office, [N] opens your notes", "在办公室按 [N] 查看便条")
                    : T("[N] Закрыть записки", "[N] Close notes", "[N] 合上便条");
                _jobPrimary.gameObject.SetActive(step != Leg.Paid);
                _jobAction.text = _jobView == View.Counter
                    ? T("ВЗЯТЬ БЛАНК   [E]", "TAKE FORM   [E]", "拿取核对表   [E]")
                    : Job.Paused(game)
                        ? T("ВЕРНУТЬ МАРШРУТ   [E]", "RESUME ROUTE   [E]", "恢复路线   [E]")
                        : T("ОТЛОЖИТЬ ЗАЯВКУ   [E]", "SET ASIDE   [E]", "暂缓处理   [E]");
            }
        }

        private static string DispatchAdvice(int hint, int sum) => hint switch
        {
            1 => T("Бот ответил позже. Бери минуты первой записи и номер заявки.",
                "The bot replied later. Use the minutes in the first entry and the ticket number.",
                "机器人回复得晚一些。取第一条记录的分钟数和工单号。"),
            2 => string.Format(T("У тебя 1, 7, 4, 2. Какие две дают {0}? У второй должна быть пара вдвое больше.",
                "Which two of 1, 7, 4, 2 add up to {0}? Double the second for the last digit.",
                "1、7、4、2 中哪两个相加等于 {0}？最后一位是第二位的两倍。"), sum),
            3 => sum switch
            {
                5 => T("4 + 1 = 5. Удвоим 1, получим 2 в конце. На третье место осталась 7.",
                    "4 + 1 = 5. Double 1 for a final 2. That leaves 7 in third place.", "4 + 1 = 5。1 的两倍是 2，放在末尾。\n第三位只剩 7。"),
                8 => T("7 + 1 = 8. Удвоим 1, получим 2 в конце. На третье место осталась 4.",
                    "7 + 1 = 8. Double 1 for a final 2. That leaves 4 in third place.", "7 + 1 = 8。1 的两倍是 2，放在末尾。\n第三位只剩 4。"),
                _ => T("7 + 2 = 9. Удвоим 2, получим 4 в конце. На третье место осталась 1.",
                    "7 + 2 = 9. Double 2 for a final 4. That leaves 1 in third place.", "7 + 2 = 9。2 的两倍是 4，放在末尾。\n第三位只剩 1。")
            },
            _ => T("Введи четыре цифры и нажми Enter. Исправить цифру: Backspace.",
                "Enter four digits and press Enter. Backspace removes one digit.",
                "输入四位数字后按 Enter。按退格键删除一位。")
        };

        private void RefreshDispatchPin(GameStateManager game)
        {
            _jobPin.text = string.Join("  ", _jobDigits.PadRight(4, '_').ToCharArray());
            _jobPin.color = _jobWrong ? IndieAmber : IndieEmerald;
            _jobHelp.text = !_jobWrong ? DispatchAdvice(_jobHint, Job.Sum(game)) :
                _jobDigits.Length != 4 ? T("Нужно четыре цифры.", "Four digits needed.", "请输入四位数字。") :
                T("Неверно. Начни заново или сотри одну цифру. Подсказка: H.",
                    "Not quite. Retype or erase one digit. Hint: H.", "不正确。重新输入或删除一位数字。\n按 H 查看提示。");
        }

        private static bool JobInputBlocked() => DeveloperConsoleController.IsOpen ||
            DeveloperConsoleController.IsFloorChangePending || DeveloperConsoleController.InputTransitionFrame == Time.frameCount;

        private void OnDisable() => ListenToLock(false);

        private void OnEnable()
        {
            var game = GameStateManager.Instance;
            if (game && game.CurrentScreen == GameScreen.Dispatch && _jobView == View.Lock)
                ListenToLock(true);
        }

        private void ListenToLock(bool listen)
        {
            _lockCount = 0;
#if ENABLE_INPUT_SYSTEM
            InputSystem.onEvent -= CollectLockKeys;
            if (listen) InputSystem.onEvent += CollectLockKeys;
#endif
        }

        private void EnqueueLock(int command)
        {
            if (_lockCount < _lockKeys.Length) _lockKeys[_lockCount++] = command;
        }

#if ENABLE_INPUT_SYSTEM
        // KeyboardState can change several times before one Update. Read rising
        // edges in event order; polling each key once loses repeats and order.
        private void CollectLockKeys(InputEventPtr evt, InputDevice device)
        {
            if (device is not Keyboard kb || !(evt.IsA<StateEvent>() || evt.IsA<DeltaStateEvent>())) return;
            bool Down(UnityEngine.InputSystem.Key key)
            {
                var control = kb[key];
                return !control.isPressed && control.ReadValueFromEvent(evt, out float value) && value > .5f;
            }
            if (Down(UnityEngine.InputSystem.Key.Backspace)) EnqueueLock(Erase);
            for (int digit = 0; digit < 10; ++digit)
            {
                // This package orders the number row 1..9,0 and the keypad 0..9.
                if (Down(digit == 0 ? UnityEngine.InputSystem.Key.Digit0 : UnityEngine.InputSystem.Key.Digit1 + digit - 1))
                    EnqueueLock(digit);
                if (Down(UnityEngine.InputSystem.Key.Numpad0 + digit)) EnqueueLock(digit);
            }
            if (Down(UnityEngine.InputSystem.Key.Enter) || Down(UnityEngine.InputSystem.Key.NumpadEnter))
                EnqueueLock(Send);
        }
#endif

        private int DispatchKeys(bool pad, int click, int events)
        {
            // A real click on Back cancels even a buffered PIN. Enter can also
            // submit a selected uGUI button; that isn't a pointer cancellation.
            if (click == PointerLeave || GameInput.GetKeyDown(KeyCode.Escape) || GameInput.GetKeyDown(KeyCode.N))
                return Single(Leave);
            if (pad && events > 0) return events;
            bool enter = GameInput.GetKeyDown(KeyCode.Return) || GameInput.GetKeyDown(KeyCode.KeypadEnter);
            if (!pad && (enter || GameInput.GetKeyDown(KeyCode.E))) return Single(Send);
            if (GameInput.GetKeyDown(KeyCode.Q)) return Single(Flip);
            if (pad)
            {
                int count = 0;
                if (GameInput.GetKeyDown(KeyCode.Backspace)) _lockKeys[count++] = Erase;
                for (int digit = 0; digit < 10; ++digit)
                    if (GameInput.GetKeyDown(KeyCode.Alpha0 + digit) || GameInput.GetKeyDown(KeyCode.Keypad0 + digit))
                        _lockKeys[count++] = digit;
                if (enter) _lockKeys[count++] = Send;
                if (count > 0) return count;
                if (GameInput.GetKeyDown(KeyCode.H)) return Single(Assist);
            }
            return click < 0 ? 0 : Single(click);

            int Single(int command)
            {
                _lockKeys[0] = command;
                return 1;
            }
        }

        internal static View? DispatchRequest(GameStateManager game) =>
            game.ScreenChangedFrame != Time.frameCount && !JobInputBlocked() &&
            GameInput.GetKeyDown(KeyCode.N) && !GameInput.GetKeyDown(KeyCode.E) ? Job.DiaryView(game) : null;

        private void DispatchInput(GameStateManager game)
        {
            int events = _lockCount;
            _lockCount = 0;
            if (!_jobSheet) return;
            if (game.CurrentScreen == GameScreen.Playing)
            {
                RefreshDispatchArrow(game);
                if (DispatchRequest(game) is View page) OpenDispatch(page);
                return;
            }
            if (game.CurrentScreen != GameScreen.Dispatch) return;
            if (_jobInkTime >= 0f) DrawCarbonInk();
            int click = _jobClick;
            _jobClick = -1;
            if (!Job.CanRead(game, _jobView))
            {
                if (!GameSaveSystem.IsLoadPending && !CampaignLiftTransition.IsActive) game.SetScreen(GameScreen.Playing);
                return;
            }
            if (Time.frameCount == game.ScreenChangedFrame || Time.frameCount == _jobFrame ||
                !_jobSheet.activeInHierarchy || JobInputBlocked()) return;

            bool pad = _jobView == View.Lock;
            int count = DispatchKeys(pad, click, events);
            if (count == 0) return;
            _jobFrame = Time.frameCount;
            for (int i = 0; i < count; ++i)
            {
                int command = _lockKeys[i];
                HandleDispatchKey(game, pad, command);
                if (command >= Send || game.CurrentScreen != GameScreen.Dispatch) break;
            }
        }

        private void HandleDispatchKey(GameStateManager game, bool pad, int command)
        {
            if (command == Leave)
            {
                game.SetScreen(GameScreen.Playing);
                return;
            }
            if (command == Flip)
            {
                var next = NextDispatchPage(game);
                if (next != _jobPage)
                {
                    _jobPage = next;
                    ShowDispatch(GameScreen.Dispatch);
                    StudioAudioSystem.Instance?.PlaySfx("comic_page_turn", .56f, 1.1f);
                }
                return;
            }
            if (command == Send)
            {
                if (!pad && Job.Step(game) == Leg.Paid) return;
                if (Job.Confirm(game, _jobView, _jobDigits))
                {
                    if (_jobView == View.Carbon && game.CurrentScreen == GameScreen.Dispatch)
                    {
                        ShowDispatch(GameScreen.Dispatch);
                        _jobInkTime = Time.unscaledTime;
                        DrawCarbonInk();
                    }
                    StudioAudioSystem.Instance?.PlaySfx(pad ? "radio_chirp" : "comic_page_turn", .63f, 1.12f);
                    return;
                }
                _jobWrong = true;
                _replaceRejectedPin = _jobDigits.Length == 4;
            }
            if (!pad) return;
            if (command != Send)
            {
                if (command == Erase && _jobDigits.Length > 0) _jobDigits = _jobDigits.Substring(0, _jobDigits.Length - 1);
                if (command == Assist) _jobHint = _jobHint % 3 + 1;
                if (command < 10)
                {
                    if (_replaceRejectedPin) _jobDigits = "";
                    if (_jobDigits.Length < 4) _jobDigits += (char)('0' + command);
                }
                if (command <= Erase) _replaceRejectedPin = false;
                _jobWrong = false;
            }
            StudioAudioSystem.Instance?.PlaySfx("ui_click", .53f, _jobWrong ? .68f : 1f);
            RefreshDispatchPin(game);
        }

        private void UpdateTaskItems(GameStateManager game)
        {
            bool kit = Job.Running(game) || Job.Interrupted(game);
            bool left = game.HasSolderingIron, right = game.HasElevatorKeycard;
            if (kit)
            {
                if (!_showingKit)
                {
                    _usualTaskLeft = _taskLeft.text;
                    _usualTaskRight = _taskRight.text;
                }
                var stage = Job.Step(game);
                left = stage >= Leg.Sheet;
                right = stage >= Leg.CarryBoth;
                _taskLeft.text = stage >= Leg.Printed ? T("Бланк в лотке", "Form in tray", "表格已放入")
                    : T("Бланк", "Form", "核对表");
                _taskRight.text = stage >= Leg.Docked ? T("Ключ в гнезде", "Key in slot", "钥匙已插入")
                    : T("Ключ-печать", "Stamp key", "印章钥匙");
            }
            else if (_showingKit)
            {
                _taskLeft.text = _usualTaskLeft;
                _taskRight.text = _usualTaskRight;
            }
            _showingKit = kit;
            Mark(_checkIronBox, left);
            Mark(_checkCardBox, right);

            void Mark(Image box, bool taken)
            {
                if (!box) return;
                box.sprite = taken ? _checkBoxCheckedSprite : _checkBoxEmptySprite;
                box.color = taken ? IndieEmerald : IndieAmber;
            }
        }

        private void BuildDispatchArrow()
        {
            _showingKit = false;
            var hud = _panels[GameScreen.Playing];
            var mid = Vector2.one * .5f;
            _jobArrow = CreateBox(hud.transform, "DispatchRoute", Vector2.zero, new Vector2(192, 41),
                mid, mid, mid, IndieAmber);
            _jobArrow.GetComponent<Image>().raycastTarget = false;
            TicketEdge.Cut(_jobArrow, IndieInk, 12, 2);
            _jobSign = CreateIndieText(_jobArrow.transform, "Waypoint", "", 18, IndieInk, Vector2.zero,
                new Vector2(172, 36), TextAnchor.MiddleCenter, mid, mid);
            var chevron = CreateBox(_jobArrow.transform, "Arrow", Vector2.zero, new Vector2(32, 32),
                mid, mid, mid, IndieAmber).GetComponent<Image>();
            chevron.sprite = _slotNeedleDownSprite;
            chevron.raycastTarget = false;
            _jobChevron = chevron.rectTransform;
            _jobArrow.SetActive(false);
        }

        // The report itself can bring the Guru over the income threshold.
        // The alert must be immediate, but mustn't cancel the copier exchange.
        internal bool WarnAtCopier(GameStateManager game, string notice)
        {
            if (!Job.Enabled || Job.Step(game) != Leg.Paid) return false;
            string current = VisibleBanner;
            if (string.IsNullOrEmpty(current)) return false;
            string reply = Job.CopierReply;
            if (current == reply)
            {
                // A failed first spawn may retry after the receipt expired.
                DisplayBannerImmediate(reply + "\n" + notice, 5.8f);
                return true;
            }
            if (_bannerQueue.Count == 0 || _bannerQueue.Peek().text != reply) return false;
            bool onCard = _receiptTime > 0f && _receiptGainStamp == game.LastCashGainTime &&
                _receiptTotal > _receiptBonus && game.Cash < int.MaxValue;
            DisplayBannerImmediate(onCard ? notice : current + "\n" + notice, 5f);
            return true;
        }

        // Ground-space bends, not a ray to the item through the back of a rack.
        // The printer faces +Z; locker 17 opens on the opposite side (-Z).
        internal static (Vector3 point, string label) DispatchTarget(Vector3 here, bool filing)
        {
            float x = here.x, z = here.z;
            string gate = T("ШЛЮЗ", "GATE", "闸门");
            string aisle = T("ПРОХОД", "AISLE", "过道");
            if (x > -10.14f)
            {
                if (z < -7.4f) return (new Vector3(-10.52f, 1.36f, -11), gate);
                // Swing past the terminal then cross between the end of the
                // counter and the partition. Don't clip the corner of either.
                if (x > -6.21f) return (new Vector3(-6.48f, 1.32f, 12.06f), aisle);
                if (x > -8.67f) return (new Vector3(-8.98f, 1.32f, 13.18f), gate);
                return (new Vector3(-10.57f, 1.32f, 13.21f), gate);
            }
            if (z > 7.1f && x < -11.68f)
                return (new Vector3(-11.12f, 1.34f, 9.16f), aisle);
            if (filing)
            {
                if (z <= -5.21f) return (new Vector3(-11.7f, 1.22f, -4.99f), T("ШКАФ 17", "LOCKER 17", "17 号柜"));
                if ((z > 3.42f && x < -13.1f) || z > 5.3f)
                    return (new Vector3(-11.7f, 1.32f, 3.2f), aisle);
                if (z > 2.26f && x > -13.12f)
                    return (new Vector3(-13.38f, 1.32f, 2.86f), aisle);
                if (z > .57f) return (new Vector3(-13.31f, 1.32f, .29f), aisle);
                if (z > -.58f) return (new Vector3(-12.79f, 1.32f, -.94f), aisle);
                return (new Vector3(-12.72f, 1.28f, -5.64f), T("ОБХОД", "AROUND", "绕行"));
            }
            if (z < -5.05f && x > -12.64f)
                return (new Vector3(-13.07f, 1.32f, -5.78f), aisle);
            if (z < -1f) return (new Vector3(-12.79f, 1.32f, -.61f), aisle);
            if (z < .33f) return (new Vector3(-13.35f, 1.32f, .68f), aisle);
            if (z < 2.51f) return (new Vector3(-13.39f, 1.32f, 2.94f), aisle);
            if (z < 4.6f && x < -12.42f)
                return (new Vector3(-11.55f, 1.32f, 3.19f), aisle);
            return (new Vector3(-11.25f, 1.13f, 2.04f), T("КСЕРОКС 17", "COPIER 17", "复印机 17"));
        }

        private string _lastJobLabel;
        private int _lastJobDistance;
        private DispatchWalk _dispatchWalk;
        private FirstShiftWalk _firstShiftWalk;

        private void RefreshDispatchArrow(GameStateManager game)
        {
            if (game.CurrentFloor != 1)
            {
                _dispatchWalk = null;
                _firstShiftWalk = null;
                if (!_evidenceDesk && !_agendaDesk && !_batchDesk && _jobArrow.activeSelf) _jobArrow.SetActive(false);
                return;
            }
            var player = PlayerFPSController.Instance;
            bool ticket = Job.Running(game);
            bool office = WalkEnabled && game.HasStartedShift && _officeStop != GameStateManager.ObjectiveStop.None;
            bool foyer = WalkEnabled && game.HasStartedShift && player && FoyerWalk.Inside(player.transform.position) &&
                (game.ArrivalStage != GameStateManager.Arrival.Finished || ticket || office);
            if (!ticket && !office && !foyer || !_objectiveTitleText || !_objectiveTitleText.gameObject.activeInHierarchy ||
                !player || !player.PlayerCamera || !foyer && player.transform.position.y < -.34f || JobInputBlocked())
            {
                if (_jobArrow.activeSelf) _jobArrow.SetActive(false);
                return;
            }

            if (foyer)
            {
                if (FoyerWalk.Sight(game, player, _visitorMoved, out var next, out var name))
                    ShowWaypoint(player, next, name);
                else if (_jobArrow.activeSelf) _jobArrow.SetActive(false);
                return;
            }

            if (WalkEnabled)
            {
                if (_dispatchWalk == null || !_dispatchWalk.Matches(player))
                {
                    _dispatchWalk = new DispatchWalk(player);
                    _firstShiftWalk = null;
                }
                if (!ticket && _officeStop == GameStateManager.ObjectiveStop.HireChoice)
                {
                    _firstShiftWalk ??= new FirstShiftWalk(player, _dispatchWalk);
                    if (_firstShiftWalk.HiringFork(out var hr, out var seat))
                    {
                        if ((hr - seat).sqrMagnitude < .04f)
                        {
                            ShowWaypoint(player, hr, T("ПРОХОД", "AISLE", "过道"), officeRoute: true);
                            return;
                        }
                        ShowReports(player.PlayerCamera, 1, hr, seat);
                        _hirePairFrame = Time.frameCount;
                    }
                    if (_jobArrow.activeSelf) _jobArrow.SetActive(false);
                    return;
                }
                Vector3 point;
                string part;
                bool found = ticket
                    ? _dispatchWalk.Sight(Job.Step(game), out point, out part)
                    : (_firstShiftWalk ??= new FirstShiftWalk(player, _dispatchWalk)).Sight(_officeStop, out point, out part);
                if (found) ShowWaypoint(player, point, part, officeRoute: true);
                else if (_jobArrow.activeSelf) _jobArrow.SetActive(false);
                return;
            }

            var here = player.transform.position;
            bool filing = Job.Step(game) is Leg.Sheet or Leg.Unlocked;
            var (destination, label) = DispatchTarget(here, filing);
            if (player.CurrentInteractable is FloorOneShiftNote note && note.AtStation(filing))
            {
                _jobArrow.SetActive(false);
                return;
            }

            ShowWaypoint(player, destination, label);
        }

        // A bend is a standing position, not a clickable object. A sign
        // above that ray can easily label furniture behind it. Project the
        // tip onto the floor while preserving the original walking bearing.
        private static float PathSignY(Camera camera, Vector3 target, float viewY, float height,
            bool officeRoute, float lift)
        {
            float centre = (viewY - .5f) * height;
            if (!officeRoute || target.y != DeskWalk.LaneHeight)
                return Mathf.Clamp(centre + lift, -199f, 224f);
            target.y = .035f;
            Vector3 floor = camera.WorldToViewportPoint(target);
            float aboveFloor = floor.z <= 0f ? -199f : (floor.y - .5f) * height + 44f;
            return Mathf.Clamp(Mathf.Min(centre - 76f, aboveFloor), -199f, 224f);
        }

        // Only a sideways arrow has no vertical bearing. Never move a tip
        // anchored to a destination, or the actual point used for walking.
        private static bool ReceptionPortrait(Camera camera, Rect field, out Vector3 face)
        {
            face = default;
            var booth = Entities.VeronikaBoothController.Instance;
            if (!booth || !booth.TryGetFacePoint(out var head)) return false;
            var p = camera.WorldToViewportPoint(head);
            if (p.z < .25f || p.z > 8f) return false;
            float radius = Mathf.Clamp(.1f * field.height * camera.projectionMatrix.m11 / p.z, 32f, 119f);
            face = new Vector3((p.x - .5f) * field.width, (p.y - .5f) * field.height, radius);
            return true;
        }

        private static float EdgeHeight(Vector2 pin, Vector2 previous, Vector3 face, Vector2? neighbour = null)
        {
            // Hold the chosen lane until the face has cleared the original
            // marker. A nod, blink or small change in yaw shouldn't move it.
            bool held = previous.x == pin.x && previous.y != pin.y;
            float gap = face.z + 28f, margin = held ? 20f : 0f;
            if (Mathf.Abs(pin.x - face.x) > face.z + 126f + margin ||
                Mathf.Abs(pin.y - face.y) > gap + margin) return pin.y;
            bool Clear(float y) => Mathf.Abs(y - face.y) > gap &&
                (!neighbour.HasValue || Mathf.Abs(neighbour.Value.x - pin.x) > 185f ||
                 Mathf.Abs(neighbour.Value.y - y) >= 84f);
            if (held && Clear(previous.y)) return previous.y;
            // The face can occupy at most three lanes and the second pin
            // at most two. The sixth is still above the caption strip.
            for (float y = 216f; y > -284f; y -= 100f)
                if (Clear(y)) return y;
            return -284f;
        }

        private void ShowWaypoint(PlayerFPSController player, Vector3 destination, string label, bool officeRoute = false)
        {
            var here = player.transform.position;
            var camera = player.PlayerCamera;
            Vector3 point = camera.WorldToViewportPoint(destination);
            var field = ((RectTransform)_jobArrow.transform.parent).rect;
            int side = point.z < 0 ? (camera.transform.InverseTransformPoint(destination).x < 0 ? -1 : 1)
                : point.x < .08f ? -1 : point.x > .92f ? 1 : 0;
            var marker = (RectTransform)_jobArrow.transform;
            var pin = side == 0
                ? new Vector2((point.x - .5f) * field.width, PathSignY(camera, destination, point.y, field.height, officeRoute, 103f))
                : new Vector2(side * (field.width * .5f - 154), 86);
            if (officeRoute && side != 0 && ReceptionPortrait(camera, field, out var face))
                pin.y = EdgeHeight(pin, marker.anchoredPosition, face);
            marker.anchoredPosition = pin;
            _jobChevron.anchoredPosition = side == 0 ? new Vector2(0, -32) : new Vector2(side * 108, 0);
            _jobChevron.localRotation = Quaternion.Euler(0, 0, side * 90);
            int metres = Mathf.Max(1, Mathf.CeilToInt(new Vector2(here.x - destination.x, here.z - destination.z).magnitude));
            if (!_jobArrow.activeSelf || _lastJobLabel != label || _lastJobDistance != metres)
            {
                _jobArrow.SetActive(true);
                _lastJobLabel = label;
                _lastJobDistance = metres;
                _jobSign.text = label + "   " + metres + T(" м", " m", " 米");
            }
        }
    }
}
