using HowToVibeCoder.Core;
using HowToVibeCoder.Floor4;
using HowToVibeCoder.Player;
using UnityEngine;
using UnityEngine.UI;
using static HowToVibeCoder.Core.LocalizationDB;

namespace HowToVibeCoder.UI
{
    public sealed partial class GameUIManager
    {
        private GameObject _evidenceDesk;
        // Player and local purchase input run in Update, the folder closes
        // in LateUpdate. Never submit the hidden stand on that release frame.
        internal static bool AuditCoversInput(GameStateManager game) =>
            AuditFile.Reading(game) || (Instance && Instance._evidenceDesk && Instance._evidenceDesk.activeInHierarchy);

        // A pickup or Resume can reveal the notes in LateUpdate after
        // Player.Update has already run. Protect their first release too.
        internal static bool SlipWasVisible(int floor) => Instance &&
            (floor == 2 && Instance._agendaDesk && Instance._agendaDesk.activeInHierarchy ||
             floor == 3 && Instance._batchDesk && Instance._batchDesk.activeInHierarchy);

        private CanvasGroup _fileOverCaption, _fileOverPrompt;
        private Text _auditQuestion;
        private readonly Text[] _fileTime = new Text[3], _fileBody = new Text[3], _fileKeys = new Text[2];
        private readonly Image[] _fileStocks = new Image[3];
        private int _fileContents = -1;

        private GameObject _choicePins;
        private RectTransform _keysPin, _passPin;
        private CaseWalk _walk;
        private PlayerFPSController _walker;
        internal static readonly bool WalkEnabled = !System.Array.Exists(System.Environment.GetCommandLineArgs(),
            value => string.Equals(value, "-storyNoGuide", System.StringComparison.OrdinalIgnoreCase));

        private void PointToFile(GameStateManager game, Floor4Director d)
        {
            var p = PlayerFPSController.Instance;
            if (WalkEnabled && d && !d.Finished && !d.HasHostReport && !d.BossActive && !(d.Boss && d.Boss.Defeated) &&
                game.CurrentFloor == 4 && p && p.PlayerCamera && !p.IsDowned && !p.CarriedPartner &&
                _objectiveTitleText && _objectiveTitleText.gameObject.activeInHierarchy &&
                !GameSaveSystem.IsLoadPending && !CampaignLiftTransition.IsActive && !GameSaveSystem.DetachedGuest)
            {
                if (_walker != p)
                {
                    _walker = p;
                    _walk = new CaseWalk(p);
                }
                if (_walk.Sight(AuditFile.Guided(d), d.LaserMask, out var where, out string label))
                {
                    if (ShowBothOptions(p.PlayerCamera))
                    {
                        if (_jobArrow.activeSelf) _jobArrow.SetActive(false);
                        return;
                    }
                    if (_choicePins.activeSelf) _choicePins.SetActive(false);
                    ShowWaypoint(p, where, label);
                    return;
                }
            }
            if (_jobArrow.activeSelf) _jobArrow.SetActive(false);
            if (_choicePins.activeSelf) _choicePins.SetActive(false);
        }

        private bool ShowBothOptions(Camera camera)
        {
            if (!_walk.ChoicePins(out var keys, out var pass)) return false;
            var field = ((RectTransform)_choicePins.transform).rect;
            bool Fit(Vector3 target, out Vector2 position)
            {
                var point = camera.WorldToViewportPoint(target);
                position = new Vector2((point.x - .5f) * field.width, (point.y - .5f) * field.height + 85);
                return point.z > 0 && Mathf.Abs(position.x) < field.width * .5f - 85 &&
                    Mathf.Abs(position.y) < field.height * .5f - 196;
            }
            if (!Fit(keys, out var a) || !Fit(pass, out var b) || Mathf.Abs(a.x - b.x) < 169) return false;
            ReadSigns(camera, field);
            _keysPin.anchoredPosition = ClearBearing(ref _leftLane, a, _keysPin, false, b);
            _passPin.anchoredPosition = ClearBearing(ref _rightLane, b, _passPin, false, _keysPin.anchoredPosition);
            if (!_choicePins.activeSelf) _choicePins.SetActive(true);
            return true;
        }

