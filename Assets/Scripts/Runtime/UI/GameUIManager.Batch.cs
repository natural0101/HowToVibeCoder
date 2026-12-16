using HowToVibeCoder.Core;
using HowToVibeCoder.Floor3;
using UnityEngine;
using UnityEngine.UI;
using static HowToVibeCoder.Core.LocalizationDB;

namespace HowToVibeCoder.UI
{
    public sealed partial class GameUIManager
    {
        private GameObject _batchDesk;
        private Text _batchTip;
        private readonly Text[] _billSum = new Text[3], _billCopy = new Text[3], _billState = new Text[3];
        private readonly Image[] _billPaper = new Image[3];
        private int _billKey = -1;
        private FarmWalk _farmWalk;

        private void BuildBatchSlips()
        {
            if (!Narrative.TicketSeventeen.Enabled) BuildDispatchArrow();
            _fileOverCaption = _hudBannerObj.AddComponent<CanvasGroup>();
            _fileOverPrompt = _hudPromptRow.gameObject.AddComponent<CanvasGroup>();
            var top = Vector2.up;
            var mid = Vector2.one * .5f;
            _billKey = -1;
            _batchDesk = CreateBox(_panels[GameScreen.Playing].transform, "BatchDesk", Vector2.zero, Vector2.zero,
                Vector2.zero, Vector2.one, mid, new Color32(14, 14, 12, 179));
            _batchDesk.AddComponent<CanvasGroup>().blocksRaycasts = false;
            var blue = new Color32(23, 45, 59, 255);
            var teal = new Color32(114, 226, 218, 255);
            var binder = CreateBox(_batchDesk.transform, "Carbon", Vector2.zero, new(1488, 782), mid, mid, mid, blue);
            SetSlipFront(binder);
            TicketEdge.Cut(binder, IndieInk, 27, 4);
            var t = binder.transform;
            CreateIndieText(t, "Title", T("НОЧНЫЕ СБОРКИ   /   GPU", "NIGHT BUILDS   /   GPU", "夜间构建   /   GPU"),
                32, teal, new(52, -26), new(825, 52));
            CreateIndieText(t, "Close", T("ОТПУСТИ N, ЧТОБЫ УБРАТЬ ЧЕКИ", "RELEASE N TO PUT THE SLIPS AWAY", "松开 N 收起小票"),
                19, IndieCream, new(777, -25), new(660, 54), TextAnchor.MiddleRight);
            CreateIndieText(t, "Rule", T(
                    "В чеке — сумма сборок двух стоек. ПИН — по одной цифре на стойку: A, B, C. На каждой от 0 до 5 сборок.",
                    "Each slip adds two racks together. The PIN is one digit per rack: A, B, C. Each ran 0 to 5 builds.",
                    "每张小票是两个机架的构建次数之和。密码按 A、B、C 顺序，每个机架填一位（0 至 5）。"),
                26, IndieCream, new(53, -86), new(1388, 82), TextAnchor.MiddleLeft, heavy: false);
            for (int i = 0; i < 3; ++i)
            {
                float x = 52 + 468 * i;
                var bill = CreateBox(t, "Slip " + i, new(x, -184), new(446, 397), top, top, top, IndieCream);
                _billPaper[i] = bill.GetComponent<Image>();
                TicketEdge.Cut(bill, IndieInk, 14, 3f);
                bill.transform.localRotation = Quaternion.Euler(0, 0, i == 0 ? 1f : i == 1 ? -.56f : -1.6f);
                var b = bill.transform;
                AddIndieTapeStrip(b, "Tape", new(0, -4), new(.5f, 1), i == 1 ? -5 : 3, 122);
                _billState[i] = CreateIndieText(b, "Location", "", 22, ColStampRed, new(29, -26), new(389, 54));
                CreateBox(b, "Divider", new(29, -83), new(387, 2), top, top, top, IndieInk);
                _billSum[i] = CreateIndieText(b, "Total", "", 43, blue, new(28, -87), new(390, 87),
                    TextAnchor.MiddleCenter);
                CreateBox(b, "Tear", new(29, -175), new(387, 2), top, top, top, IndieInk);
                _billCopy[i] = CreateIndieText(b, "Copy", "", 25, IndieInk,
                    new(30, -197), new(386, 176), TextAnchor.UpperLeft, heavy: false);
            }
            CreateBox(t, "Rule line", new(52, -613), new(1386, 2), top, top, top, new Color32(85, 125, 141, 255));
            _batchTip = CreateIndieText(t, "Tip", "", 25, IndieCream, new(54, -624),
                new(1377, 126), TextAnchor.MiddleLeft, heavy: false);
            _batchDesk.SetActive(false);
        }

        private void PointToFarm(GameStateManager game)
        {
            var d = Floor3Director.Instance;
            var p = Player.PlayerFPSController.Instance;
            if (WalkEnabled && BatchNotes.Guided(d) && !d.Finished && !d.BossActive &&
                !(d.Arena && d.Arena.IsClosing) && !GameSaveSystem.IsLoadPending && !CampaignLiftTransition.IsActive &&
                game.CurrentFloor == 3 && p && p.PlayerCamera && !p.IsDowned && !p.CarriedPartner &&
                _objectiveTitleText && _objectiveTitleText.gameObject.activeInHierarchy)
            {
                if (_walker != p || _farmWalk == null)
                {
                    _walker = p;
                    _farmWalk = new FarmWalk(p);
                }
                if (_farmWalk.Sight(d, out var where, out string label))
                {
                    ShowWaypoint(p, where, label);
                    return;
                }
            }
            if (_jobArrow.activeSelf) _jobArrow.SetActive(false);
        }

        private void ReadBatch(GameStateManager game)
        {
            bool reading = BatchNotes.Reading(game);
            if (_batchDesk.activeSelf != reading)
            {
                _fileOverCaption.alpha = _fileOverPrompt.alpha = reading ? 0f : 1f;
                _batchDesk.SetActive(reading);
            }
            if (!reading && game.CurrentScreen == GameScreen.Playing) PointToFarm(game);
            else if (_jobArrow.activeSelf) _jobArrow.SetActive(false);
            if (!reading) { CloseRuler(); return; }
            var d = Floor3Director.Instance;
            var batch = d.Batch;
            int mask = d.FuseMask & 7;
            ReadRuler(game, d);
            int key = batch.SaveCode * 8 + mask;
            if (key == _billKey) return;
            _billKey = key;
            _batchTip.text = BatchNotes.Tip(batch, mask);
            for (int i = 0; i < 3; ++i)
            {
                int total = d.ReadBuildSlip(i);
                bool got = total >= 0;
                _billPaper[i].color = got ? IndieCream : new Color32(178, 191, 192, 255);
                _billState[i].text = NightBatch.Letter(i) + "   /   " +
                    (!got ? T("В ШКАФУ", "IN CABINET", "在柜内") :
                    batch.Ready ? T("ВЫСТАВЛЕНО: ", "DIAL SET TO ", "当前数字：") + batch.Dial(i) :
                    i < batch.Seated ? T("В ГНЕЗДЕ", "FITTED", "已插入") : T("С СОБОЙ", "COLLECTED", "已领取"));
                _billSum[i].text = got ? NightBatch.Pair(i) + " = " + total
                    : T("Чека нет", "No slip", "缺少小票");
                _billCopy[i].text = got ? BatchNotes.Story(i) : BatchNotes.Missing(i);
            }
        }
    }
}
