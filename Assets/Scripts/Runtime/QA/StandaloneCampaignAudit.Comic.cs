using System;
using System.Collections;
using HowToVibeCoder.Coop;
using HowToVibeCoder.Core;
using HowToVibeCoder.Narrative;
using HowToVibeCoder.Player;
using UnityEngine;
using UnityEngine.UI;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
#endif

namespace HowToVibeCoder.QA
{
    public sealed partial class StandaloneCampaignAudit
    {
        private readonly bool _onlyShiftComic =
            Array.IndexOf(Environment.GetCommandLineArgs(), "-reviewShiftComic") >= 0;

        private static RawImage CheckComicFrame(string node, string key)
        {
            var image = Require(ActivePage(node).GetComponent<RawImage>(), node);
            EntryCheck(image.texture && image.texture.name == key && image.isActiveAndEnabled &&
                image.color.a > .98f && image.canvasRenderer.GetInheritedAlpha() > .98f, "wrong print: " + key);
            var view = image.rectTransform.rect;
            float ratio = (float)image.texture.width / image.texture.height;
            EntryCheck(view.height > 100 && Mathf.Abs(view.width / view.height - ratio) < .01f,
                "distorted: " + key + " " + view);
            return image;
        }

        private static void CheckComicPage(int count, string key)
        {
            var image = CheckComicFrame("ShiftIllustration", key);
            var sheet = ActivePage("OnboardingMessengerCard").GetComponent<RectTransform>();
            var feed = ActivePage("MessagesFeed").GetComponent<RectTransform>();
            int rows = 0;
            foreach (Transform row in feed)
                if (row.gameObject.activeInHierarchy && row.name.StartsWith("MsgRow_", StringComparison.Ordinal))
                    rows++;
            EntryCheck(rows == count && LayoutUtility.GetPreferredHeight(feed) <= feed.rect.height + 2f,
                "clipped text or wrong message count: " + key);
            var corners = new Vector3[4];
            float RightEdge(RectTransform rect)
            {
                rect.GetWorldCorners(corners);
                foreach (var p in corners)
                    EntryCheck(p.x >= -1f && p.y >= -1f && p.x <= Screen.width + 1f && p.y <= Screen.height + 1f,
                        "print outside canvas: " + key + " " + p);
                return corners[2].x;
            }
            float separator = RightEdge((RectTransform)image.transform.parent);
            RightEdge(sheet);
            EntryCheck(separator < corners[0].x, "chat covered by print " + key);
            string cue = count switch
            {
                1 => LocalizationDB.T("совладелец", "co-owner", "股东"),
                2 => LocalizationDB.T("доля", "share", "股份"),
                3 => LocalizationDB.T("Бухгалтерия", "Accounting", "财务部"),
                4 => LocalizationDB.T("картам", "cards", "牌上"),
                _ => LocalizationDB.T("Жабыч", "Mr. Frog", "蛙先生")
            };
            var body = Require(feed.Find($"MsgRow_{count}/Bubble/Body"), "message").GetComponent<Text>();
            EntryCheck(body.text.Contains(cue) && body.preferredHeight <= body.rectTransform.rect.height + 2f,
                "wrong language or clipped text on " + key);
        }