        private RectTransform OptionPin(string name, string title, GameObject layer = null)
        {
            var mid = Vector2.one * .5f;
            var tab = CreateBox((layer ? layer : _choicePins).transform, name, Vector2.zero, new(153, 40), mid, mid, mid, IndieAmber);
            TicketEdge.Cut(tab, IndieInk, 12, 2);
            CreateIndieText(tab.transform, "Option", title, 18, IndieInk, Vector2.zero, new(142, 35),
                TextAnchor.MiddleCenter, mid, mid);
            var point = CreateBox(tab.transform, "Arrow", new(0, -30), new(28, 28), mid, mid, mid, IndieAmber);
            point.GetComponent<Image>().sprite = _slotNeedleDownSprite;
            return (RectTransform)tab.transform;
        }

        private void BuildEvidenceDesk()
        {
            if (!Narrative.TicketSeventeen.Enabled) BuildDispatchArrow();
            // The folder covers the centre, but a two-line subtitle can peek
            // out below the bottom edge. Mask it without consuming the queue.
            _fileOverCaption = _hudBannerObj.AddComponent<CanvasGroup>();
            _fileOverPrompt = _hudPromptRow.gameObject.AddComponent<CanvasGroup>();
            var hud = _panels[GameScreen.Playing];
            var mid = Vector2.one * .5f;
            _choicePins = CreateBox(hud.transform, "EvidenceOptions", Vector2.zero, Vector2.zero,
                Vector2.zero, Vector2.one, mid, Color.clear);
            _choicePins.AddComponent<CanvasGroup>().blocksRaycasts = false;
            _keysPin = OptionPin("Keys", T("A   КЛЮЧИ", "A   KEYS", "A   密钥"));
            _passPin = OptionPin("Token", T("B   ТОКЕН", "B   TOKEN", "B   令牌"));
            _choicePins.SetActive(false);
            var top = Vector2.up;
            var tint = new Color32(32, 57, 57, 255);
            var brass = new Color32(247, 185, 87, 255);
            _fileContents = -1;
            _evidenceDesk = CreateBox(hud.transform, "EvidenceDesk", Vector2.zero, Vector2.zero,
                Vector2.zero, Vector2.one, mid, new Color32(14, 14, 12, 176));
            _evidenceDesk.AddComponent<CanvasGroup>().blocksRaycasts = false;
            var folder = CreateBox(_evidenceDesk.transform, "Folder", Vector2.zero, new(1488, 756), mid, mid, mid, tint);
            TicketEdge.Cut(folder, IndieInk, 24, 4);
            BindImpressions(folder);
            var t = folder.transform;
            CreateIndieText(t, "Department", T("БЮРО ДОПУСКА   /   04", "RECEPTION   /   04", "接待处   /   04"),
                25, brass, new(52, -30), new(640, 52));
            CreateIndieText(t, "Release", T("ОТПУСТИ N, ЧТОБЫ УБРАТЬ ПАПКУ", "RELEASE N TO PUT THE FILE AWAY", "松开 N 收起文件夹"),
                19, IndieCream, new(780, -31), new(654, 47), TextAnchor.MiddleRight);
            _auditQuestion = CreateIndieText(t, "Statement", "", 27, IndieCream, new(52, -88), new(1388, 78),
                TextAnchor.UpperLeft, heavy: false);
            for (int i = 0; i < 3; ++i)
            {
                float x = 50 + 469 * i;
                var sheet = CreateBox(t, "Log" + (i + 1), new(x, i == 1 ? -175 : -185), new(447, 390),
                    top, top, top, IndieCream);
                sheet.transform.localRotation = Quaternion.Euler(0, 0, i == 1 ? -1.2f : .65f);
                TicketEdge.Cut(sheet, IndieInk, 11, 2.5f);
                _fileStocks[i] = sheet.GetComponent<Image>();
                var paper = sheet.transform;
                AddIndieTapeStrip(paper, "Clip", new(0, -6), new(.5f, 1), 2f - i * 2f, 151);
                CreateIndieText(paper, "Source", AuditFile.Caption(i), 22, ColStampRed, new(30, -32), new(391, 49));
                CreateBox(paper, "Divider", new(31, -88), new(385, 2), top, top, top, IndieInk);
                _fileTime[i] = CreateIndieText(paper, "Time", "", 34, tint, new(30, -102), new(391, 59),
                    overrideFont: LocalizationDB.GetMonoFont());
                _fileBody[i] = CreateIndieText(paper, "Entry", "", 25, IndieInk, new(30, -172), new(388, 190),
                    TextAnchor.UpperLeft, heavy: false);
            }
            CreateBox(t, "Fold", new(52, -611), new(1382, 2), top, top, top, new Color32(146, 174, 166, 255));
            CreateIndieText(t, "Keys", T("ПОЛИГРАФ", "POLYGRAPH", "测谎仪"),
                20, IndieCream, new(52, -641), new(226, 60));
            for (int i = 0; i < 2; ++i)
            {
                float x = 309 + 553 * i;
                var tag = CreateBox(t, "Pass" + (i + 1), new(x, -643), new(78, 60),
                    top, top, top, i == 0 ? brass : new Color32(106, 230, 188, 255));
                TicketEdge.Cut(tag, IndieInk, 9, 2);
                CreateIndieText(tag.transform, "Serial", "0" + (i + 1), 24, IndieInk,
                    Vector2.zero, new(70, 56), TextAnchor.MiddleCenter, mid, mid);
                _fileKeys[i] = CreateIndieText(t, "KeyLocation" + (i + 1), "", 24, IndieCream,
                    new(x + 95, -630), new(420, 83), heavy: false);
            }
            _evidenceDesk.SetActive(false);
        }

