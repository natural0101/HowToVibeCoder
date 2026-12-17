using System;
using System.Collections;
using System.IO;
using HowToVibeCoder.Audio;
using HowToVibeCoder.Core;
using HowToVibeCoder.Entities;
using HowToVibeCoder.Floor2;
using HowToVibeCoder.Floor3;
using HowToVibeCoder.Floor4;
using HowToVibeCoder.Player;
using UnityEngine;

namespace HowToVibeCoder.QA
{
    // Private QA: add -auditDepartment 1|2|3|4 to the stereo audit.
    // Arena states are prepared through the real encounter snapshots.
    public sealed partial class StandaloneCampaignAudit
    {
        private IEnumerator TravelForScore(int floor)
        {
            var game = Require(GameStateManager.Instance, "new shift");
            EntryCheck(GameProfile.ReviewRequested && GameProfile.IsCampaignAudit && _onlyEntry &&
                !GameSaveSystem.PersonalSlotProtected && !game.MetVeronika && game.CurrentFloor == 1 &&
                AudioListener.volume == 0f && floor >= 1 && floor <= 4, "isolated soundcheck required");
            game.MetVeronika = true;
            game.IssueStarterNet();
            game.AdvanceOnboarding(OnboardingStep.Done);
            if (floor == 1) yield break;
            game.OwnedWeaponsMask |= 1 << (int)WeaponType.SolderingIron;
            game.HasElevatorKeycard = true;
            game.OnElevatorRepair();
            var agent = Require(ElevatorBossController.Instance, "Agent");
            agent.TriggerBossSequenceAfterSoldering();
            var snap = agent.CaptureState();
            snap.State = ElevatorBossState.Defeated;
            snap.Hp = 0;
            agent.RestoreState(snap);
            game.BossDefeated = true;
            game.ApplyBossVerdict(AgentVerdict.Contained);
            game.SetScreen(GameScreen.Playing);
            yield return WaitSeconds(.73f);
            for (int next = 2; next <= floor; next++)
            {
                if (next == 3) Floor2Director.Instance.Verdict = 1;
                if (next == 4) Floor3Director.Instance.Verdict = 1;
                double deadline = Time.realtimeSinceStartupAsDouble + 21;
                EntryCheck(GameSaveSystem.QueueTravelToFloor(next), "QA travel denied");
                do { yield return null; }
                while (Time.realtimeSinceStartupAsDouble < deadline &&
                       (!GameStateManager.Instance || GameSaveSystem.IsTravelPending || GameStateManager.Instance.CurrentFloor != next));
                yield return WaitSeconds(.97f);
                game = Require(GameStateManager.Instance, "arrival");
                EntryCheck(game.CurrentFloor == next && game.CurrentScreen == GameScreen.Playing, "wrong soundstage");
                RecordFloorVisit(next);
            }
        }

        private static void ScoreView(int floor)
        {
            var p = PlayerFPSController.Instance;
            switch (floor)
            {
                case 1: AimPlayerAt(p, new(-3.23f,.08f,8.35f), new(-4.42f,1.08f,5.77f)); break;
                case 2: AimPlayerAt(p, new(-11.1f,.08f,3.8f), new(-8.13f,1.28f,2.84f)); break;
                case 3: AimPlayerAt(p, new(-9.24f,.08f,16.85f), new(-13.1f,1.03f,11.38f)); break;
                case 4: AimPlayerAt(p, new(-10.31f,.08f,14.04f), new(-12.95f,1.34f,15f)); break;
            }
        }

