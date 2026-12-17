using System;
using System.Collections;
using System.Collections.Generic;
using HowToVibeCoder.Core;
using HowToVibeCoder.Entities;
using HowToVibeCoder.Player;
using UnityEngine;

namespace HowToVibeCoder.QA
{
    // -reviewCampaignSuite <directory> -reviewF1Entry -reviewOutage
    public sealed partial class StandaloneCampaignAudit
    {
        private IEnumerator InspectOutage(Func<IInteractable, IEnumerator> press)
        {
            _report.auditModeNote = "F1 only. Two staged hires, live debt tick, pause and Continue, two repairs by queued E.";
            var game = GameStateManager.Instance;
            var player = PlayerFPSController.Instance;
            EntryCheck(!game.MetVeronika && GameProfile.IsCampaignAudit && _onlyEntry &&
                !GameSaveSystem.PersonalSlotProtected, "expected a clean audit profile");
            game.MetVeronika = true;
            game.IssueStarterNet();
            game.AdvanceOnboarding(OnboardingStep.Done);
            for (int i = 0; i < 2; ++i)
            {
                var desk = Require(GameObject.Find("GalleyDesk_" + i), "desk").GetComponent<InteractableStation>();
                var hire = Require(VibeCoderManager.Instance.SpawnNextCoder(), "hire");
                hire.State = CoderAIState.Subdued;
                hire.Interact(player.gameObject);
                desk.Interact(player.gameObject);
                EntryCheck(hire.State == CoderAIState.SeatedAtDesk && desk.IsOccupied &&
                    game.SeatedCodersCount == i + 1, "hire did not reach desk");
            }

            IEnumerator Inspect(string key, Vector3 feet, Vector3 target)
            {
                feet.y = .08f;
                AimPlayerAt(player, feet, target);
                yield return WaitSeconds(.4f);
                yield return CaptureFrame("p1_" + key + ".png", GameScreen.Playing);
            }

            static Light[] Lamps() => Array.FindAll(UnityEngine.Object.FindObjectsByType<Light>(FindObjectsSortMode.None),
                light => light.name is "ScreenBounce" or "Pendant aisle wash" or "WingWorkstationKey" or "OpalLight");
            static int Lit() => Array.FindAll(Lamps(), lamp => lamp.enabled).Length;

            static void CheckMix(bool playing, bool paused = false)
            {
                int pulse = 0, racks = 0;
                foreach (var source in UnityEngine.Object.FindObjectsByType<AudioSource>(FindObjectsSortMode.None))
                {
                    if (source.name != "P1 Relay" && source.name != "P1 Rack") continue;
                    EntryCheck(source.mute && !source.ignoreListenerVolume && (source.clip != null) == (playing || paused) &&
                        source.isPlaying == playing && (!playing || source.volume > 0f && source.timeSamples > 0),
                        "unexpected P1 sound state: " + source.name);
                    if (source.name == "P1 Relay" && source.spatialBlend == 0f) pulse++;
                    if (source.name == "P1 Rack" && source.spatialBlend == 1f) racks++;
                }
                EntryCheck(pulse == 1 && racks == 4, "missing or doubled alarm");
            }

            var eye = new Vector3(-11.45f, 0, 7.14f);
            var view = new Vector3(-19.1f, 1.33f, 8.5f);
            yield return WaitSeconds(2f);
            yield return Inspect("before", eye, view);
            var normal = Lit();
            game.TechDebt = 99.87f;
            yield return WaitSeconds(.3f);
            EntryCheck(!game.InOutage && Lit() == normal, "lights went out early");
            double deadline = Time.realtimeSinceStartupAsDouble + 5d;
            while (!game.InOutage && Time.realtimeSinceStartupAsDouble < deadline) yield return null;
            EntryCheck(game.InOutage && game.TechDebt == 100f && game.ProdStability == 0f, "no debt trip");
            int cash = game.Cash;
            yield return WaitSeconds(1.6f);
            int dark = Lit();
            EntryCheck(normal - dark >= 120 && dark > 0, "missing outage or emergency lighting");
            CheckMix(true);
            yield return Inspect("trip", eye, view);
            yield return Inspect("hire", new Vector3(-13.46f, 0f, 5.51f), new Vector3(-14.55f, 1.08f, 6.26f));
            game.SetScreen(GameScreen.Pause);
            for (int i = 0; i < 8; ++i) yield return null;
            CheckMix(false, true);
            EntryCheck(Lit() == dark, "lighting moved on pause");
            game.SetScreen(GameScreen.Playing);
            yield return WaitSeconds(5.5f);
            EntryCheck(game.InOutage && game.Cash == cash, "income while desks offline");
            CheckMix(true);

            int scene = game.gameObject.scene.handle;
            EntryCheck(GameSaveSystem.SaveNow() && GameSaveSystem.LoadNow(), "P1 save/load");
            yield return WaitForEntryScene(scene);
            game = GameStateManager.Instance;
            player = PlayerFPSController.Instance;
            yield return WaitSeconds(1.8f);
            EntryCheck(game.InOutage && game.SeatedCodersCount == 2 && game.Cash == cash && Lit() == dark,
                "fault missing after Continue");
            CheckMix(true);
            var rack = Require(GameObject.Find("WestLineRack"), "rack").GetComponent<InteractableStation>();
            var origin = rack.transform.position;
            yield return Inspect("rack", origin + rack.transform.forward * 2.15f, origin + Vector3.up * 1.17f);
            yield return press(rack);
            yield return WaitSeconds(2f);
            EntryCheck(!game.InOutage && game.TechDebt >= 55f && game.TechDebt < 57f &&
                game.SeatedCodersCount == 2 && Lit() == normal, "rack repair");
            CheckMix(false);
            yield return Inspect("repaired", eye, view);

            var lamps = Lamps();
            var active = Array.ConvertAll(lamps, lamp => lamp.enabled);
            var level = Array.ConvertAll(lamps, lamp => lamp.intensity);
            var tint = Array.ConvertAll(lamps, lamp => lamp.color);
            var forms = new List<(MeshFilter filter, Mesh rest)>();
            var rows = Require(GameObject.Find("OfficeProps_347"), "workstations").transform;
            foreach (Transform desk in rows)
            {
                var worker = desk.Find("f1_ergo_chair/Desk form");
                if (!worker) continue;
                foreach (Transform lod in worker)
                    if (lod.TryGetComponent<MeshFilter>(out var filter)) forms.Add((filter, filter.sharedMesh));
            }
            EntryCheck(forms.Count == 224, "office seating LOD mismatch");
            game.TechDebt = 99.968f;
            yield return WaitSeconds(2f);
            EntryCheck(game.InOutage && Lit() == dark, "second trip");
            foreach (var (filter, rest) in forms) EntryCheck(filter.sharedMesh != rest, "no recoil");
            CheckMix(true);
            var tracker = Require(GameObject.Find("Bug_Tracker_Terminal"), "tracker").GetComponent<InteractableStation>();
            var point = tracker.transform.position;
            yield return Inspect("tracker", point + tracker.transform.forward * 1.95f, point + Vector3.up * 1.14f);
            yield return press(tracker);
            yield return WaitSeconds(2f);
            CheckMix(false);
            EntryCheck(!game.InOutage, "tracker repair");
            foreach (var (filter, rest) in forms) EntryCheck(filter.sharedMesh == rest, "failed to resume work");
            for (int i = 0; i < lamps.Length; i++)
            {
                var lamp = lamps[i];
                EntryCheck(lamp && lamp.enabled == active[i] && Mathf.Abs(lamp.intensity - level[i]) < .001f &&
                    lamp.color == tint[i], "fixture drift");
            }
            _report.saveLoadRoundtripVerified = true;
            _report.entryChecks.Add($"P1 twice: {normal} to {dark} lit, DSP pause, Continue, rack E, tracker E, exact recovery");
        }
    }
}
