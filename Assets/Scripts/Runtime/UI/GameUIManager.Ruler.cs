using HowToVibeCoder.Core;
using HowToVibeCoder.Floor3;
using HowToVibeCoder.Narrative;
using UnityEngine;
using static HowToVibeCoder.Core.LocalizationDB;

namespace HowToVibeCoder.UI
{
    public sealed partial class GameUIManager
    {
        // A second way to read the same slips. The deed goes under the paper,
        // never into the machine. Only pressing CHECK on the real meter pays.
        private static readonly bool UseRuler = !System.Array.Exists(System.Environment.GetCommandLineArgs(),
            value => string.Equals(value, "-storyPlainSlips", System.StringComparison.OrdinalIgnoreCase));
        private GameObject _slipFront, _rulerTab, _rulerPage;
        private RectTransform _lamp;
        private int _rulerLayout;
        private float _lampX;
        private const float ScaleLeft = 424f, Pitch = 178f;

        private void SetSlipFront(GameObject page)
        {
            _slipFront = page;
            _rulerPage = _rulerTab = null;
            _rulerLayout = 0;
            _lamp = null;
        }

        private void CloseRuler()
        {
            if (!_rulerPage || !_rulerPage.activeSelf) return;
            _rulerPage.SetActive(false);
            _slipFront.SetActive(true);
        }

        private void ReadRuler(GameStateManager game, Floor3Director floor)
        {
            // Called only inside the local, held N view. No new gameplay binding.
            bool eligible = UseRuler && floor.Batch.Ready && floor.FuseMask == 7 && FactoryShare.HasCopy(game);
            int layout = eligible ? SlipPunches.Layout(floor.ReadBuildSlip(0), floor.ReadBuildSlip(1), floor.ReadBuildSlip(2)) : 0;
            if (layout == 0)
            {
                CloseRuler();
                if (_rulerTab && _rulerTab.activeSelf) _rulerTab.SetActive(false);
                return;
            }
            if (!_rulerTab)
                _rulerTab = RulerTab(_slipFront.transform,
                    T("[Tab] Подложить выписку", "[Tab] Slide deed underneath", "[Tab] 垫入股权证明"));
            else if (!_rulerTab.activeSelf) _rulerTab.SetActive(true);
            bool flip = GameInput.GetKeyDown(KeyCode.Tab);
            if (_rulerPage && _rulerPage.activeSelf && flip) { CloseRuler(); return; }
            if (!flip && (!_rulerPage || !_rulerPage.activeSelf)) return;
            if (!_rulerPage || layout != _rulerLayout)
            {
                if (_rulerPage) RetireUiElement(_rulerPage);
                BuildRuler(layout);
            }
            if (flip)
            {
                _slipFront.SetActive(false);
                _rulerPage.SetActive(true);
                _lampX = ScaleLeft;
            }
            else
            {
                // Optional reading aid. No mouse button, wheel or movement key
                // is used. All nine cutouts remain legible without the lamp.
                float delta = GameInput.MouseDelta.x * 13f;
                if (delta == 0f) return;
                _lampX = Mathf.Clamp(_lampX + delta, ScaleLeft, ScaleLeft + 5 * Pitch);
            }
            _lamp.anchoredPosition = new Vector2(_lampX, -184f);
        }

        private GameObject RulerTab(Transform page, string label)
        {
            var top = Vector2.up;
            var tab = CreateBox(page, "DeedTab", new(592, -23), new(420, 58), top, top, top, IndieAmber);
            TicketEdge.Cut(tab, IndieInk, 12, 3f);
            CreateIndieText(tab.transform, "Action", label, 22, IndieInk, new(8, 0), new(404, 58), TextAnchor.MiddleCenter);
            return tab;
        }