        private static void StageEncounter(int floor, int phase)
        {
            var p = PlayerFPSController.Instance;
            var game = GameStateManager.Instance;
            if (floor == 1)
            {
                var agent = ElevatorBossController.Instance;
                if (phase == 1)
                {
                    game.OwnedWeaponsMask |= 1 << (int)WeaponType.SolderingIron;
                    game.HasElevatorKeycard = true;
                    game.OnElevatorRepair();
                    agent.TriggerBossSequenceAfterSoldering();
                }
                var snap = agent.CaptureState();
                snap.State = ElevatorBossState.Combat;
                snap.AttackCooldown = 4.1f;
                snap.ShieldHp = phase == 1 ? 0f : snap.MaxShieldHp;
                snap.Hp = snap.MaxHp * (phase == 1 ? .9f : phase == 2 ? .56f : .27f);
                snap.Phase = phase;
                snap.Position = new(0,.05f,-10.67f);
                snap.Rotation = Quaternion.Euler(0,180,0);
                agent.RestoreState(snap);
                AimPlayerAt(p, new(.73f,.08f,-18.48f), new(0,1.51f,-10f));
                if (phase == 1) StudioAudioSystem.Instance.PlayMusic(MusicTrack.BossFight);
            }
            if (floor == 2)
            {
                var boss = Floor2Director.Instance.Boss;
                AimPlayerAt(p, new(3.13f,.08f,-11.89f), new(0,1.55f,-15f));
                if (phase == 1) boss.BeginEncounter();
                else
                {
                    var snap = boss.CaptureState();
                    for (int i = 0; i < phase - 1; ++i) snap.Monitors[i] = 0;
                    boss.RestoreState(snap);
                }
            }
            if (floor == 3)
            {
                var boss = Floor3Director.Instance.Boss;
                AimPlayerAt(p, new(-1.3f,.08f,-6.8f), new(0,2.05f,-15f));
                if (phase == 1) boss.BeginEncounter();
                else
                {
                    var snap = boss.CaptureState();
                    snap.Health = boss.MaxHealth * (phase == 2 ? .58f : .28f);
                    boss.RestoreState(snap);
                }
            }
            if (floor == 4)
            {
                var boss = Floor4Director.Instance.Boss;
                AimPlayerAt(p, new(3.15f,.08f,-8.87f), new(0,phase == 1 ? 4.4f : 1.86f,-17f));
                if (phase == 1) boss.BeginEncounter();
                else
                {
                    var snap = boss.CaptureState();
                    Array.Clear(snap.DroneHealth, 0, snap.DroneHealth.Length);
                    snap.Health = boss.MaxHealth * (phase == 2 ? .82f : .23f);
                    boss.RestoreState(snap);
                }
            }
        }

