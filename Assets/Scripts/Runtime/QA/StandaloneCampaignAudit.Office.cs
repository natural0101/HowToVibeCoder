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
            int purchase = game.gameObject.scene.handle;
            EntryCheck(GameSaveSystem.SaveNow(), "cannot save the net purchase");
            yield return AuditPocketStart(keyboard);
            yield return AuditLandingApproach(keyboard, player);
            yield return AuditCrowdedDock(player);
            yield return AuditInterruptedPickup(keyboard, player);
            EntryCheck(GameSaveSystem.LoadNow(), "cannot return to the net purchase");
            yield return WaitForEntryScene(purchase);
            game = GameStateManager.Instance;
            player = PlayerFPSController.Instance;
            EntryCheck(game.Cash == 136 && !game.FreeWifiBaitActive && game.HasWeapon(WeaponType.CaptureNet),
                "G changed the purchase checkpoint");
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
            bool vacancy = Array.IndexOf(Environment.GetCommandLineArgs(), "-reviewVacancy") >= 0;
            if (vacancy)
                EntryCheck((UI.GameUIManager.Instance.VisibleBanner ?? "").Contains("Вакансия"),
                    "no vacancy announcement: " + UI.GameUIManager.Instance.VisibleBanner);
            yield return CaptureFrame("f1_dock_active.png", GameScreen.Playing);
            _report.entryChecks.Add(rows + " seated forms, vacant hire station and small Wi-Fi dock");

            EntryCheck(VibeCoderManager.Instance.ActiveCoders.Count == 0, "arrival without stepping back");
            float retreat = Time.time;
            InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.S));
            while (VibeCoderManager.Instance.ActiveCoders.Count == 0 && Time.time - retreat < 3f) yield return null;
            InputSystem.QueueStateEvent(keyboard, new KeyboardState());
            yield return null;
            EntryCheck(Vector3.Distance(player.transform.position, dock) < 4.5f &&
                VibeCoderManager.Instance.ActiveCoders.Count == 1, "retreat blocked before the first arrival");
            float start = Time.time;
            var coders = VibeCoderManager.Instance.ActiveCoders;
            var hire = coders[0];
            var joints = hire.VisualRoot.GetComponentsInChildren<Transform>(true);
            Transform Joint(string name) => Require(Array.Find(joints, t => t.name == name), name);
            var left = Joint("foot_l");
            var right = Joint("foot_r");
            float moved = 0f, slowest = float.MaxValue, floating = 0f;
            while (Time.time - start < 4.2f)
            {
                Vector3 before = hire.transform.position;
                yield return null;
                float step = Vector3.Distance(hire.transform.position, before);
                moved += step;
                // The old sprint held both ankles high for most of each stride.
                if (Mathf.Min(left.position.y, right.position.y) > hire.transform.position.y + .24f)
                    floating += Time.deltaTime;
                if (step > .0001f && Time.deltaTime > 0 && Vector3.Distance(hire.transform.position, dock) < 2.2f)
                    slowest = Mathf.Min(slowest, step / Time.deltaTime);
            }
            EntryCheck(floating < .15f, "first hire floated above the aisle");
            EntryCheck(hire.State == CoderAIState.LuredAtBait && moved > 2f && slowest < .8f &&
                Vector3.Distance(hire.transform.position, dock) < 1.85f, "hire did not brake at the beacon");
            var seat = Require(desk.transform.Find(InteractableStation.WorkSeat), "Seat anchor");
            var seatStart = seat.position;
            var feet = hire.transform.position + Vector3.back * 1.65f;
            feet.y = .05f;
            yield return View("first_hire", feet, hire.transform.position + Vector3.up);
            yield return NetFirstHire(player, hire, feet);
            EntryCheck(seat.parent == desk.transform && Vector3.Distance(seat.position, seatStart) < .001f &&
                desk.transform.Find("f1_keyboard_75") && desk.transform.Find("f1_monitor_27_vert") &&
                desk.transform.Find("f1_monitor_38"), "teaching net swept away the workstation");
            yield return WaitSeconds(.45f);
            yield return CaptureFrame("f1_crouch.png", GameScreen.Playing);
            yield return pressE(hire);
            EntryCheck(game.CarriedCoder == hire && hire.State == CoderAIState.Carried, "pickup failed");
            yield return WatchHandoff(hire, "pickup");
            yield return View("walking_hire", new Vector3(-12.2f, 0f, 7f), new Vector3(-14.5f, 1.66f, 5.5f));
            bool shiny = hire.IsShiny;
            CheckCarryMarkers(hire, false);
            int species = hire.SpeciesIndex, rig = hire.OfficeRig;
            int beforeLoad = game.Cash;
            int scene = game.gameObject.scene.handle;
            EntryCheck(GameSaveSystem.SaveNow(), "cannot save a carried hire");
            yield return WatchRelease(keyboard, player, hire);
            EntryCheck(GameSaveSystem.LoadNow(), "cannot restore the shoulder checkpoint");
            yield return WaitForEntryScene(scene);
            game = GameStateManager.Instance;
            player = PlayerFPSController.Instance;
            desk = Require(GameObject.Find("GalleyDesk_0"), "Restored seat").GetComponent<InteractableStation>();
            hire = Require(game.CarriedCoder as VibeCoderNPC, "Restored hire");
            yield return new WaitForEndOfFrame();
            EntryCheck(hire.State == CoderAIState.Carried && hire.SpeciesIndex == species && rig > 0 && hire.OfficeRig == rig &&
                hire.IsShiny == shiny && hire.VisualRoot.localScale == Vector3.one && game.Cash == beforeLoad &&
                !desk.IsOccupied && game.SeatedCodersCount == 0 &&
                Vector3.Distance(hire.VisualRoot.position + hire.VisualRoot.up, player.PlayerCamera.transform.position) < 1f,
                "load lost the shoulder pose or paid in advance");
            CheckCarryMarkers(hire, false);
            _report.entryChecks.Add("Continue while carrying preserved the unpaid hire at full scale");
            // The western partition used to put the launch origin beyond the door.
            var wall = new Vector3(-10.24f, .05f, 8.5f);
            AimPlayerAt(player, wall, wall + Vector3.right * 5f + Vector3.up * 1.2f);
            yield return WaitSeconds(.28f);
            InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.F));
            yield return null;
            InputSystem.QueueStateEvent(keyboard, new KeyboardState());
            yield return WaitSeconds(.18f);
            EntryCheck(game.CarriedCoder == hire && !hire.IsThrown && hire.State == CoderAIState.Carried,
                "F lost the hire through the partition");
            yield return CaptureFrame("f1_blocked.png", GameScreen.Playing);

            // Save at release, let the pass finish, and compare the actual touchdown
            // with the restored hire before picking them back up using the player ray.
            scene = game.gameObject.scene.handle;
            yield return WatchRelease(keyboard, player, hire, shortPass: true);
            var landed = hire.transform.position;
            EntryCheck(GameSaveSystem.LoadNow(), "cannot restore the short pass");
            yield return WaitForEntryScene(scene);
            game = GameStateManager.Instance;
            player = PlayerFPSController.Instance;
            desk = Require(GameObject.Find("GalleyDesk_0"), "Unpaid seat").GetComponent<InteractableStation>();
            var restored = VibeCoderManager.Instance.ActiveCoders;
            EntryCheck(restored.Count == 1 && !game.CarriedCoder && game.Cash == beforeLoad &&
                Vector3.Distance(restored[0].transform.position, landed) < .04f &&
                restored[0].OfficeRig == rig && restored[0].CanInteract(), "Continue lost the landing or duplicated the hire");
            hire = restored[0];
            AimPlayerAt(player, player.transform.position, landed + Vector3.up * .94f);
            yield return WaitSeconds(.4f);
            yield return CaptureFrame("f1_recover.png", GameScreen.Playing);
            yield return pressE(hire);
            yield return WaitSeconds(.55f);
            EntryCheck(game.CarriedCoder == hire && game.Cash == beforeLoad, "failed to recover the hire");
            _report.entryChecks.Add("closed partition, short pass, mid-flight Continue and second pickup");

            AimPlayerAt(player, new Vector3(-10.8f, .05f, 6.17f), desk.transform.position + Vector3.up * .83f);
            yield return WaitSeconds(.2f);
            EntryCheck(!ReferenceEquals(player.CurrentInteractable, desk), "offered a seat across the aisle");
            var approach = player.transform.position;
            float walk = Time.time;
            InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.W));
            while (!ReferenceEquals(player.CurrentInteractable, desk) && Time.time - walk < 2f)
                yield return null;
            InputSystem.QueueStateEvent(keyboard, new KeyboardState());
            yield return null;
            EntryCheck(Vector3.Distance(approach, player.transform.position) > 1f &&
                Vector3.Distance(desk.SeatPosition, player.transform.position) < 2.25f,
                "could not carry the hire to the chair");
            yield return CaptureFrame("f1_seat_offer.png", GameScreen.Playing);
            int cash = game.Cash;
            yield return pressE(desk);
            EntryCheck(!game.CarriedCoder && desk.IsOccupied && game.SeatedCodersCount == 1 &&
                hire.State == CoderAIState.SeatedAtDesk && game.Cash == cash + InteractableStation.SeatingBonus,
                "hire was lost or paid twice");
            yield return WatchHandoff(hire, "placement");
            joints = hire.VisualRoot.GetComponentsInChildren<Transform>(true);
            var keys = desk.transform.Find("f1_keyboard_75").position;
            EntryCheck(Vector3.Distance(Joint("index_04_leaf_l").position, keys) < .20f &&
                Vector3.Distance(Joint("index_04_leaf_r").position, keys) < .40f &&
                Joint("foot_l").position.y < .21f && Joint("foot_r").position.y < .21f,
                "seated hire lost the keyboard or the floor");
            _report.entryChecks.Add("braking, three real net swings, full-scale pickup and single paid seat");

            if (vacancy)
            {
                bool Answered() => (UI.GameUIManager.Instance.VisibleBanner ?? "").Contains("не влезло");
                float deadline = Time.unscaledTime + 5.5f;
                while (!Answered() && Time.unscaledTime < deadline) yield return null;
                EntryCheck(Answered() && game.SeatedCodersCount == 1 && desk.IsOccupied,
                    "no reply after first paid desk: " + UI.GameUIManager.Instance.VisibleBanner);
                yield return CaptureFrame("f1_vacancy.png", GameScreen.Playing);
                _report.entryChecks.Add("Wi-Fi job ad, interrupted carry, paid desk and applicant's reply");
            }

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
            var seated = Array.Find(FindObjectsByType<VibeCoderNPC>(FindObjectsSortMode.None),
                c => c.State == CoderAIState.SeatedAtDesk);
            EntryCheck(seated && seated.IsShiny == shiny && seated.OfficeRig == rig && seated.SpeciesIndex == species, "Continue changed the seated employee");
            var radio = Require(GameObject.Find("DeployedWifiBaitProp"), "Restored pocket beacon");
            var model = Require(radio.GetComponentInChildren<MeshRenderer>(), "Radio mesh");
            EntryCheck(model.bounds.size.magnitude < .36f && Vector3.Distance(radio.transform.position, placed) < .02f &&
                game.ActiveBaitOrigin == WifiBaitOrigin.Portable && game.BaitStock == 1 &&
                game.SeatedCodersCount == 1 && !game.CarriedCoder &&
                GameObject.Find("GalleyDesk_0").GetComponent<InteractableStation>().IsOccupied,
                "load lost the seat or deployed a laptop");
            _report.entryChecks.Add("portable beacon and occupied workstation survived Continue");
        }

        // A pocket beacon at the top exit is close to the west door in a
        // straight line, but the coffee wall separates the two. A hire already
        // walking in the west aisle still has to get through after Continue.
        private IEnumerator AuditLandingApproach(Keyboard keyboard, PlayerFPSController player)
        {
            var game = GameStateManager.Instance;
            var manager = VibeCoderManager.Instance;
            game.RestoreWifiBait(false, 0f, default, WifiBaitOrigin.Unknown, 0f);
            manager.RestorePopulation(null, default);
            var bait = new Vector3(-3.40f, 0f, 1.54f);
            game.BaitStock = 1;
            AimPlayerAt(player, new Vector3(-2f, .05f, 1.54f), bait + Vector3.up);
            yield return WaitSeconds(.22f);
            InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.G));
            yield return null;
            InputSystem.QueueStateEvent(keyboard, new KeyboardState());
            yield return WaitSeconds(.25f);
            var radio = Require(GameObject.Find("DeployedWifiBaitProp"), "landing beacon");
            EntryCheck(game.BaitStock == 0 && game.TeachingFirstCatch && manager.ActiveCoders.Count == 0 &&
                Vector3.Distance(radio.transform.position, bait) < .05f, "landing beacon was not placed");
            AimPlayerAt(player, new Vector3(.8f, .05f, 1.45f), new Vector3(-2.45f, .9f, 2.95f));
            yield return WaitSeconds(.25f);
            EntryCheck(manager.ActiveCoders.Count == 1, "landing arrival missing");
            bool lobby = manager.ActiveCoders[0].transform.position.z > 13f;
            manager.RestorePopulation(new[] {
                new VibeCoderManager.SavedCoder {
                    Position = new Vector3(-12.72f, .01f, 3.71f), Rotation = Quaternion.Euler(0, 56f, 0),
                    Health = 100, Ego = 100, State = CoderAIState.LuredAtBait
                }
            }, default);
            Physics.SyncTransforms();
            var hire = manager.ActiveCoders[0];
            var joints = hire.VisualRoot.GetComponentsInChildren<Transform>();
            var left = Require(Array.Find(joints, j => j.name == "foot_l"), "left ankle");
            var right = Require(Array.Find(joints, j => j.name == "foot_r"), "right ankle");
            float start = Time.time, turn = 0f, highest = 0f;
            bool crossed = false;
            while (Time.time - start < 9f && Vector3.Distance(hire.transform.position, bait) > 1.76f)
            {
                var before = hire.transform.rotation;
                yield return new WaitForEndOfFrame();
                turn += Quaternion.Angle(before, hire.transform.rotation);
                var pos = hire.transform.position;
                highest = Mathf.Max(highest, Mathf.Min(left.position.y, right.position.y) - pos.y);
                if (Mathf.Abs(pos.x + 9.6f) < .24f && pos.z > 5.6f && pos.z < 6.75f) crossed = true;
            }
            Debug.Log($"[Office] landing: lobby={lobby} crossed={crossed} turn={turn:F0} time={Time.time - start:F2} ankle={highest:F3}");
            EntryCheck(highest < .27f, "office jog: both feet lost contact for a long stride");
            EntryCheck(crossed && turn < 360f && Vector3.Distance(hire.transform.position, bait) <= 1.76f,
                "west hire missed the landing or spun at the coffee wall");
            EntryCheck(lobby, "first hire took the long way around the coffee wall");
            yield return WaitSeconds(.35f);
            yield return CaptureFrame("f1_landing_hire.png", GameScreen.Playing);
            _report.entryChecks.Add("landing: lobby first, west hire through the door and around the coffee wall");
        }

        // Replay two obstructed approaches without waiting through six spawn timers.
        private IEnumerator AuditCrowdedDock(PlayerFPSController player)
        {
            var dock = Require(GameObject.Find("MacBook_WiFi_BaitDesk"), "Beacon").transform.position;
            GameStateManager.Instance.RestoreWifiBait(true, 20f, dock, WifiBaitOrigin.Desk, 0f);
            AimPlayerAt(player, new Vector3(-8.93f, .05f, 6.56f), dock + Vector3.up * 1.03f);
            var manager = VibeCoderManager.Instance;
            VibeCoderManager.SavedCoder At(int species, float x, float z, float yaw) =>
                new VibeCoderManager.SavedCoder {
                    SpeciesIndex = species, State = CoderAIState.LuredAtBait, Health = 100, Ego = 100,
                    Position = new Vector3(x, .01f, z), Rotation = Quaternion.Euler(0, yaw, 0),
                    Shiny = species == 0
                };
            // The bug chose its landing before the hire got there. Recreate
            // that one frame deterministically, without waiting for a random hop.
            manager.RestorePopulation(new[] { At(1, -6.5f, 12.94f, 274) }, default);
            var incoming = manager.ActiveCoders[0];
            var landing = incoming.transform.position + new Vector3(-.10f, 0f, -.21f);
            BugFrogManager.Instance.RestoreState(new BugFrogManager.Snapshot {
                Issued = 1, SpawnDelay = 5.5f,
                Alive = new[] { new BugFrogManager.SavedFrog { Tier = BugFrogTier.Hopper1Dollar, Landing = landing } }
            }, 0);
            var bug = Require(UnityEngine.Object.FindFirstObjectByType<BugFrogNPC>(), "landing frog");
            EntryCheck(Vector3.Distance(bug.transform.position, landing) < .02f, "shop: wrong frog");
            bug.enabled = false; // Hold the real collider here for the entire crossing.
            Physics.SyncTransforms();
            float elapsed = 0f, turn = 0f;
            try
            {
                float distance = Vector3.Distance(incoming.transform.position, bug.transform.position);
                while (incoming.transform.position.x > -10.1f && elapsed < 5f)
                {
                    var before = incoming.transform.rotation;
                    yield return new WaitForEndOfFrame();
                    turn += Quaternion.Angle(before, incoming.transform.rotation);
                    elapsed += Time.deltaTime;
                    float next = Vector3.Distance(incoming.transform.position, bug.transform.position);
                    EntryCheck(next + .001f >= Mathf.Min(distance, .63f), "shop: hire stepped into a frog");
                    distance = next;
                }
            }
            finally
            {
                bug.enabled = true;
            }
            Debug.Log($"[Office] shop: turn={turn:F0} time={elapsed:F2}");
            EntryCheck(incoming.transform.position.x <= -10.1f && turn < 360f, "shop: hire stuck or spinning");
            _report.entryChecks.Add("shop: separated from a landing frog and reached the west aisle");

            manager.RestorePopulation(new[] {
                At(0, -12.64f, 5.98f, 8), At(1, -11.66f, 9.27f, 205),
                At(2, -11.71f, 6.10f, 337), At(3, -12.53f, 9.43f, 176),
                At(4, -10.75f, 11.45f, 204), At(5, -13.01f, 3.66f, 35)
            }, new VibeCoderManager.ArrivalState { Recorded = true, WaveStarted = true, Remaining = 6f });
            Physics.SyncTransforms();
            var group = manager.ActiveCoders;
            float northTurn = 0f, southTurn = 0f, separation = float.MaxValue;
            float start = Time.time;
            while (Time.time - start < 4.5f)
            {
                var north = group[4].transform.rotation;
                var south = group[5].transform.rotation;
                yield return new WaitForEndOfFrame();
                northTurn += Quaternion.Angle(north, group[4].transform.rotation);
                southTurn += Quaternion.Angle(south, group[5].transform.rotation);
                for (int i = 4; i < 6; i++)
                    for (int j = 0; j < i; j++)
                        separation = Mathf.Min(separation,
                            Vector3.Distance(group[i].transform.position, group[j].transform.position));
            }
            Debug.Log($"[Office] crowded beacon: turns {northTurn:F0}/{southTurn:F0}, clearance {separation:F3} m");
            EntryCheck(separation > .81f && northTurn < 260f && southTurn < 260f, "crowded beacon: clipping or spinning");
            for (int i = 4; i < 6; i++)
                EntryCheck(group[i].State == CoderAIState.LuredAtBait &&
                    Vector3.Distance(group[i].transform.position, dock) <= 1.76f,
                    "crowded beacon: arrival missed");
            for (int i = 0; i < 4; i++)
            {
                var animation = group[i].VisualRoot.GetComponentInChildren<Animation>();
                EntryCheck(animation && animation.IsPlaying("idle_loop_fit") &&
                    Mathf.Approximately(animation["idle_loop_fit"].speed, 1f), "restored hire stuck gesturing");
            }
            yield return CaptureFrame("f1_crowded_dock.png", GameScreen.Playing);
            _report.entryChecks.Add("crowded beacon: two clear approaches past four waiting hires without spinning");
        }

        // Interrupt the lift on the next input frame, before the knees have
        // unfolded. The logical root already belongs to the player: sample the
        // visible feet and torso instead, including the first released frame.
        private IEnumerator AuditInterruptedPickup(Keyboard keyboard, PlayerFPSController player)
        {
            var start = new Vector3(-10.8f, .05f, 6.17f);
            var position = new Vector3(start.x, .01f, start.z + 2.35f);
            AimPlayerAt(player, start, position + Vector3.up * .71f);
            var manager = VibeCoderManager.Instance;
            manager.RestorePopulation(new[] {
                new VibeCoderManager.SavedCoder {
                    Position = position, Rotation = Quaternion.Euler(0, 170f, 0),
                    Health = 60f, State = CoderAIState.Subdued
                }
            }, default);
            yield return WaitSeconds(.55f);
            var hire = manager.ActiveCoders[0];
            var body = hire.VisualRoot;
            var joints = body.GetComponentsInChildren<Transform>();
            var left = Require(Array.Find(joints, j => j.name == "foot_l"), "left ankle");
            var right = Require(Array.Find(joints, j => j.name == "foot_r"), "right ankle");
            EntryCheck(ReferenceEquals(player.CurrentInteractable, hire), "interrupted pickup: no prompt");
            yield return new WaitForEndOfFrame();
            InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.E));
            yield return new WaitForEndOfFrame();
            EntryCheck(GameStateManager.Instance.CarriedCoder == hire, "interrupted pickup: E failed");
            Vector3 a = left.position, b = right.position;
            float z = (body.position + body.up * .94f).z;
            InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.F));
            yield return new WaitForEndOfFrame();
            InputSystem.QueueStateEvent(keyboard, new KeyboardState());
            EntryCheck(hire.IsThrown && !GameStateManager.Instance.CarriedCoder, "interrupted pickup: F failed");
            float elapsed = 0f;
            do
            {
                float move = Mathf.Max(Vector3.Distance(left.position, a), Vector3.Distance(right.position, b));
                float next = (body.position + body.up * .94f).z;
                EntryCheck(move < .05f + Time.deltaTime * 12f && next >= z - .01f,
                    "interrupted pickup: foot snapped or hire recoiled");
                a = left.position;
                b = right.position;
                z = next;
                elapsed += Time.deltaTime;
                yield return new WaitForEndOfFrame();
            } while (hire.IsThrown && elapsed < 2f);
            EntryCheck(!hire.IsThrown && hire.CanInteract() && hire.transform.position.z > position.z,
                "interrupted pickup: no grounded recovery");
            _report.entryChecks.Add("early F: continuous feet and forward travel immediately after E");
        }

        // Use the starting pocket item before ever interacting with the dock.
        // The previous lesson only applied to the dock: the first junior would
        // flee at 4.2 m, outside the 3.35 m reach of an unmodified net.
        private IEnumerator AuditPocketStart(Keyboard keyboard)
        {
            var game = GameStateManager.Instance;
            var player = PlayerFPSController.Instance;
            var feet = new Vector3(-5f, .05f, 7.1f);
            AimPlayerAt(player, feet, feet + Vector3.left * 1.4f + Vector3.up);
            yield return WaitSeconds(.28f);
            int stock = game.BaitStock;
            InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.G));
            yield return null;
            InputSystem.QueueStateEvent(keyboard, new KeyboardState());
            yield return WaitSeconds(.22f);
            var coders = VibeCoderManager.Instance.ActiveCoders;
            var bait = game.ActiveBaitPosition;
            EntryCheck(stock > 0 && game.BaitStock == stock - 1 && game.TeachingFirstCatch && !game.TeachingDeskCatch &&
                game.ActiveBaitOrigin == WifiBaitOrigin.Portable && coders.Count == 0, "G skipped the first lesson");
            float start = Time.time;
            InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.S));
            while (coders.Count == 0 && Time.time - start < 2f) yield return null;
            InputSystem.QueueStateEvent(keyboard, new KeyboardState());
            yield return null;
            EntryCheck(coders.Count == 1 && Vector3.Distance(player.transform.position, bait) < 4.6f,
                "G required a retreat past the aisle");
            var hire = coders[0];
            while (Vector3.Distance(hire.transform.position, bait) > 1.8f && Time.time - start < 6.5f)
                yield return null;
            EntryCheck(Vector3.Distance(hire.transform.position, bait) < 1.85f, "first hire missed pocket Wi-Fi");
            yield return CaptureFrame("f1_pocket_arrival.png", GameScreen.Playing);
            AimPlayerAt(player, player.transform.position, hire.transform.position + Vector3.up);
            yield return null;
            start = Time.time;
            InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.W));
            while (Vector3.Distance(player.transform.position, hire.transform.position) > 1.84f && Time.time - start < 2f)
            {
                yield return null;
                EntryCheck(player.transform.position.y < .16f, "player climbed a planter on approach");
            }
            InputSystem.QueueStateEvent(keyboard, new KeyboardState());
            yield return WaitSeconds(.25f);
            EntryCheck(hire.State == CoderAIState.LuredAtBait &&
                Vector3.Distance(player.transform.position, hire.transform.position) < 2.2f,
                "pocket hire fled before net range");
            // The first swing takes the junior out of LuredAtBait. A second
            // arrival used to send the lesson back to "wait" mid-catch.
            if (coders.Count == 1) VibeCoderManager.Instance.SpawnNextCoder();
            yield return WaitSeconds(.1f);
            EntryCheck(coders.Count > 1 && coders[1].State == CoderAIState.LuredAtBait &&
                Vector3.Distance(coders[1].transform.position, bait) > 3f, "missing second arrival");
            yield return NetFirstHire(player, hire, player.transform.position);
            _report.entryChecks.Add("pocket first: G, retreat, net cue held through three swings with a second hire approaching");
        }

        private IEnumerator NetFirstHire(PlayerFPSController player, VibeCoderNPC hire, Vector3 feet)
        {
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
                if (swing < 2)
                    EntryCheck(GameStateManager.Instance.GetCurrentObjectiveText().Contains(
                        LocalizationDB.T("[ЛКМ]", "[LMB]", "[左键]")), "lost the net cue during a catch");
            }
            EntryCheck(hire.State == CoderAIState.Subdued && player.Health == player.MaxHealth, "failed teaching catch");
        }

        private void CheckCarryMarkers(VibeCoderNPC hire, bool visible)
        {
            if (!hire.IsShiny) return;
            EntryCheck(!hire.transform.Find("ShinyBeaconHalo"), "rarity orbit crosses the crouched face");
            foreach (string marker in new[] { "Status", "ShinySparkleParticles", "ShinyAuraRing" })
                EntryCheck(Require(hire.transform.Find(marker), marker).gameObject.activeSelf == visible,
                    "incorrect rarity marker during shoulder transfer: " + marker);
        }

        private IEnumerator WatchRelease(Keyboard keyboard, PlayerFPSController player, VibeCoderNPC hire, bool shortPass = false)
        {
            var spot = new Vector3(-10.78f, .05f, 6.17f);
            AimPlayerAt(player, spot, spot + (shortPass ? Vector3.forward * .15f : Vector3.forward * 9f + Vector3.up * 1.05f));
            yield return WaitSeconds(.3f);
            var body = hire.VisualRoot;
            var previous = body.position + body.up;
            var turn = body.rotation;
            InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.F));
            yield return null;
            InputSystem.QueueStateEvent(keyboard, new KeyboardState());
            EntryCheck(hire.IsThrown && !GameStateManager.Instance.CarriedCoder, "F missed the release");
            if (shortPass) EntryCheck(GameSaveSystem.SaveNow(), "cannot save a moving hire");
            float start = Time.time;
            do
            {
                yield return new WaitForEndOfFrame();
                CheckCarryMarkers(hire, !hire.IsThrown);
                var centre = body.position + body.up;
                EntryCheck(centre.y > .55f && Vector3.Distance(previous, centre) < .08f + Time.deltaTime * (shortPass ? 8f : 16f) &&
                    Quaternion.Angle(turn, body.rotation) < 3f + Time.deltaTime * 410f &&
                    (!hire.IsThrown || !hire.CanInteract()), "release snapped, sank or offered a mid-air solo pickup");
                turn = body.rotation;
                previous = centre;
            } while (hire.IsThrown && Time.time - start < 3f);
            float range = Vector3.Distance(hire.transform.position, spot);
            EntryCheck(!hire.IsThrown && hire.CanInteract() && Mathf.Abs(hire.transform.position.y) < .05f &&
                (shortPass ? range > 1f && range < 1.8f : range > 4f), "hire did not land back in the aisle");
            if (shortPass) yield break;
            yield return WaitSeconds(.45f);
            yield return CaptureFrame("f1_landing.png", GameScreen.Playing);
            _report.entryChecks.Add("shoulder release, continuous flight and grounded recovery");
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
