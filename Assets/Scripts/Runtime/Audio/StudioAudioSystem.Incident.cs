using System.Collections.Generic;
using HowToVibeCoder.Core;
using HowToVibeCoder.Entities;
using UnityEngine;

namespace HowToVibeCoder.Audio
{
    public sealed partial class StudioAudioSystem
    {
        private AudioSource _p1Relay;
        private readonly List<AudioSource> _blowers = new();
        private int _runningBlowers;
        private float _tripGain, _spin;
        private bool _alarmPlaying;

        private AudioClip _relayLoop, _fanLoop;
        private bool _relayRequested, _fanRequested;

        // Leave the lobby light. Warm the two clips separately before the
        // first natural trip. Loading an interrupted shift can need both now.
        private void PrimeIncident(bool immediate)
        {
            if (!_relayRequested)
            {
                _relayRequested = true;
                _relayLoop = LoadMusicClip("music_p1_relay");
                if (!immediate) return;
            }
            if (_fanRequested) return;
            _fanRequested = true;
            _fanLoop = LoadSfxClip("p1_blades");
        }

        private void BeginIncident()
        {
            if (!_p1Relay) _p1Relay = CreateSource("P1 Relay", true, false);
            // StopSource releases the binding, not the cached audio asset.
            _p1Relay.clip = _relayLoop;
            _p1Relay.volume = 0f;
            if (_p1Relay.clip) PlaySource(_p1Relay);
            var fan = _fanLoop;
            _runningBlowers = 0;
            if (fan)
            {
                foreach (var station in FindObjectsByType<InteractableStation>(FindObjectsSortMode.None))
                {
                    if (station.Kind != StationKind.ServerRack) continue;
                    if (_runningBlowers == _blowers.Count)
                    {
                        var emitter = CreateSource("P1 Rack", true, true);
                        emitter.dopplerLevel = 0f;
                        emitter.rolloffMode = AudioRolloffMode.Linear;
                        emitter.minDistance = 1.8f;
                        emitter.maxDistance = 13f;
                        emitter.spread = 47f;
                        _blowers.Add(emitter);
                    }
                    var src = _blowers[_runningBlowers++];
                    src.transform.position = station.transform.position + 1.2f * Vector3.up;
                    src.clip = fan;
                    src.volume = 0f;
                    src.pitch = .77f;
                    PlaySource(src);
                }
            }
            _alarmPlaying = true;
        }

        private void EndIncident()
        {
            if (!_alarmPlaying) return;
            StopSource(_p1Relay);
            for (int i = 0; i < _runningBlowers; i++) StopSource(_blowers[i]);
            _runningBlowers = 0;
            _tripGain = _spin = 0f;
            _alarmPlaying = false;
        }

        // Do not restart the music transport. Bring the pulse forward over the
        // existing track, then return to the same song position after the fix.
        private float IncidentMix(GameStateManager game, float music)
        {
            if (!game || !game.HasStartedShift || game.CurrentFloor != 1 || game.CurrentScreen == GameScreen.MainMenu)
            {
                EndIncident();
                return music;
            }
            bool failed = game.InOutage && !CampaignLiftTransition.IsActive;
            if (!_gameplayPaused)
            {
                if (!_fanRequested && (failed || game.TechDebt >= 91f)) PrimeIncident(failed);
                if (failed && !_alarmPlaying && game.CurrentScreen == GameScreen.Playing) BeginIncident();
                _tripGain = Mathf.MoveTowards(_tripGain, failed && _alarmPlaying ? 1f : 0f,
                    GameStateManager.UnscaledStep * (failed ? 2.85f : 1.05f));
                _spin = Mathf.MoveTowards(_spin, failed ? 1f : 0f,
                    GameStateManager.UnscaledStep * (failed ? .62f : 1.08f));
                if (!failed && _tripGain == 0f) EndIncident();
            }
            if (!_alarmPlaying) return music;
            bool boss = _currentTrack == MusicTrack.BossFight;
            float rising = Mathf.SmoothStep(0f, 1f, _tripGain);
            _p1Relay.volume = music * rising * (boss ? .16f : .91f);
            float motor = MasterVolume * SfxVolume * _outsideCabin * _musicDuckFactor * rising * .69f;
            for (int i = 0; i < _runningBlowers; i++)
            {
                var fan = _blowers[i];
                fan.volume = motor;
                fan.pitch = .77f + Mathf.SmoothStep(0f, 1f, _spin) * (.215f + .012f * i);
            }
            return music * (_p1Relay.clip ? Mathf.Lerp(1f, boss ? .9f : .12f, rising) : 1f);
        }
    }
}