        private IEnumerator ReviewDepartment(int floor)
        {
            yield return TravelForScore(floor);
            _report.auditModeNote = "AudioRenderer. Prepared office and boss snapshots; not a combat completion or timing run.";
            yield return WaitSeconds(.91f);
            var game = GameStateManager.Instance;
            var studio = Require(StudioAudioSystem.Instance, "studio");
            var player = Require(PlayerFPSController.Instance, "listener");
            var office = new[] { "", "music_office_90s", "music_queue", "music_clearing", "music_signature" };
            var battle = new[] { "", "music_boss_fight", "music_review", "music_leviathan", "music_warden" };
            string layer = floor == 1 ? "music_agent" : battle[floor];
            AudioSource Source(string name)
            {
                foreach (var source in studio.GetComponentsInChildren<AudioSource>())
                    if (source.clip && source.clip.name == name && source.isPlaying) return source;
                throw new InvalidDataException("missing playing source " + name);
            }

            IEnumerator Hold(float seconds)
            {
                int target = _mixFrames + Mathf.RoundToInt(seconds * _mixRate);
                while (_mixFrames < target) yield return null;
            }

            float Skew(AudioSource main, AudioSource track)
            {
                double offset = main.timeSamples / (double)main.clip.frequency;
                double clock = track.timeSamples / (double)track.clip.frequency;
                double cycle = track.clip.samples / (double)track.clip.frequency;
                double delta = Math.Abs(offset % cycle - clock);
                return (float)Math.Min(delta, Math.Abs(cycle - delta));
            }

            // Optional extended run across multiple overlay loops, including
            // the department battle bed wrapping and a return from pause.
            IEnumerator ClockCheck(AudioSource main, AudioSource second, AudioSource last)
            {
                Mark("pause");
                game.SetScreen(GameScreen.Pause);
                float maxSkew = 0f;
                int wraps = 0;
                int previous = main.timeSamples;
                int until = _mixFrames + 74 * _mixRate;
                while (_mixFrames < until)
                {
                    yield return null;
                    EntryCheck(main.isPlaying && second.isPlaying && last.isPlaying, "stopped in pause");
                    int sample = main.timeSamples;
                    if (sample < previous) ++wraps;
                    previous = sample;
                    maxSkew = Mathf.Max(maxSkew, Mathf.Max(Skew(main, second), Skew(main, last)));
                    EntryCheck(maxSkew < .05f, "loop drift: " + maxSkew);
                }
                EntryCheck(floor == 1 || wraps > 0, "bed has not wrapped");
                Mark("continue");
                game.SetScreen(GameScreen.Playing);
                yield return Hold(.55f);
                EntryCheck(Source(battle[floor]) == main && Source(layer + "_p2") == second &&
                    Source(layer + "_p3") == last && main.timeSamples > previous, "deck changed after pause");
                _report.entryChecks.Add(FormattableString.Invariant(
                    $"Loop test {main.clip.name} wraps={wraps} maximum skew={maxSkew:F6}"));
            }

            void Mark(string place) => _report.entryChecks.Add($"F{floor} {place} {_mixFrames}");

            void Audible(AudioSource source)
            {
                EntryCheck(source.isPlaying && !source.mute && source.ignoreListenerVolume &&
                    source.volume > .01f && source.timeSamples > 0, "inactive " + source.name);
            }

            OpenReviewMix();
            try
            {
                ScoreView(floor);
                Mark("office");
                yield return Hold(2f);
                var room = Source(office[floor]);
                Audible(room);
                int first = room.timeSamples;
                studio.PlayMusic(MusicTrack.Office90s);
                yield return Hold(.49f);
                EntryCheck(room.timeSamples > first, "restarted the office");
                yield return CaptureFrame("department.png", GameScreen.Playing);
                yield return Hold(4f);
                game.SetScreen(GameScreen.Pause);
                yield return Hold(.62f);
                EntryCheck(room.volume < studio.MasterVolume * studio.MusicVolume * .57f, "pause mix");
                foreach (var src in studio.GetComponentsInChildren<AudioSource>())
                    if (src.name.StartsWith("Office_", StringComparison.Ordinal))
                        EntryCheck(!src.isPlaying, "device leaked through pause");
                game.SetScreen(GameScreen.Playing);
                yield return Hold(.82f);
                EntryCheck(room.volume > studio.MasterVolume * studio.MusicVolume * .9f, "resume mix");
                Mark("resume");
                yield return Hold(.53f);
                AudioSource body = null;
                int previous = 0;
                for (int phase = 1; phase <= 3; phase++)
                {
                    Mark("phase" + phase);
                    StageEncounter(floor, phase);
                    yield return Hold(1.84f);
                    var bed = Source(battle[floor]);
                    Audible(bed);
                    int actual = floor switch
                    {
                        2 => Floor2Director.Instance.Boss.Phase,
                        3 => Floor3Director.Instance.Boss.Phase,
                        4 => Floor4Director.Instance.Boss.Phase,
                        _ => ElevatorBossController.Instance.Phase
                    };
                    EntryCheck(actual == phase && (!body || (body == bed && bed.timeSamples > previous)),
                        "wrong phase or a restarted score");
                    body = bed;
                    previous = bed.timeSamples;
                    EntryCheck(!room.isPlaying && game.CurrentScreen == GameScreen.Playing, "office tail");
                    var second = Source(layer + "_p2");
                    var last = Source(layer + "_p3");
                    if (phase >= 2) Audible(second);
                    if (phase == 3) Audible(last);
                    EntryCheck((second.volume > 0f) == (phase >= 2) && (last.volume > 0f) == (phase == 3),
                        "wrong mix in phase " + phase);
                    foreach (var part in new[] { second, last })
                    {
                        float slip = Skew(bed, part);
                        EntryCheck(slip < .05f, "stem slipped: " + part.name + " " + slip);
                    }
                    _report.entryChecks.Add(FormattableString.Invariant(
                        $"P{phase} {bed.clip.name} s={bed.time:F3} {second.time:F3} {last.time:F3} gain={bed.volume:F3} {second.volume:F3} {last.volume:F3}"));
                    if (phase == 3 && Array.IndexOf(Environment.GetCommandLineArgs(), "-auditLoops") >= 0)
                        yield return ClockCheck(bed, second, last);
                    if (phase == 1) yield return Hold(1.85f);
                    yield return CaptureFrame("phase" + phase + ".png", GameScreen.Playing);
                    yield return Hold(phase == 1 ? .7f : 1.97f);
                    EntryCheck(!player.IsDowned && game.CurrentScreen == GameScreen.Playing, "unexpected interruption");
                }
                Mark("return");
                if (floor == 1) ElevatorBossController.Instance.ResetAfterKnockout();
                else if (floor == 2) Floor2Director.Instance.Boss.ResetEncounter();
                else if (floor == 3) Floor3Director.Instance.Boss.ResetEncounter();
                else Floor4Director.Instance.Boss.ResetEncounter();
                ScoreView(floor);
                yield return Hold(1.9f);
                Audible(Source(office[floor]));
                foreach (var src in studio.GetComponentsInChildren<AudioSource>())
                    EntryCheck(!src.isPlaying || !src.clip || !src.clip.name.StartsWith(layer, StringComparison.Ordinal),
                        "phase remained after encounter reset");
                yield return CaptureFrame("return.png", GameScreen.Playing);
                yield return Hold(1.45f);
                _mixOwner.QuietReviewMix();
                yield return null;
                yield return null;
            }
            finally { CloseReviewMix(); }
            yield return null;
            EntryCheck(AudioListener.volume == 0f && !studio.VeronikaVoiceSource.ignoreListenerVolume, "master volume changed");
        }
    }
}
