using System;
using System.Collections;
using HowToVibeCoder.Coop;
using HowToVibeCoder.Core;
using HowToVibeCoder.Floor2;
using HowToVibeCoder.Floor3;
using HowToVibeCoder.Narrative;
using HowToVibeCoder.Player;
using HowToVibeCoder.UI;
using UnityEngine;
using UnityEngine.SceneManagement;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
#endif

namespace HowToVibeCoder.QA
{
    public sealed partial class StandaloneCampaignAudit
    {
        private readonly bool _onlyClerk =
            Array.IndexOf(Environment.GetCommandLineArgs(), "-reviewClerk") >= 0;

        private static void ClerkCheck(bool ok, string issue)
        {
            if (!ok) throw new InvalidOperationException("Clerk replay: " + issue);
        }

        // Synthetic arena outcomes and clock edges. The player ray, offers, E,
        // queue/arrival, temporary profile and receipts are the real ones.
        private IEnumerator RunClerkReplay()
        {
            ClerkCheck(GameProfile.IsCampaignAudit && _onlyClerk && MeetingMinutes.ReplayEnabled &&
                !_onlyEntry && !_onlyAct && !_onlyNonCombatPages &&
                !(LanCoopSession.Instance && LanCoopSession.Instance.IsCoopActive) &&
                !Array.Exists(Environment.GetCommandLineArgs(), arg =>
                    arg.Equals("-captureClaudeCrabVideo", StringComparison.OrdinalIgnoreCase) ||
                    arg.Equals("-lanTestHost", StringComparison.OrdinalIgnoreCase) ||
                    arg.Equals("-lanTestClient", StringComparison.OrdinalIgnoreCase)), "incompatible audit mode");
            _report.auditModeNote = "Clerk only. Fixed poses, post-encounter fixtures, real E and F2→F3 checkpoint handoff; no cabin, network or full campaign claim.";
#if ENABLE_INPUT_SYSTEM
            var background = InputSystem.settings.backgroundBehavior;
            var keyboard = Keyboard.current ?? InputSystem.AddDevice<Keyboard>();
            Floor2InteractableStation Office(Floor2StationKind kind) => Require(
                Array.Find(FindObjectsByType<Floor2InteractableStation>(FindObjectsSortMode.None), s => s.Kind == kind), kind.ToString());
            Floor3Station Bank(Floor3StationKind kind) => Require(
                Array.Find(FindObjectsByType<Floor3Station>(FindObjectsSortMode.None), s => s.Kind == kind), kind.ToString());
            IEnumerator Aim(IInteractable desk, Vector3 feet, Vector3 target)
            {
                var player = PlayerFPSController.Instance;
                AimPlayerAt(player, feet, target);
                for (int i = 0; i < 4; i++) yield return null;
                yield return new WaitForEndOfFrame(); // DeskOffers.Presented runs in LateUpdate.
                ClerkCheck(ReferenceEquals(player.CurrentInteractable, desk) && desk.CanInteract() &&
                    !string.IsNullOrEmpty(player.CurrentPromptText), "missed " + desk + ": " + player.CurrentPromptText);
            }
            // Reading GetPromptText again would replace the live offer draft.
            // Compare the actual HUD's first line, never the other desk's price.
            string DeskLabel() => ReadUiText(GameUIManager.Instance, "HudPromptText");
            bool ShowsAmount(string label, int amount)
            {
                string firstLine = label.Split('\n')[0];
                int start = firstLine.IndexOf('$') + 1;
                if (start == 0) return false;
                int end = start;
                while (end < firstLine.Length && char.IsDigit(firstLine[end])) end++;
                return firstLine.Substring(start, end - start) == amount.ToString();
            }
            string DeskMismatch(string action, string label, int baseline, int atPress, Floor2Director floor)
            {
                var game = GameStateManager.Instance;
                return $"{action} mismatch: before={baseline}, at press={atPress}, after={game.Cash}, " +
                    $"delta={game.Cash - atPress}, earned={game.TotalEarned}, grants={game.MicroGrantsIssued}, " +
                    $"verdict={floor.Verdict}, clerk={MeetingMinutes.HasClerk(game)}, shared={floor.SharedReport}, " +
                    $"HUD before: {label}; after: {DeskLabel()}; banner: {GameUIManager.Instance.VisibleBanner}";
            }
            IEnumerator Press(IInteractable target)
            {
                ClerkCheck(ReferenceEquals(PlayerFPSController.Instance.CurrentInteractable, target) && target.CanInteract(),
                    "station changed before input: " + target);
                InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.E));
                yield return null;
                InputSystem.QueueStateEvent(keyboard, new KeyboardState());
                yield return null;
                yield return new WaitForEndOfFrame();
            }
            IEnumerator Reload()
            {
                int handle = GameStateManager.Instance.gameObject.scene.handle;
                ClerkCheck(GameSaveSystem.SaveNow() && GameSaveSystem.LoadNow(), "temporary checkpoint rejected");
                yield return WaitForEntryScene(handle);
            }
            int Recorded(Floor3Director d) =>
                (int?)Newtonsoft.Json.Linq.JObject.Parse(d.CaptureProgressJson())["RecordedBasis"] ?? -1;
            try
            {
                InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
                yield return null;
                int first = GameStateManager.Instance.gameObject.scene.handle;
                LocalizationDB.SetLanguage(LocalizationDB.LangRu);
                yield return null;
                SceneManager.LoadScene(GameSaveSystem.SceneForFloor(2));
                yield return WaitForEntryScene(first);
                RecordFloorVisit(2);
                var game = GameStateManager.Instance;
                var office = Require(Floor2Director.Instance, "Max's office");
                office.Briefed = office.InterviewVerified = true;
                office.EmployeeRecords = office.CompletedNodes = 7;
                office.FrogsDelivered = 3;
                var max = office.Boss.CaptureState();
                max.Active = false;
                max.Defeated = true;
                max.Health = 0;
                office.Boss.RestoreState(max);
                if (office.Arena) office.Arena.RestoreAfterLoad();
                ClerkCheck(FactoryShare.TryPrint(office, game), "fixture lost the optional copy");
                int before = game.Cash;
                int pending = game.gameObject.scene.handle;
                ClerkCheck(GameSaveSystem.SaveNow(), "could not save unsigned office report");
                var cancel = Office(Floor2StationKind.VerdictContain);
                yield return Aim(cancel, new Vector3(-.883f, .05f, -17.48f), new Vector3(-2, .8093f, -19.8f));
                string cancelOffer = DeskLabel();
                int cancelCash = game.Cash;
                yield return Press(cancel);
                int immediate = game.Cash - before;
                if (office.Verdict != 1 || cancelCash != before || immediate <= 0 ||
                    !ShowsAmount(cancelOffer, immediate) || MeetingMinutes.HasClerk(game))
                    ClerkCheck(false, DeskMismatch("cancel", cancelOffer, before, cancelCash, office));
                yield return CaptureFrame("clerk_cancel.png", GameScreen.Playing);
                ClerkCheck(GameSaveSystem.LoadNow(), "missing unsigned record");
                yield return WaitForEntryScene(pending);
                game = GameStateManager.Instance;
                office = Floor2Director.Instance;
                var record = Office(Floor2StationKind.VerdictRelease);
                ClerkCheck(game.Cash == before && office.Verdict == 0, "could not reverse fixture");
                foreach (var locale in AuditLocales)
                {
                    LocalizationDB.SetLanguage(locale.lang);
                    yield return null;
                    yield return Aim(record, new Vector3(.883f, .05f, -17.48f), new Vector3(2, .8093f, -19.8f));
                    string text = ReadUiText(GameUIManager.Instance, "HudPromptText");
                    ClerkCheck(text.Contains("$" + immediate) && text.Contains("\n"), "other desk not shown in " + locale.lang);
                    yield return CaptureFrame("clerk_offer" + locale.suffix + ".png", GameScreen.Playing, locale.lang);
                }
                LocalizationDB.SetLanguage(LocalizationDB.LangRu);
                yield return null;
                yield return Aim(record, new Vector3(.883f, .05f, -17.48f), new Vector3(2, .8093f, -19.8f));
                string offer = DeskLabel();
                int recordCash = game.Cash;
                yield return Press(record);
                int paid = game.Cash - before;
                if (office.Verdict != 2 || recordCash != before || paid <= 0 || paid >= immediate ||
                    !ShowsAmount(offer, paid) || !MeetingMinutes.HasClerk(game))
                    ClerkCheck(false, DeskMismatch("record", offer, before, recordCash, office));
                yield return CaptureFrame("clerk_two_pens.png", GameScreen.Playing);
                yield return Press(record);
                ClerkCheck(game.Cash == before + paid && office.Verdict == 2, "repeat payment");
                yield return CaptureFrame("clerk_transcript.png", GameScreen.Playing);
                _report.entryChecks.Add($"F2: cancel +${immediate}, record +${paid}, no second payment");
                int second = game.gameObject.scene.handle;
                ClerkCheck(office.CompleteFloor() && GameSaveSystem.QueueTravelToFloor(3), "F3 departure failed");
                yield return WaitForEntryScene(second);
                RecordFloorVisit(3);
                game = GameStateManager.Instance;
                var bank = Require(Floor3Director.Instance, "F3");
                ClerkCheck(game.CurrentFloor == 3 && GameSaveSystem.TravelFailureReason == null &&
                    game.Cash == before + paid && MeetingMinutes.HasClerk(game) && FactoryShare.HasCopy(game),
                    "lost office choice, cash or copy on arrival");
                bank.FuseMask = bank.CoolingMask = 7;
                bank.PowerOnline = true;
                bank.RestoreProgressJson(bank.CaptureProgressJson());
                var feed = Bank(Floor3StationKind.ExchangeFeed);
                yield return Aim(feed, new Vector3(-7.35f, .05f, 11.25f), new Vector3(-8, 1.25f, 13.87f));
                yield return Press(feed);
                ClerkCheck(bank.FeedOnline && Recorded(bank) == 0, "activation must not consume the take");
                int confirmed = game.Cash;
                int earned = game.TotalEarned;
                bank.Elapsed = 36.25f;
                yield return WaitSeconds(.25f);
                yield return Press(feed);
                ClerkCheck(Recorded(bank) == 0 && game.Cash == confirmed, "consumed the take below par");
                yield return WaitSeconds(.7f);
                bank.Elapsed = 12.5f;
                yield return WaitSeconds(.22f);
                yield return CaptureFrame("clerk_peak.png", GameScreen.Playing);
                bank.Elapsed = 12.5f;
                yield return Press(feed);
                ClerkCheck(Recorded(bank) == 7920 && game.Cash == confirmed && game.TotalEarned == earned,
                    "failed to record the peak or paid before settlement");
                yield return CaptureFrame("clerk_saved.png", GameScreen.Playing);
                yield return Reload();
                game = GameStateManager.Instance;
                bank = Floor3Director.Instance;
                ClerkCheck(Recorded(bank) == 7920 && MeetingMinutes.HasClerk(game) && FactoryShare.HasCopy(game),
                    "notebook did not survive load");
                var boss = bank.Boss.CaptureState();
                boss.Active = false;
                boss.Defeated = true;
                bank.Boss.RestoreState(boss);
                if (bank.Arena) bank.Arena.RestoreAfterLoad();
                var desk = Bank(Floor3StationKind.SettlementMarket);
                bank.Elapsed = 36.25f;
                yield return Aim(desk, new Vector3(3, .05f, -20.65f), new Vector3(3, 1.1884f, -21.85f));
                int price = bank.SettlementPayout(true);
                ClerkCheck(bank.TokenRate < 1f && price > bank.SettlementPayout(false) &&
                    PlayerFPSController.Instance.CurrentPromptText.Contains("$" + price), "recorded offer missing");
                yield return CaptureFrame("clerk_market.png", GameScreen.Playing);
                yield return Press(desk);
                ClerkCheck(bank.Verdict == 2 && game.Cash == confirmed + price && game.TotalEarned == earned + price,
                    "market settled at the wrong rate");
                yield return Reload();
                game = GameStateManager.Instance;
                desk = Bank(Floor3StationKind.SettlementMarket);
                yield return Aim(desk, new Vector3(3, .05f, -20.65f), new Vector3(3, 1.1884f, -21.85f));
                ClerkCheck(PlayerFPSController.Instance.CurrentPromptText.Contains("+$" + price) &&
                    Bank(Floor3StationKind.SettlementFixed).GetPromptText() == desk.GetPromptText(), "receipt mismatch");
                yield return Press(desk);
                // After a fast reload the checkpoint banner can still be visible.
                float deadline = Time.realtimeSinceStartup + 10f;
                bool CopyVisible() => (GameUIManager.Instance?.VisibleBanner ?? "").Contains("на пузе");
                while (!CopyVisible() && Time.realtimeSinceStartup < deadline) yield return null;
                ClerkCheck(CopyVisible(), "receipt follow-up did not reach the HUD");
                yield return CaptureFrame("clerk_receipt.png", GameScreen.Playing);
                Floor3Director.Instance.Settle(1);
                ClerkCheck(Floor3Director.Instance.Verdict == 2 && game.Cash == confirmed + price &&
                    game.TotalEarned == earned + price, "paid twice after load");
                _report.entryChecks.Add($"F3: peak ×1.32, settled +${price} in a trough, survives reload");
                _report.saveLoadRoundtripVerified = true;
            }
            finally
            {
                InputSystem.QueueStateEvent(keyboard, new KeyboardState());
                InputSystem.settings.backgroundBehavior = background;
            }
#else
            throw new InvalidOperationException("Clerk audit requires the Input System");
#endif
        }
    }
}
