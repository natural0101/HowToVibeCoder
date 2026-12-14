#if ENABLE_INPUT_SYSTEM
using System;
using System.Collections;
using HowToVibeCoder.Core;
using HowToVibeCoder.Entities;
using HowToVibeCoder.Player;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

namespace HowToVibeCoder.QA
{
    public sealed partial class StandaloneCampaignAudit
    {
        // Continue the early-deposit route with the player's actual grant. Fixed camera
        // marks make captures comparable; the station, AI, mouse hits, pickup and G are live.
        private IEnumerator AuditOfficeLesson(Keyboard keyboard, Func<IInteractable, IEnumerator> pressE)
        {
            EntryCheck(GameProfile.IsCampaignAudit && _onlyEntry, "refusing to alter a normal profile");
            var game = GameStateManager.Instance;
            var player = PlayerFPSController.Instance;
            EntryCheck(game.TryBuyWeapon(0) && game.WestUnlocked && game.Cash == 136, "cannot use the HR grant");
            WeaponSystem.Instance.Equip(WeaponType.CaptureNet);
            var station = Require(GameObject.Find("MacBook_WiFi_BaitDesk"), "Beacon").GetComponent<InteractableStation>();
            var desk = Require(GameObject.Find("GalleyDesk_0"), "First seat").GetComponent<InteractableStation>();
            var office = Require(station.transform.parent.Find("OfficeProps_347"), "Office rows");
            int rows = 0;
            foreach (Transform row in office)
            {
                if (!row.name.EndsWith("_DualMonitorDesk", StringComparison.Ordinal)) continue;
                var form = Require(row.Find("f1_ergo_chair/Desk form"), "Seated mannequin " + row.name);
                EntryCheck(form.GetComponent<LODGroup>().lodCount == 2 && !form.GetComponentInChildren<VibeCoderNPC>() &&
                    !form.GetComponentInChildren<Collider>(), "background desk participates in gameplay");
                rows++;
            }
            EntryCheck(rows == 112 && !desk.IsOccupied && game.SeatedCodersCount == 0 &&
                VibeCoderManager.Instance.ActiveCoders.Count == 0, "office was not empty at shift start");

            IEnumerator View(string name, Vector3 feet, Vector3 target)
            {
                feet.y = .05f;
                AimPlayerAt(player, feet, target);
                yield return WaitSeconds(.28f);
                yield return CaptureFrame("f1_" + name + ".png", GameScreen.Playing);
            }

            var dock = station.transform.position;
            var top = dock + Vector3.up * 1.03f;
            var example = Require(office.Find("Prop_11_DualMonitorDesk"), "West PC");
            yield return View("office_row", new Vector3(-12.2f, 0, 9.1f), new Vector3(-18.02f, .95f, 10.5f));
            yield return View("office_hands", example.TransformPoint(new Vector3(1.02f, 0, -.54f)),
                example.TransformPoint(new Vector3(0, .85f, -.5f)));
            yield return View("dock_profile", new Vector3(-11.3f, 0, 5.78f), dock + Vector3.up * .75f);
            yield return View("dock_detail", dock + new Vector3(.48f, 0, -.19f), top);
            var body = station.GetComponent<BoxCollider>();
            var shape = Require(station.GetComponent<MeshRenderer>(), "Dock renderer").bounds.size;
            EntryCheck(shape.x < .35f && shape.z < .35f && shape.y > 1.1f && shape.y < 1.15f &&
                body.bounds.size.x < .35f && body.bounds.size.z < .35f &&
                !station.GetComponentInChildren<LineRenderer>(), "old desk collision or ring remains");
            yield return View("dock_use", dock + new Vector3(1.81f, 0, -.31f), top);
            yield return pressE(station);
            EntryCheck(game.FreeWifiBaitActive && game.BaitStock == 2 && game.TeachingDeskCatch, "no beacon signal");
            yield return CaptureFrame("f1_dock_active.png", GameScreen.Playing);
            _report.entryChecks.Add(rows + " seated forms, vacant hire station and small Wi-Fi dock");

            AimPlayerAt(player, new Vector3(-4.14f, .05f, 6.83f), top);
            float start = Time.time;
            var coders = VibeCoderManager.Instance.ActiveCoders;
            while (coders.Count == 0 && Time.time - start < 4f) yield return null;
            EntryCheck(coders.Count == 1, "expected one west arrival");
            var hire = coders[0];
            float moved = 0f, slowest = float.MaxValue;
            while (Time.time - start < 4.2f)
            {
                Vector3 before = hire.transform.position;
                yield return null;
                float step = Vector3.Distance(hire.transform.position, before);
                moved += step;
                if (step > .0001f && Time.deltaTime > 0 && Vector3.Distance(hire.transform.position, dock) < 2.2f)
                    slowest = Mathf.Min(slowest, step / Time.deltaTime);
            }
            EntryCheck(hire.State == CoderAIState.LuredAtBait && moved > 2f && slowest < 1.5f &&
                Vector3.Distance(hire.transform.position, dock) < 1.85f, "hire did not brake at the beacon");
            var seat = Require(desk.transform.Find(InteractableStation.WorkSeat), "Seat anchor");
            var seatStart = seat.position;
            var feet = hire.transform.position + Vector3.back * 1.65f;
            feet.y = .05f;
            yield return View("first_hire", feet, hire.transform.position + Vector3.up);
            var mouse = Mouse.current ?? InputSystem.AddDevice<Mouse>();
            for (int swing = 0; swing < 3; swing++)
            {
                float ego = hire.Ego;
                AimPlayerAt(player, feet, hire.transform.position + Vector3.up * 1.04f);
                yield return null;
                InputSystem.QueueStateEvent(mouse, new MouseState().WithButton(MouseButton.Left));
                yield return null;
                InputSystem.QueueStateEvent(mouse, new MouseState());
                float until = Time.time + .66f;
                while (Time.time < until && hire.State != CoderAIState.Subdued) yield return null;
                EntryCheck(hire.Ego < ego, "first hire missed swing " + (swing + 1));
            }
            EntryCheck(hire.State == CoderAIState.Subdued && player.Health == player.MaxHealth, "failed teaching catch");
            EntryCheck(seat.parent == desk.transform && Vector3.Distance(seat.position, seatStart) < .001f &&
                desk.transform.Find("f1_keyboard_75") && desk.transform.Find("f1_monitor_27_vert") &&
                desk.transform.Find("f1_monitor_38"), "teaching net swept away the workstation");
            yield return WaitSeconds(.45f);
            yield return CaptureFrame("f1_crouch.png", GameScreen.Playing);
            yield return pressE(hire);
            EntryCheck(game.CarriedCoder == hire && hire.State == CoderAIState.Carried, "pickup failed");
            yield return WatchHandoff(hire, "pickup");
            yield return View("walking_hire", new Vector3(-12.2f, 0f, 7f), new Vector3(-14.5f, 1.66f, 5.5f));
            int species = hire.SpeciesIndex;
            int beforeLoad = game.Cash;
            int scene = game.gameObject.scene.handle;
            EntryCheck(GameSaveSystem.SaveNow() && GameSaveSystem.LoadNow(), "cannot save a carried hire");
            yield return WaitForEntryScene(scene);
            game = GameStateManager.Instance;
            player = PlayerFPSController.Instance;
            desk = Require(GameObject.Find("GalleyDesk_0"), "Restored seat").GetComponent<InteractableStation>();
            hire = Require(game.CarriedCoder as VibeCoderNPC, "Restored hire");
            yield return new WaitForEndOfFrame();
            EntryCheck(hire.State == CoderAIState.Carried && hire.SpeciesIndex == species &&
                hire.VisualRoot.localScale == Vector3.one && game.Cash == beforeLoad &&
                !desk.IsOccupied && game.SeatedCodersCount == 0 &&
                Vector3.Distance(hire.VisualRoot.position + hire.VisualRoot.up, player.PlayerCamera.transform.position) < 1f,
                "load lost the shoulder pose or paid in advance");
            _report.entryChecks.Add("Continue while carrying preserved the unpaid hire at full scale");
            yield return View("seat_offer", desk.transform.TransformPoint(new Vector3(1.35f, 0, -1.25f)),
                desk.transform.position + Vector3.up * .76f);
            int cash = game.Cash;
            yield return pressE(desk);
            EntryCheck(!game.CarriedCoder && desk.IsOccupied && game.SeatedCodersCount == 1 &&
                hire.State == CoderAIState.SeatedAtDesk && game.Cash == cash + InteractableStation.SeatingBonus,
                "hire was lost or paid twice");
            yield return WatchHandoff(hire, "placement");
            _report.entryChecks.Add("braking, three real net swings, full-scale pickup and single paid seat");

            AimPlayerAt(player, new Vector3(-5f, .05f, 7.1f), new Vector3(-7f, 0, 7.1f));
            yield return null;
            InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.G));
            yield return null;
            InputSystem.QueueStateEvent(keyboard, new KeyboardState());
            yield return null;
            EntryCheck(game.ActiveBaitOrigin == WifiBaitOrigin.Portable && game.BaitStock == 1, "G did not place bait");
            var placed = game.ActiveBaitPosition;
            yield return View("pocket_wifi", placed + new Vector3(.88f, 0, -.14f), placed + Vector3.up * .07f);
            int previous = game.gameObject.scene.handle;
            EntryCheck(GameSaveSystem.SaveNow() && GameSaveSystem.LoadNow(), "cannot save placement");
            yield return WaitForEntryScene(previous);
            game = GameStateManager.Instance;
            var radio = Require(GameObject.Find("DeployedWifiBaitProp"), "Restored pocket beacon");
            var model = Require(radio.GetComponentInChildren<MeshRenderer>(), "Radio mesh");
            EntryCheck(model.bounds.size.magnitude < .36f && Vector3.Distance(radio.transform.position, placed) < .02f &&
                game.ActiveBaitOrigin == WifiBaitOrigin.Portable && game.BaitStock == 1 &&
                game.SeatedCodersCount == 1 && !game.CarriedCoder &&
                GameObject.Find("GalleyDesk_0").GetComponent<InteractableStation>().IsOccupied,
                "load lost the seat or deployed a laptop");
            _report.entryChecks.Add("portable beacon and occupied workstation survived Continue");
        }

        private IEnumerator WatchHandoff(VibeCoderNPC hire, string step)
        {
            float start = Time.time;
            bool mid = false;
            var body = hire.VisualRoot;
            var previous = body.position + body.up;
            while (Time.time - start < .72f)
            {
                yield return new WaitForEndOfFrame();
                var current = body.position + body.up;
                EntryCheck((body.localScale - Vector3.one).sqrMagnitude < .0001f &&
                    Vector3.Distance(current, previous) <= .08f + Time.deltaTime * 15f,
                    step + ": body jumped or shrank");
                previous = current;
                if (!mid && Time.time - start > .18f)
                {
                    mid = true;
                    yield return CaptureFrame("f1_" + step + "_mid.png", GameScreen.Playing);
                    previous = body.position + body.up;
                }
            }
            EntryCheck(mid, step + ": no transition frame");
            yield return CaptureFrame("f1_" + step + "_end.png", GameScreen.Playing);
        }
    }
}
#endif
