using HowToVibeCoder.Core;
using HowToVibeCoder.Floor4;
using UnityEngine;
using UnityEngine.UI;
using static HowToVibeCoder.Core.LocalizationDB;

namespace HowToVibeCoder.UI
{
    public sealed partial class GameUIManager
    {
        // Only the two physical receipts go on the comparison glass. Reading
        // is local even in a shared office; the submission is still at a stand.
        private GameObject _fileFront, _printTab, _printGlass;
        private RectTransform _archiveSlide;
        private Text _printCaption, _printHint;
        private PrintRegister _register;
        private int _printStage;

        private struct PrintRegister
        {
            private int _turn;
            private bool _back;
            private float _travel;
            internal float Angle, Tilt;
            internal static PrintRegister Start => new() { _turn = 3, _back = true, Angle = 135f, Tilt = 180f };

            // With the film backwards all three toe pads line up but the
            // kernel is in the other gap. Don't score a passing position.
            internal int Match => _turn != 0 || Mathf.Abs(Mathf.DeltaAngle(Angle, 0f)) > .01f ? 0 :
                _back && Tilt == 180f ? 1 : !_back && Tilt == 0f ? 2 : 0;

            internal void Advance(int direction, float mouse, bool flip, float dt)
            {
                if (flip)
                {
                    _back = !_back;
                    _travel = 0f;
                }
                else
                {
                    if (direction == 0)
                    {
                        _travel += mouse;
                        // Keep every detent of a quick swipe. Only complete
                        // revolutions cancel out, not large input frames.
                        direction = (int)(_travel / 6f) % 8;
                        _travel %= 6f;
                    }
                    else _travel = 0f;
                    _turn = (_turn + 8 - direction) % 8;
                }
                Tilt = Mathf.MoveTowards(Tilt, _back ? 180f : 0f, dt * 720f);
                Angle = Mathf.MoveTowardsAngle(Angle, _turn * 45f, dt * 360f);
            }
        }

        private void BindImpressions(GameObject folder)
        {
            _fileFront = folder;
            _printTab = _printGlass = null;
            _archiveSlide = null;
            _printCaption = _printHint = null;
        }

        private void CloseImpressions()
        {
            if (!_printGlass || !_printGlass.activeSelf) return;
            _printGlass.SetActive(false);
            _fileFront.SetActive(true);
        }

        private void ReadImpressions(Floor4Director d)
        {
            if (!AuditFile.CanCompare(d))
            {
                CloseImpressions();
                if (_printTab && _printTab.activeSelf) _printTab.SetActive(false);
                return;
            }
            if (!_printTab)
            {
                var top = Vector2.up;
                _printTab = CreateBox(_fileFront.transform, "ComparePrints", new(514, -26), new(460, 58),
                    top, top, top, IndieAmber);
                TicketEdge.Cut(_printTab, IndieInk, 12, 3f);
                CreateIndieText(_printTab.transform, "Action",
                    T("[Tab] Наложить оттиски", "[Tab] Overlay paw prints", "[Tab] 叠放爪印"), 22, IndieInk,
                    new(8, 0), new(444, 58), TextAnchor.MiddleCenter);
            }
            else if (!_printTab.activeSelf) _printTab.SetActive(true);

            bool tab = GameInput.GetKeyDown(KeyCode.Tab);
            if (!_printGlass || !_printGlass.activeSelf)
            {
                if (!tab) return;
                if (!_printGlass) BuildImpressions();
                _fileFront.SetActive(false);
                _printGlass.SetActive(true);
                _register = PrintRegister.Start;
                _printStage = -1;
            }
            else if (_printStage == 2)
            {
                if (tab) CloseImpressions();
                return;
            }
            else
            {
                bool left = GameInput.GetKeyDown(KeyCode.A) || GameInput.GetKeyDown(KeyCode.LeftArrow);
                bool right = GameInput.GetKeyDown(KeyCode.D) || GameInput.GetKeyDown(KeyCode.RightArrow);
                int step = (right ? 1 : 0) - (left ? 1 : 0);
                _register.Advance(step, GameInput.MouseDelta.x, tab, Time.unscaledDeltaTime);
            }
            _archiveSlide.localRotation = Quaternion.Euler(0, 0, _register.Angle) * Quaternion.Euler(0, _register.Tilt, 0);
            if (_printStage == _register.Match) return;
            _printStage = _register.Match;
            _printCaption.text = _printStage switch
            {
                2 => T("Петрович: У вас на ведомости гречка!\nВиктория: Копия гречки. Оригинал он съел.",
                    "Petrovich: There's buckwheat on your payroll!\nViktoria: A copy of it. He ate the original.",
                    "彼得罗维奇：工资表上有一粒荞麦！\n维多利亚：那是复印件。原件被它吃了。"),
                1 => T("Петрович: Пальцы на месте. А крупинка с другой стороны.",
                    "Petrovich: The toes line up. The grain's on the wrong side.",
                    "彼得罗维奇：脚趾对上了，谷粒却在另一边。"),
                _ => T("Совмести подпись из архива с отпечатком из буфета. Что между пальцами?",
                    "Match the archive signature to the canteen print. What's between the toes?",
                    "把档案室的签名与食堂的爪印重合。趾间夹着什么？")
            };
            _printHint.text = _printStage == 2
                ? T("ОТПЕЧАТКИ СОВПАЛИ     [Tab] К записям", "PRINTS MATCH     [Tab] Back to the file", "爪印吻合     [Tab] 返回记录")
                : T("Мышь или [A] [D]   Повернуть кальку        [Tab]   Перевернуть",
                    "Mouse or [A] [D]   Rotate the tracing        [Tab]   Flip it over",
                    "鼠标或 [A] [D] 旋转描图纸        [Tab] 翻面");
        }

