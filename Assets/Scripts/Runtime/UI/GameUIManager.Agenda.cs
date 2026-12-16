using HowToVibeCoder.Core;
using HowToVibeCoder.Floor2;
using UnityEngine;
using UnityEngine.UI;
using static HowToVibeCoder.Core.LocalizationDB;

namespace HowToVibeCoder.UI
{
    public sealed partial class GameUIManager
    {
        private GameObject _agendaDesk;
        private Text _agendaHelp, _agendaRules, _deedAction;
        private GameObject _deedTab;
        private readonly Text[] _agendaQuotes = new Text[3];
        private readonly Text[] _agendaTops = new Text[3];
        private readonly RectTransform[] _agendaIntervals = new RectTransform[3];
        private readonly Image[] _agendaPapers = new Image[3];
        private int _agendaKey = -1;

        private IntakeWalk _intakeWalk;
        private void BuildAgendaDesk()
        {
            if (!Narrative.TicketSeventeen.Enabled) BuildDispatchArrow();
            _fileOverCaption = _hudBannerObj.AddComponent<CanvasGroup>();
            _fileOverPrompt = _hudPromptRow.gameObject.AddComponent<CanvasGroup>();
            var top = Vector2.up;
            var mid = Vector2.one * .5f;
            _agendaKey = -1;
            _agendaDesk = CreateBox(_panels[GameScreen.Playing].transform, "AgendaDesk", Vector2.zero, Vector2.zero,
                Vector2.zero, Vector2.one, mid, new Color32(14, 14, 12, 179));
            _agendaDesk.AddComponent<CanvasGroup>().blocksRaycasts = false;
            var pine = new Color32(19, 53, 49, 255);
            var border = new Color32(106, 140, 124, 255);
            var pad = CreateBox(_agendaDesk.transform, "Slot book", Vector2.zero, new(1536, 796), mid, mid, mid, pine);
            TicketEdge.Cut(pad, IndieInk, 27, 4);
            var t = pad.transform;
            CreateIndieText(t, "Booking", T("РЕТРО    18:00 – 18:15", "RETRO    18:00 – 18:15", "复盘会    18:00 – 18:15"),
                36, IndieAmber, new(50, -21), new(839, 62));
            CreateIndieText(t, "Close", T("ОТПУСТИ N, ЧТОБЫ ВЕРНУТЬСЯ", "RELEASE N TO GO BACK", "松开 N 返回"),
                20, IndieCream, new(884, -23), new(601, 56), TextAnchor.MiddleRight);
            _deedTab = CreateBox(t, "DeedRoute", new(550, -23), new(440, 58), top, top, top, IndieAmber);
            TicketEdge.Cut(_deedTab, IndieInk, 12, 3f);
            _deedAction = CreateIndieText(_deedTab.transform, "Action", "", 22, IndieInk, new(8, 0), new(424, 58), TextAnchor.MiddleCenter);
            _deedTab.SetActive(false);
            _agendaRules = CreateIndieText(t, "Constraints", "",
                25, IndieCream, new(51, -82), new(1435, 65), TextAnchor.MiddleLeft, heavy: false);

            // The same colours and lengths as the three pieces waiting on the rail.
            var colours = new Color32[] { new(29, 100, 79, 255), new(142, 60, 33, 255), new(51, 74, 129, 255) };
            for (int i = 0; i < 3; ++i)
            {
                float x = 49 + 485 * i;
                var sheet = CreateBox(t, "Message " + i, new(x, -168), new(466, 326),
                    top, top, top, IndieCream);
                sheet.transform.localRotation = Quaternion.Euler(0, 0, i == 1 ? .7f : -.4f);
                _agendaPapers[i] = sheet.GetComponent<Image>();
                TicketEdge.Cut(sheet, IndieInk, 12, 3f);
                var edge = CreateBox(sheet.transform, "Topic", new(11, -11), new(444, 78), top, top, top, colours[i]);
                TicketEdge.Cut(edge, IndieInk, 9, 2f);
                AddIndieTapeStrip(sheet.transform, "Tape", new(-30, 0), new(.5f, 1), -3f + i * 2f, 122);
                CreateIndieText(edge.transform, "Title", RetroNotes.Title(i), 25, Color.white, new(20, -8), new(263, 65));
                CreateIndieText(edge.transform, "Length", RetroPlan.Duration(i) + T(" МИН", " MIN", " 分钟"), 23,
                    Color.white, new(289, -8), new(133, 65), TextAnchor.MiddleRight);
                _agendaQuotes[i] = CreateIndieText(sheet.transform, "Text", "", 26, IndieInk,
                    new(30, -111), new(406, 188), TextAnchor.UpperLeft, heavy: false);
            }
            const float dx = 95f;
            var rail = CreateBox(t, "Timeline", new(55, -554), new(dx * 15, 97), top, top, top, IndieCream);
            TicketEdge.Cut(rail, IndieInk, 12, 3);
            for (int i = 0; i <= 15; ++i)
            {
                if (i % 5 == 0)
                    CreateIndieText(t, "Time", RetroNotes.Clock(i), 23, IndieCream, new(5 + dx * i, -503),
                        new(100, 49), TextAnchor.MiddleCenter);
                if (i != 0 && i < 15)
                    CreateBox(rail.transform, "Rule", new(dx * i - 1, -6), new(2, i % 5 == 0 ? 85 : 17), top, top, top, border);
            }
            for (int i = 0; i < 3; ++i)
            {
                float width = dx * RetroPlan.Duration(i) - 8;
                var block = CreateBox(rail.transform, "Interval " + i, Vector2.zero, new(width, 85), top, top, top, colours[i]);
                TicketEdge.Cut(block, IndieInk, 10, 2);
                _agendaIntervals[i] = (RectTransform)block.transform;
                _agendaTops[i] = CreateIndieText(block.transform, "Range", "", 22, Color.white,
                    Vector2.zero, new(width - 9, 81), TextAnchor.MiddleCenter, mid, mid);
            }
            _agendaHelp = CreateIndieText(t, "Instruction", "", 25, IndieCream, new(56, -665),
                new(1420, 100), TextAnchor.MiddleLeft, heavy: false);
            _agendaDesk.SetActive(false);
        }