        private void BuildRuler(int layout)
        {
            _rulerLayout = layout;
            var mid = Vector2.one * .5f;
            var top = Vector2.up;
            var baseInk = new Color32(23, 45, 59, 255);
            var glass = new Color32(98, 229, 213, 255);
            var shadow = new Color32(10, 28, 38, 255);
            _rulerPage = CreateBox(_batchDesk.transform, "FactoryRuler", Vector2.zero, new(1488, 782), mid, mid, mid, baseInk);
            TicketEdge.Cut(_rulerPage, IndieInk, 27, 4f);
            var t = _rulerPage.transform;
            CreateIndieText(t, "Title", T("ЧЕКИ НА ПРОСВЕТ", "BACKLIT SLIPS", "透光核对小票"),
                32, glass, new(52, -26), new(510, 52));
            RulerTab(t, T("[Tab] Вернуться к суммам", "[Tab] Back to totals", "[Tab] 返回合计"));
            CreateIndieText(t, "Close", T("ОТПУСТИ N, ЧТОБЫ УБРАТЬ ЧЕКИ", "RELEASE N TO PUT THE SLIPS AWAY", "松开 N 收起小票"),
                19, IndieCream, new(1024, -25), new(413, 54), TextAnchor.MiddleRight);
            CreateIndieText(t, "Dialogue", T(
                    "Петрович: На обороте выписки заводская шкала. А лишние дырки откуда?\nКристина: Жабычу доверили дырокол.",
                    "Petrovich: The factory scale’s on the back of my deed. Why the extra holes?\nKristina: Someone gave the frog a hole punch.",
                    "彼得罗维奇：股权证明背面有工厂的刻度。怎么多了几个孔？\n克里斯蒂娜：有人把打孔机交给了漏洞蛙。"),
                25, IndieCream, new(53, -86), new(1382, 82), heavy: false);

            var bed = CreateBox(t, "Deed", new(52, -181), new(1384, 420), top, top, top, shadow);
            TicketEdge.Cut(bed, IndieInk, 16, 3f);
            CreateIndieText(t, "Calibration", T("СТОЙКИ", "RACKS", "机架"), 23, glass, new(98, -186), new(243, 66));
            for (int digit = 0; digit < 6; digit++)
            {
                float x = ScaleLeft + digit * Pitch;
                CreateIndieText(t, "Scale " + digit, digit.ToString(), 38, glass, new(x - 56, -186), new(112, 66), TextAnchor.MiddleCenter);
                CreateBox(t, "Scale line", new(x - 2, -248), new(4, 334), top, top, top, glass);
            }
            for (int row = 0; row < 3; row++)
            {
                var slip = CreateBox(t, "Strip " + row, new(71, -256 - 109 * row), new(1346, 94), top, top, top, IndieCream);
                TicketEdge.Cut(slip, IndieInk, 9f, 3f);
                var strip = slip.transform;
                CreateIndieText(strip, "Racks", NightBatch.Pair(row), 38, ColStampRed, new(30, 0), new(215, 94));
                CreateBox(strip, "Rule", new(246, -10), new(3, 74), top, top, top, IndieInk);
                for (int digit = 0; digit < 6; digit++)
                {
                    float x = ScaleLeft - 71 + digit * Pitch;
                    if (digit > 0) CreateBox(strip, "Fold", new(x - Pitch / 2f, -9), new(2, 76), top, top, top, new Color32(184, 164, 119, 164));
                    if (!SlipPunches.Window(layout, row, digit)) continue;
                    var cut = CreateBox(strip, "Cut " + digit, new(x - 43, -13), new(86, 68), top, top, top, shadow);
                    TicketEdge.Cut(cut, new Color32(163, 140, 101, 255), 9, 3);
                    CreateIndieText(cut.transform, "Read", digit.ToString(), 39, glass, Vector2.zero, new(86, 68), TextAnchor.MiddleCenter);
                }
            }

            var lamp = CreateBox(t, "Lamp", Vector2.zero, new(120, 411), top, top, new(.5f, 1f), new Color32(255, 195, 59, 37));
            _lamp = (RectTransform)lamp.transform;
            TicketEdge.Cut(lamp, IndieAmber, 10, 4f);
            CreateBox(_lamp, "Grip", new(18, -403), new(84, 9), top, top, top, IndieAmber);
            CreateIndieText(t, "Rule", T(
                    "У стойки A два чека: A + B и C + A. Общая прорезь даст цифру A. Так же найди B и C.",
                    "Rack A is on two slips: A + B and C + A. Their shared hole gives A. Find B and C the same way.",
                    "机架 A 出现在 A + B 和 C + A 两张小票上。两排都有孔的那一列就是 A。同理找出 B 和 C。"),
                25, IndieCream, new(53, -611), new(1382, 73), heavy: false);
            CreateIndieText(t, "How", T(
                    "Мышь двигает лампу. Отпусти N и выставь ПИН на барабанах [E].",
                    "Move the mouse to slide the lamp. Release N and turn the dials [E].",
                    "移动鼠标可滑动灯条。松开 N，按 [E] 转动数字盘。"),
                24, glass, new(53, -694), new(1382, 57));
        }
    }
}