        private void BuildImpressions()
        {
            var mid = Vector2.one * .5f;
            var top = Vector2.up;
            var teal = new Color32(26, 57, 57, 255);
            var brass = new Color32(251, 192, 87, 255);
            var green = new Color32(23, 101, 88, 255);
            var rust = new Color32(187, 59, 31, 255);
            _printGlass = CreateBox(_evidenceDesk.transform, "PrintGlass", Vector2.zero, new(1488, 818), mid, mid, mid, teal);
            TicketEdge.Cut(_printGlass, IndieInk, 24, 4f);
            var t = _printGlass.transform;
            CreateIndieText(t, "Title", T("СВЕРКА ПОДПИСЕЙ", "SIGNATURE CHECK", "签名核对"),
                27, brass, new(54, -26), new(724, 54));
            CreateIndieText(t, "Close", T("ОТПУСТИ N, ЧТОБЫ УБРАТЬ ПАПКУ", "RELEASE N TO PUT THE FILE AWAY", "松开 N 收起文件夹"),
                19, IndieCream, new(778, -29), new(656, 48), TextAnchor.MiddleRight);
            CreateBox(t, "Rule", new(54, -95), new(1380, 2), top, top, top, new Color32(146, 174, 166, 255));
            for (int i = 1; i <= 2; ++i)
            {
                bool archive = i == 2;
                var ink = archive ? rust : green;
                var paper = CreateBox(t, archive ? "Archive" : "Canteen", new(archive ? 1042 : 54, -154),
                    new(392, 416), top, top, top, IndieCream);
                TicketEdge.Cut(paper, IndieInk, 11, 3f);
                var sheet = paper.transform;
                sheet.localRotation = Quaternion.Euler(0, 0, archive ? -1.2f : 1f);
                AddIndieTapeStrip(sheet, "Clip", new(0, -6), new(.5f, 1), archive ? 2 : -2, 144);
                CreateIndieText(sheet, "Source", AuditFile.Caption(i), 22, ink, new(28, -26), new(335, 46));
                CreateBox(sheet, "Divider", new(28, -81), new(336, 2), top, top, top, IndieInk);
                CreateIndieText(sheet, "Time", AuditFile.Stamp(i), 30, IndieInk, new(28, -94), new(335, 48),
                    overrideFont: LocalizationDB.GetMonoFont());
                CreateIndieText(sheet, "Token", T("КВА-06", "KVA-06", "KVA-06"), 22, ink, new(177, -94),
                    new(185, 48), TextAnchor.MiddleRight);
                var print = FrogImprint.Place(sheet, "Print", 222, new(196, -238), ink, archive);
                if (archive) print.localRotation = Quaternion.Euler(0, 0, 135f) * Quaternion.Euler(0, 180f, 0);
                CreateBox(sheet, "Line", new(28, -335), new(336, 2), top, top, top, ink);
                CreateIndieText(sheet, "Issued", archive ? T("Копия ведомости", "Payroll copy", "工资表副本") :
                    T("Один обед", "One lunch", "午餐一份"), 23, IndieInk, new(28, -346), new(336, 48), heavy: false);
            }
            Vector2 centre = new(744, -362);
            FrogImprint.Place(t, "Lightbox", 514, centre, brass, frame: true);
            FrogImprint.Place(t, "Original", 514, centre, green);
            _archiveSlide = FrogImprint.Place(t, "Tracing", 514, centre, new Color32(205, 56, 20, 162), true);
            _printCaption = CreateIndieText(t, "Observation", "", 26, IndieCream,
                new(46, -620), new(1396, 90), TextAnchor.MiddleCenter, heavy: false);
            var bar = CreateBox(t, "Instructions", new(55, -722), new(1378, 65), top, top, top, brass);
            TicketEdge.Cut(bar, IndieInk, 12, 2f);
            _printHint = CreateIndieText(bar.transform, "Hint", "", 23, IndieInk,
                new(12, 0), new(1354, 65), TextAnchor.MiddleCenter);
        }
    }
}
