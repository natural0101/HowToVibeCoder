#if ENABLE_INPUT_SYSTEM
using System;
using System.Collections;
using HowToVibeCoder.Core;
using HowToVibeCoder.Entities;
using HowToVibeCoder.Floor2;
using HowToVibeCoder.Floor3;
using HowToVibeCoder.Floor4;
using HowToVibeCoder.Player;
using HowToVibeCoder.UI;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.UI;
using Ticket = HowToVibeCoder.Narrative.TicketSeventeen;
using Note = HowToVibeCoder.Narrative.FloorOneShiftNote;

namespace HowToVibeCoder.QA
{
    // Private QA: -reviewF1Entry -reviewHud 1|2|3|4 ru|en|zh.
    public sealed partial class StandaloneCampaignAudit
    {
        private IEnumerator ReviewHud(int floor, string language, Keyboard keyboard, Func<IInteractable, IEnumerator> press)
        {
            EntryCheck(language is LocalizationDB.LangRu or LocalizationDB.LangEn or LocalizationDB.LangZh, "HUD language");
            _report.auditModeNote = "HUD only. Staged saves and fixed sightlines; keyboard input for ticket, HR and settlements.";
            // Includes clean profile, opt-in and silence guards before altering state.
            yield return TravelForScore(floor);
            LocalizationDB.SetLanguage(language);
            yield return WaitSeconds(.84f);
            var game = GameStateManager.Instance;
            var player = PlayerFPSController.Instance;
            EntryCheck(game.CurrentFloor == floor && game.CurrentScreen == GameScreen.Playing, "HUD arrival");
            IEnumerator Tap(Key key)
            {
                InputSystem.QueueStateEvent(keyboard, new KeyboardState(key));
                yield return null;
                InputSystem.QueueStateEvent(keyboard, new KeyboardState());
                yield return null;
                yield return new WaitForEndOfFrame();
            }
            IEnumerator Shot(string name, Action check, GameScreen screen = GameScreen.Playing) =>
                CaptureFrame("hud_" + name + ".png", screen, language, checkFraming: check);
            void Cap(Transform label, string key)
            {
                var text = label.GetComponent<Text>();
                var rim = label.GetComponentInChildren<KeyRim>();
                EntryCheck(text.isActiveAndEnabled && text.text.Contains(">" + key + "</color>") &&
                    !text.text.Contains("[" + key + "]") && rim && rim.isActiveAndEnabled &&
                    rim.canvasRenderer.materialCount > 0, "missing key: " + label.name + " " + key);
            }
            void Credit(int amount, string rank = null, float rate = 0)
            {
                var text = ActivePage("CashGainPopup").GetComponent<Text>();
                string stamp = FormattableString.Invariant($" {rank} ×{rate:0.00}");
                EntryCheck(text.isActiveAndEnabled && text.color.a > 0 && (rank == null
                    ? text.text == "+$" + amount
                    : text.text.StartsWith("+$" + amount + " ") && text.text.Contains(stamp)), "receipt: " + text.text);
            }
            void Clear()
            {
                foreach (var label in ActivePage("Screen_Playing").GetComponentsInChildren<Text>())
                    EntryCheck(label.name != "CashGainPopup" && !label.text.Contains(LocalizationDB.T("СТИЛЬ ", "STYLE ", "风格 ")),
                        "stale credit: " + label.text);
            }
            if (floor == 1)
            {
                game.TotalCodersSoldToHr = 1;
                var copier = Require(Note.Station(false), "copier");
                var locker = Require(Note.Station(true), "drawer");
                IEnumerator Face(Component station, float offset)
                {
                    var aim = station.GetComponent<Collider>().bounds.center;
                    AimPlayerAt(player, new Vector3(aim.x, .08f, aim.z + offset), aim);
                    yield return WaitSeconds(.38f);
                }
                void AtStation()
                {
                    var primary = ActivePage("ObjNextStep").transform.Find("Primary").GetComponent<Text>();
                    var prompt = ActivePage("HudPromptText").GetComponent<Text>();
                    EntryCheck(primary.enabled && primary.text.Contains("$250") && prompt.enabled &&
                        !string.IsNullOrWhiteSpace(prompt.text) && !primary.text.Contains(prompt.text) &&
                        !primary.transform.parent.GetComponent<Text>().enabled, "duplicated or missing action");
                }
                AimPlayerAt(player, new Vector3(.3f, .08f, 7.19f), copier.transform.position);
                yield return WaitSeconds(.35f);
                yield return Tap(Key.N);
                yield return Shot("job", () => Cap(ActivePage("DispatchConfirm").transform.Find("Label"), "E"), GameScreen.Dispatch);
                yield return Tap(Key.E);
                EntryCheck(Ticket.Step(game) == Ticket.Leg.Sent, "not accepted");
                yield return Shot("route", () =>
                {
                    Cap(ActivePage("ObjTitle").transform, "N");
                    Cap(ActivePage("ObjNextStep").transform.Find("Primary"), "E");
                });
                yield return Face(copier, 1.56f);
                yield return press(copier);
                yield return Tap(Key.E);
                EntryCheck(Ticket.Step(game) == Ticket.Leg.Sheet, "no sheet");
                yield return Face(locker, -1.34f);
                yield return press(locker);
                var pin = Ticket.Sum(game) switch { 5 => "4172", 8 => "7142", 9 => "7214", _ => "" };
                EntryCheck(Ticket.Fits(pin, Ticket.Sum(game)), "pin");
                foreach (char c in pin) yield return Tap((Key)((int)Key.Digit1 + (c - '1')));
                yield return Tap(Key.Enter);
                EntryCheck(Ticket.Step(game) == Ticket.Leg.Unlocked, "locked");
                yield return Shot("drawer", AtStation);
                yield return WaitSeconds(.65f);
                yield return press(locker);
                yield return Face(copier, 1.56f);
                yield return press(copier);
                yield return Shot("insert", AtStation);
                yield return WaitSeconds(.65f);
                yield return press(copier);
                yield return Shot("printing", AtStation);
                yield return WaitSeconds(.85f);
                int start = game.Cash;
                yield return press(copier);
                EntryCheck(Ticket.Step(game) == Ticket.Leg.Paid && game.Cash == start + 250, "missing report");
                yield return Shot("report", () => Credit(250));
                yield return WaitSeconds(2.15f);
                var booth = VeronikaBoothController.Instance;
                AimPlayerAt(player, new Vector3(0, .05f, 12), booth.transform.position + Vector3.up * 1.65f);
                var coder = Require(VibeCoderManager.Instance.SpawnNextCoder(), "worker");
                coder.State = CoderAIState.Subdued;
                coder.IsShiny = false;
                coder.Interact(player.gameObject);
                game.RegisterFinish(DamageKind.Bullet, true);
                game.RegisterFinish(DamageKind.Bullet, true);
                int price = game.HrOffer(coder);
                string grade = game.StyleRank;
                float rate = game.StyleMultiplier;
                start = game.Cash;
                yield return WaitSeconds(.52f);
                yield return Shot("offer", Clear);
                yield return press(booth);
                EntryCheck(!game.CarriedCoder && game.Cash == start + price && game.TotalCodersSoldToHr == 2, "HR credit");
                yield return Shot("hr", () => Credit(price, grade, rate));
                _report.entryChecks.Add($"Ticket N/E, PIN, drawer, copier, +$250 and HR +${price} {grade}");
            }
            else if (floor < 4)
            {
                PrepareSettlement(floor, player);
                yield return WaitSeconds(.42f);
                yield return Shot("offer", Clear);
                var prompt = player.CurrentPromptText;
                int start = game.Cash, price = 0;
                string grade = game.StyleRank;
                float rate = game.StyleMultiplier;
                EntryCheck(prompt.Contains("$"), "no visible price");
                foreach (var c in prompt.Substring(prompt.IndexOf('$') + 1))
                {
                    if (c < '0' || c > '9') break;
                    price = price * 10 + c - '0';
                }
                // A rank change between the displayed offer and the input update
                // must not change either the actual payment or its multiplier.
                game.RegisterFinish(DamageKind.Bullet, true);
                game.RegisterFinish(DamageKind.SolderingIron, true);
                EntryCheck(price > 0 && rate != game.StyleMultiplier && grade != game.StyleRank, "no rate change");
                yield return Tap(Key.E);
                EntryCheck(game.Cash == start + price &&
                    (floor == 2 ? Floor2Director.Instance.Verdict == 1 : Floor3Director.Instance.Verdict == 2), "wrong settlement");
                yield return Shot("settled", () => Credit(price, grade, rate));
                yield return Tap(Key.E);
                EntryCheck(game.Cash == start + price, "duplicate settlement");
                _report.entryChecks.Add($"F{floor} paid ${price} at quoted {grade}, not {game.StyleRank}; no reissue");
            }
            else
            {
                yield return Shot("duty", CheckDutySign);
                var office = Floor4Director.Instance;
                game.Cash = int.MaxValue - 7;
                EntryCheck(office.CollectKey(0) && game.Cash == int.MaxValue && game.LastCashGainAmount == 7, "wallet cap");
                yield return null;
                yield return Shot("capped", () => Credit(7, game.StyleRank, game.StyleMultiplier));
                office.ReadAuditTerminal(0);
                EntryCheck(game.LastCashGainAmount == 0, "phantom payment");
                yield return null;
                yield return Shot("zero", Clear);
                _report.entryChecks.Add("Duty station visible, capped key +$7 and zero credit");
            }
            yield return WaitSeconds(2.05f);
            yield return Shot("clear", Clear);
            _report.entryChecks.Add($"F{floor} {language}: no persistent multiplier");
        }