        private IEnumerator RunShiftComicReplay()
        {
            EntryCheck(GameProfile.IsCampaignAudit && _onlyShiftComic && !_onlyClerk && !_onlyAct && !_onlyEntry &&
                !_onlyNonCombatPages && !(LanCoopSession.Instance && LanCoopSession.Instance.IsCoopActive) &&
                !Array.Exists(Environment.GetCommandLineArgs(), arg =>
                    arg.Equals("-captureClaudeCrabVideo", StringComparison.OrdinalIgnoreCase) ||
                    arg.Equals("-lanTestHost", StringComparison.OrdinalIgnoreCase) ||
                    arg.Equals("-lanTestClient", StringComparison.OrdinalIgnoreCase)), "incompatible comic audit flags");
            _report.auditModeNote = "F1 Play callback, fixed pose, E at the hall board, three languages, skip/replay and auto close. Two staged encounters, signed by dossier shortcuts in the same scene; no boss or campaign claim.";
#if ENABLE_INPUT_SYSTEM
            var background = InputSystem.settings.backgroundBehavior;
            var keyboard = Keyboard.current ?? InputSystem.AddDevice<Keyboard>();
            IEnumerator Press(Key key)
            {
                InputSystem.QueueStateEvent(keyboard, new KeyboardState(key));
                yield return null;
                InputSystem.QueueStateEvent(keyboard, new KeyboardState());
                yield return null;
            }
            try
            {
                InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
                yield return null;
                LocalizationDB.SetLanguage(LocalizationDB.LangRu);
                yield return null;
                Require(FindUniqueActiveButton("Btn_Play"), "F1 Play").onClick.Invoke();
                yield return WaitSeconds(.20f);
                yield return CaptureFrame("shift_cover.png", GameScreen.Eyecatch, LocalizationDB.LangRu,
                    ActivePage("EyeTitle"), () => CheckComicFrame("EyecatchArt", "shift_cover"));
                yield return Press(Key.Space);
                yield return WaitSeconds(.45f);
                var state = Require(GameStateManager.Instance, "comic state");
                var player = Require(PlayerFPSController.Instance, "reader");
                EntryCheck(state.CurrentScreen == GameScreen.Playing && state.CurrentFloor == 1, "cover skip");
                RecordFloorVisit(1);
                var board = Require(GameObject.Find("Floor1_GroundHallAndTechStairs/StairHallFinish/ShiftCorkboard"), "board");
                var note = Require(board.GetComponent<FloorOneShiftNote>(), "board chat");
                var feet = board.transform.position + board.transform.forward * 1.4f;
                feet.y = PlayerFPSController.LobbyRespawn.y;
                int cash = state.Cash;
                IEnumerator Open()
                {
                    AimPlayerAt(player, feet, board.transform.position);
                    for (int i = 0; i < 4; i++) yield return null;
                    EntryCheck(ReferenceEquals(player.CurrentInteractable, note) && note.CanInteract(),
                        "missed board: " + player.CurrentPromptText);
                    yield return Press(Key.E);
                    EntryCheck(state.CurrentScreen == GameScreen.IntroComic, "E did not open the board");
                }

                yield return Open();
                yield return Press(Key.Space);
                yield return new WaitForEndOfFrame();
                CheckComicPage(2, "shift_board");
                yield return Press(Key.Escape);
                yield return WaitSeconds(.50f);
                EntryCheck(state.CurrentScreen == GameScreen.Playing, "Esc did not return to the lobby");
                yield return CaptureFrame("shift_skip.png", GameScreen.Playing);
                _report.entryChecks.Add("Play, cover, Space into hall, E on board, Space, Esc on second print");

                string[] prints = { "shift_pass", "shift_board", "shift_jet", "shift_hr", "shift_access" };
                foreach (var locale in AuditLocales)
                {
                    LocalizationDB.SetLanguage(locale.lang);
                    yield return null;
                    yield return Open();
                    for (int i = 0; i < prints.Length; i++)
                    {
                        if (i > 0) yield return Press(Key.Space);
                        string key = prints[i];
                        int count = i + 1;
                        yield return CaptureFrame(key + locale.suffix + ".png", GameScreen.IntroComic,
                            locale.lang, ActivePage("MsgRow_" + count), () => CheckComicPage(count, key));
                    }
                    if (locale.lang == LocalizationDB.LangRu)
                    {
                        double deadline = Time.realtimeSinceStartupAsDouble + 6;
                        while (state.CurrentScreen == GameScreen.IntroComic && Time.realtimeSinceStartupAsDouble < deadline)
                            yield return null;
                    }
                    else yield return Press(Key.Space);
                    yield return WaitSeconds(.65f);
                    EntryCheck(state.CurrentScreen == GameScreen.Playing && state.Cash == cash && !state.MetVeronika,
                        "reading advanced the shift or failed to close");
                    _report.languagesVerified.Add(locale.lang);
                }
                _report.entryChecks.Add("Five synced frames per locale, replay and automatic return without progression");

                // Cross the verdicts with the encounters: art must follow the encounter, not the verdict.
                LocalizationDB.SetLanguage(LocalizationDB.LangRu);
                foreach (bool escaped in new[] { false, true })
                {
                    state.BossEscapedPursuit = escaped;
                    state.BossDefeated = !escaped;
                    state.Verdict = AgentVerdict.Pending;
                    state.VerdictPayout = null;
                    state.ReportNeedsSave = false;
                    state.IsFloor2Unlocked = false;
                    state.SetScreen(GameScreen.EscapeDossier, true);
                    yield return null;
                    var expected = escaped ? AgentVerdict.Contained : AgentVerdict.Released;
                    int quote = state.QuoteBossVerdict(expected);
                    yield return Press(escaped ? Key.Digit1 : Key.Digit2);
                    EntryCheck(state.CurrentScreen == GameScreen.Victory && state.IsFloor2Unlocked &&
                        state.Verdict == expected && state.VerdictPayout == quote && state.ReportNeedsSave,
                        "failed to sign the crossed verdict");
                    yield return WaitSeconds(.35f);
                    string ending = escaped ? "shift_escape" : "shift_win";
                    yield return CaptureFrame(ending + ".png", GameScreen.Victory, LocalizationDB.LangRu,
                        ActivePage("EndingPosterArt"), () => CheckComicFrame("EndingPosterArt", ending));
                }
                _report.entryChecks.Add("Two F1 posters selected by encounter, crossed verdicts");
                EntryCheck(_report.screenshots.Count == 19, "incomplete comic frames");
            }
            finally
            {
                InputSystem.QueueStateEvent(keyboard, new KeyboardState());
                InputSystem.settings.backgroundBehavior = background;
            }
#else
            throw new InvalidOperationException("Comic audit requires the Input System");
#endif
        }
    }
}