        private static string AgendaInstruction(RetroPlan plan, int mask)
        {
            if (mask != 7) return T("Магниты дают за задания. Собери все три и отнеси на стойку у входа в питч-арену.",
                "Jobs earn magnets. Take all three to the desk at the entrance to the pitch arena.",
                "完成任务领取磁贴。集齐三块后，带到路演区入口的柜台。");
            if (plan.Filed && plan.Transcript) return RetroNotes.Correction(plan) +
                T("\nЗапусти ретро на мониторе справа от доски [E].",
                    "\nStart the retro at the monitor to the right of the board [E].", "\n按 [E] 在板子右边的显示器上开始复盘会。");
            if (plan.Filed) return T("Все успевают. Запусти ретро на мониторе справа от доски [E].",
                "Everyone fits. Start the retro at the monitor to the right of the board [E].",
                "时间安排好了。按 [E] 在板子右边的显示器上开始复盘会。");
            if (plan.Count == 3) return RetroNotes.Diagnosis(plan) + T(
                "\nСверху [E] сними один или несколько магнитов. Остальные сдвинутся влево.\nСнизу [E] верни их в нужном порядке. Каждый встанет в конец.",
                "\nRemove one or more top magnets [E]. The rest slide left.\nPick them from below [E] in the order you want. Each goes on the end.",
                "\n按 [E] 从上排取下一块或多块磁贴，其余磁贴会向左移。\n按所需顺序从下排选取磁贴 [E]，每块都会排在末尾。");
            return T("Доска слева от монитора. Выбери магнит внизу [E], он встанет в конец.\nСверху [E] можно снять любой магнит. Остальные сдвинутся влево.",
                "On the board left of the monitor, pick a bottom magnet [E] to add it at the end.\nRemove any top magnets [E]. The rest slide left.",
                "在显示器左边的板上，按 [E] 选择下排磁贴，排到末尾。\n按 [E] 可取下上排任意磁贴，其余磁贴会向左移。");
        }