        private static string KeyLocation(Floor4Director d, int index) =>
            d.IdentityVerified ? T("В полиграфе", "Fitted to polygraph", "已插入测谎仪") :
            (d.KeyMask & (1 << index)) != 0 ? T("С собой", "Collected", "已领取") :
            index == 0 ? T("За стойками у Виктории", "Behind the audit stands", "在维多利亚旁的审计台后方")
                : T("У журнала 3", "By log 3", "在 3 号日志台旁");

        private static string PendingSheet(int i) => i switch
        {
            0 => T("За комнатой с полиграфом, у дальней стены.", "Past the polygraph room, near the far wall.", "测谎室后面，靠近远墙。"),
            1 => T("Между рабочими столами напротив бюро.", "Between the desks across from reception.", "接待处对面的工位之间。"),
            _ => T("У белых шкафов возле лестницы.", "By the white cabinets near the stairs.", "楼梯旁的白色档案柜边。")
        };

        // This is a local readout, not a menu. N never takes the cursor or
        // pauses a partner, and a final report can always replace the HUD.
        private void ReadEvidence(GameStateManager game)
        {
            if (!_evidenceDesk) return;
            var d = Floor4Director.Instance;
            bool reading = AuditFile.Reading(game);
            if (reading != _evidenceDesk.activeSelf)
                _fileOverCaption.alpha = _fileOverPrompt.alpha = reading ? 0f : 1f;
            if (!reading && game.CurrentScreen == GameScreen.Playing) PointToFile(game, d);
            else
            {
                if (_jobArrow.activeSelf) _jobArrow.SetActive(false);
                if (_choicePins.activeSelf) _choicePins.SetActive(false);
            }
            if (!reading)
            {
                CloseImpressions();
                if (_evidenceDesk.activeSelf) _evidenceDesk.SetActive(false);
                return;
            }
            int contents = (d.AuditMask & 7) | ((d.KeyMask & 3) << 3) |
                (d.IdentityVerified ? 32 : 0) | (d.LeaksSealed ? 64 : 0);
            if (_fileContents != contents)
            {
                _fileContents = contents;
                _auditQuestion.text = AuditFile.Instruction(d);
                for (int i = 0; i < 3; ++i)
                {
                    bool found = (contents & (1 << i)) != 0;
                    _fileStocks[i].color = found ? IndieCream : new Color32(192, 204, 194, 255);
                    _fileTime[i].font = found ? LocalizationDB.GetMonoFont() : LocalizationDB.GetGameplayFont();
                    _fileTime[i].text = found ? AuditFile.Stamp(i) : T("Нет листа", "Not filed", "尚未收集");
                    _fileBody[i].text = found ? AuditFile.Note(i) : PendingSheet(i);
                }
                for (int i = 0; i < 2; ++i) _fileKeys[i].text = KeyLocation(d, i);
            }
            ReadImpressions(d);
            if (!_evidenceDesk.activeSelf) _evidenceDesk.SetActive(true);
        }
    }
}