        private static void PrepareSettlement(int floor, PlayerFPSController player)
        {
            if (floor == 2)
            {
                var second = Floor2Director.Instance;
                second.Briefed = second.InterviewVerified = true;
                second.EmployeeRecords = second.CompletedNodes = 7;
                second.FrogsDelivered = 3;
                var max = second.Boss.CaptureState();
                max.Active = false;
                max.Defeated = true;
                max.Health = 0;
                second.Boss.RestoreState(max);
                if (second.Arena) second.Arena.RestoreAfterLoad();
                AimPlayerAt(player, new(-.883f, .05f, -17.48f), new(-2, .8093f, -19.8f));
                return;
            }
            var third = Floor3Director.Instance;
            var boss = third.Boss.CaptureState();
            boss.Active = false;
            boss.Defeated = true;
            third.Boss.RestoreState(boss);
            if (third.Arena) third.Arena.RestoreAfterLoad();
            third.Elapsed = 21f;
            AimPlayerAt(player, new(3, .05f, -20.65f), new(3, 1.1884f, -21.85f));
        }

        private static void CheckDutySign()
        {
            Rect BoundsOf(RectTransform target, Camera camera = null)
            {
                var corners = new Vector3[4];
                target.GetWorldCorners(corners);
                Vector2 min = new(float.MaxValue, float.MaxValue), max = new(float.MinValue, float.MinValue);
                foreach (var vertex in corners)
                {
                    var point = camera ? camera.WorldToScreenPoint(vertex) : vertex;
                    EntryCheck(!camera || point.z > .1f, "sign behind camera");
                    min = Vector2.Min(min, point);
                    max = Vector2.Max(max, point);
                }
                return Rect.MinMaxRect(min.x, min.y, max.x, max.y);
            }
            var route = (RectTransform)ActivePage("DispatchRoute").transform;
            var sign = Require(GameObject.Find("Duty desk lettering/Wayfinder"), "duty desk").GetComponent<TMPro.TextMeshPro>();
            Rect text = BoundsOf(sign.rectTransform, PlayerFPSController.Instance.PlayerCamera);
            var screen = new Rect(0, 0, Screen.width, Screen.height);
            EntryCheck(text.height > 8 && screen.Overlaps(text) && screen.Overlaps(BoundsOf(route)) &&
                !text.Overlaps(BoundsOf(route)) && !text.Overlaps(BoundsOf((RectTransform)route.Find("Arrow"))),
                "duty sign obscured or offscreen");
        }
    }
}
#endif