        private void PointToIntake(GameStateManager game)
        {
            var d = Floor2Director.Instance;
            var p = Player.PlayerFPSController.Instance;
            if (WalkEnabled && (RetroNotes.Available(d) || d && d.ReturningForDeed) &&
                game.CurrentFloor == 2 && p && p.PlayerCamera && !p.IsDowned && !p.CarriedPartner &&
                _objectiveTitleText && _objectiveTitleText.gameObject.activeInHierarchy)
            {
                if (_walker != p || _intakeWalk == null)
                {
                    _walker = p;
                    _intakeWalk = new IntakeWalk(p);
                }
                if (_intakeWalk.Sight(d, out var where, out string label))
                {
                    ShowWaypoint(p, where, label);
                    return;
                }
            }
            if (_jobArrow.activeSelf) _jobArrow.SetActive(false);
        }

        private void ReadAgenda(GameStateManager game)
        {
            bool reading = RetroNotes.Reading(game);
            if (_agendaDesk.activeSelf != reading)
            {
                _fileOverCaption.alpha = _fileOverPrompt.alpha = reading ? 0f : 1f;
                _agendaDesk.SetActive(reading);
            }
            if (!reading && game.CurrentScreen == GameScreen.Playing) PointToIntake(game);
            else if (_jobArrow.activeSelf) _jobArrow.SetActive(false);
            if (!reading) return;
            var d = Floor2Director.Instance;
            var plan = d.Agenda;
            int mask = d.CompletedNodes & 7;
            int seconds = d.SignatureSeconds;
            bool offered = d.DeedOffered;
            if (offered && GameInput.GetKeyDown(KeyCode.Tab)) d.ToggleDeed();
            bool tracking = offered && d.DeedRequested;
            int key = (((plan.Code * 8 + mask) << 5) | seconds) * 3 + (tracking ? 2 : offered ? 1 : 0);
            if (key == _agendaKey) return;
            _agendaKey = key;
            _deedTab.SetActive(offered);
            if (offered) _deedAction.text = tracking
                ? T("[Tab] К основной задаче", "[Tab] Back to main task", "[Tab] 返回主任务")
                : T("[Tab] К выписке о доле", "[Tab] Track the deed", "[Tab] 寻找股权证明");
            _agendaRules.text = RetroNotes.Rules(plan.Transcript);
            _agendaHelp.text = seconds > 0 ? RetroNotes.TimeLeft(seconds) : !tracking ? AgendaInstruction(plan, mask)
                : UseRuler && Floor3.BatchNotes.Enabled
                ? T("Выписка лежит на принтере в архиве. Забери её [E], и стрелка снова укажет на основную задачу.\nАлиса: На обороте заводская шкала. На третьем пригодится.",
                    "Take the deed from the archive printer [E]. The arrow will return to your main task.\nAlice: There’s a factory scale on the back. Handy on Floor 3.",
                    "按 [E] 从档案室的打印机上取走股权证明，箭头就会重新指向主任务。\n爱丽丝：背面是工厂的刻度表，到三楼能用上。")
                : T("Забери выписку с принтера в архиве [E], и стрелка вернётся к основной задаче.\nАлиса: Сберегите лист для Виктории из СБ.",
                    "Take the deed from the archive printer [E]. The arrow will return to your main task.\nAlice: Save it for Viktoria in Security.",
                    "按 [E] 从档案室的打印机上取走股权证明，箭头就会重新指向主任务。\n爱丽丝：把它留给安保部的维多利亚。");
            for (int i = 0; i < 3; ++i)
            {
                bool got = (mask & (1 << i)) != 0;
                _agendaPapers[i].color = got ? IndieCream : new Color32(173, 190, 183, 255);
                _agendaQuotes[i].text = got ? RetroNotes.Note(plan, i) :
                    T("Нет магнита\n", "Not collected\n", "尚未领取\n") + RetroNotes.Hint(i);
                int slot = plan.Slot(i);
                _agendaIntervals[i].gameObject.SetActive(slot >= 0);
                if (slot < 0) continue;
                int start = plan.Start(slot);
                _agendaIntervals[i].anchoredPosition = new(4 + 95 * start, -6);
                _agendaTops[i].text = RetroNotes.Title(i) + "\n" + RetroNotes.Clock(start) + " – " +
                    RetroNotes.Clock(start + RetroPlan.Duration(i));
            }
        }
    }
}
