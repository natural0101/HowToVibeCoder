using HowToVibeCoder.Core;
using HowToVibeCoder.Entities;
using HowToVibeCoder.Floor2;
using HowToVibeCoder.Floor3;
using HowToVibeCoder.Floor4;
using UnityEngine;

namespace HowToVibeCoder.Audio
{
    public sealed partial class StudioAudioSystem
    {
        private int _musicFloor;
        private readonly BattleMix[] _battle = new BattleMix[3];

        private static int MusicFloor(MusicTrack track)
        {
            if (track == MusicTrack.MainMenu || track == MusicTrack.None) return 0;
            var game = GameStateManager.Instance;
            return game ? Mathf.Clamp(game.CurrentFloor, 1, 4) : 1;
        }

        private static string Score(MusicTrack track, int floor)
        {
            if (track == MusicTrack.MainMenu) return "music_main_menu";
            if (track == MusicTrack.Office90s)
                return floor switch
                {
                    2 => "music_queue",
                    3 => "music_clearing",
                    4 => "music_signature",
                    _ => "music_office_90s"
                };
            if (track != MusicTrack.BossFight) return null;
            return floor switch
            {
                2 => "music_review",
                3 => "music_leviathan",
                4 => "music_warden",
                _ => "music_boss_fight"
            };
        }

        // Read gameplay phase, not inferred HP fractions. Monitors on F2
        // and the drone shield on F4 are independent of the boss health bar.
        private static int BattlePhase(int floor)
        {
            switch (floor)
            {
                case 2:
                    var hr = Floor2Director.Instance;
                    return hr && hr.BossActive ? hr.Boss.Phase : 1;
                case 3:
                    var mine = Floor3Director.Instance;
                    return mine && mine.BossActive ? mine.Boss.Phase : 1;
                case 4:
                    var security = Floor4Director.Instance;
                    return security && security.BossActive ? security.Boss.Phase : 1;
                default:
                    var agent = ElevatorBossController.Instance;
                    return agent && agent.IsActive ? agent.Phase : 1;
            }
        }

        // Three reusable decks, not a permanent source per track. Preserve a
        // returning cue's position through a reversed crossfade. A fourth rapid
        // request can only evict the quietest tail, never the active deck.
        private int DeckFor(AudioClip clip)
        {
            int tail = -1;
            for (int i = 0; i < _musicSources.Length; ++i)
            {
                var deck = _musicSources[i];
                if (deck.clip == clip) return i;
                if (i == _activeMusicSource) continue;
                if (tail < 0 || _musicGains[i] < _musicGains[tail]) tail = i;
            }
            return tail;
        }

        private void ReleaseDeck(int index)
        {
            StopSource(_musicSources[index]);
            _battle[index]?.Stop(this);
            _musicGains[index] = _fadeStartGains[index] = 0f;
        }

        private sealed class BattleMix
        {
            private readonly AudioSource _second, _last;
            private float _push, _rush;
            private int _phase;
            public bool Running { get; private set; }

            public BattleMix(StudioAudioSystem studio, int index)
            {
                _second = studio.CreateSource($"Music_{index}_P2", true, false);
                _last = studio.CreateSource($"Music_{index}_P3", true, false);
                _second.priority = _last.priority = 48;
            }

            public void Start(StudioAudioSystem studio, AudioSource bed, int floor)
            {
                // Both overlays are complete bar loops. Schedule all three
                // together even when loading a save halfway through a fight.
                string name = floor == 1 ? "music_agent" : Score(MusicTrack.BossFight, floor);
                _second.clip = studio.LoadMusicClip(name + "_p2");
                _last.clip = studio.LoadMusicClip(name + "_p3");
                _push = _rush = _second.volume = _last.volume = 0f;
                _phase = BattlePhase(floor);
                if (!_second.clip || !_last.clip)
                {
                    Debug.LogWarning("Missing battle arrangement: " + name);
                    PlaySource(bed);
                    return;
                }
                EnforceReviewSilence();
                double start = AudioSettings.dspTime + .13;
                bed.PlayScheduled(start);
                _second.PlayScheduled(start);
                _last.PlayScheduled(start);
                Running = true;
            }

            public void Stop(StudioAudioSystem studio)
            {
                studio.StopSource(_second);
                studio.StopSource(_last);
                Running = false;
            }

            public void Mix(AudioSource bed, float gain, int floor, bool active)
            {
                // Keep the old arrangement intact while its deck fades out.
                if (active) _phase = BattlePhase(floor);
                float step = GameStateManager.UnscaledStep;
                _push = Mathf.MoveTowards(_push, _phase >= 2 ? 1f : 0f, step / .48f);
                _rush = Mathf.MoveTowards(_rush, _phase >= 3 ? 1f : 0f, step / .35f);
                float a = Mathf.SmoothStep(0f, 1f, _push);
                float b = Mathf.SmoothStep(0f, 1f, _rush);
                bed.volume = gain * (1f - .085f * a - .16f * b);
                _second.volume = gain * (.75f - .26f * b) * a;
                _last.volume = gain * .82f * b;
            }
        }
    }
}
