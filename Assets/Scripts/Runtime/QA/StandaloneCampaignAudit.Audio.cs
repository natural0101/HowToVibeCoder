using System;
using System.Collections;
using System.IO;
using HowToVibeCoder.Audio;
using HowToVibeCoder.Core;
using HowToVibeCoder.Entities;
using HowToVibeCoder.Player;
using HowToVibeCoder.UI;
using UnityEngine;
using Unity.Collections;

namespace HowToVibeCoder.QA
{
    // Private QA profile only: -reviewCampaignSuite <dir> -reviewF1Entry -audibleAudit
    // Add -auditEnglish for the alternate voice bank. Hardware stays silent.
    public sealed partial class StandaloneCampaignAudit
    {
        private StudioAudioSystem _mixOwner;
        private BinaryWriter _mixWriter;
        private int _mixRate, _mixFrames;
        private float _originalCaptureStep, _mixPeak;
        private int _mixClipped;
        private byte[] _mixBuffer;

        private void OpenReviewMix()
        {
            _mixRate = AudioSettings.outputSampleRate;
            EntryCheck(GameProfile.ReviewRequested && GameProfile.IsCampaignAudit && _onlyEntry &&
                _mixWriter == null && !GameSaveSystem.PersonalSlotProtected && AudioListener.volume == 0f &&
                !AudioListener.pause && AudioSettings.speakerMode == AudioSpeakerMode.Stereo &&
                _mixRate >= 24000 && _mixRate <= 96000, "need isolated stereo recorder");
            _mixOwner = Require(StudioAudioSystem.Instance, "studio");
            _originalCaptureStep = Time.captureDeltaTime;
            _mixPeak = 0;
            _mixClipped = _mixFrames = 0;
            _mixBuffer = new byte[4 * _mixRate];
            _mixWriter = new BinaryWriter(File.Open(Path.Combine(_folder, "mix.wav"), FileMode.CreateNew));
            _mixWriter.Write(new byte[44]);
            Time.captureFramerate = 30;
            EntryCheck(_mixOwner.StartReviewMix(), "could not start offline renderer");
        }

        private void RecordReviewFrame()
        {
            EntryCheck(_mixOwner && _mixOwner.RecordingReview && AudioListener.volume == 0f &&
                _mixRate == AudioSettings.outputSampleRate, "lost isolated renderer");
            int count = AudioRenderer.GetSampleCountForCaptureFrame();
            if (count == 0) throw new InvalidDataException("no samples delivered");
            EntryCheck(count > 0 && count <= _mixRate && _mixFrames + count <= _mixRate * 150, "invalid render block");
            using var block = new NativeArray<float>(count * 2, Allocator.Temp, NativeArrayOptions.UninitializedMemory);
            EntryCheck(AudioRenderer.Render(block), "audio render failed");
            for (int i = 0; i < block.Length; ++i)
            {
                float v = block[i];
                if (!float.IsFinite(v)) throw new InvalidDataException("non-finite sample");
                _mixPeak = Mathf.Max(_mixPeak, Mathf.Abs(v));
                if (Mathf.Abs(v) >= 1f) ++_mixClipped;
                short sample = (short)Mathf.RoundToInt(Mathf.Clamp(v, -1, 1) * 32767);
                _mixBuffer[2 * i] = (byte)sample;
                _mixBuffer[2 * i + 1] = (byte)(sample >> 8);
            }
            _mixWriter.Write(_mixBuffer, 0, count * 4);
            _mixFrames += count;
        }

        private void CloseReviewMix()
        {
            if (!_mixOwner && _mixWriter == null) return;
            try
            {
                if (_mixOwner && !_mixOwner.StopReviewMix()) _report.errors.Add("Audio renderer stop failed");
                if (_mixWriter == null) return;
                _mixWriter.Seek(0, SeekOrigin.Begin);
                _mixWriter.Write(0x46464952); // RIFF
                _mixWriter.Write(36 + _mixFrames * 4);
                _mixWriter.Write(0x45564157); // WAVE
                _mixWriter.Write(0x20746D66); // fmt
                _mixWriter.Write(16);
                _mixWriter.Write((short)1);
                _mixWriter.Write((short)2);
                _mixWriter.Write(_mixRate);
                _mixWriter.Write(_mixRate * 4);
                _mixWriter.Write((short)4);
                _mixWriter.Write((short)16);
                _mixWriter.Write(0x61746164); // data
                _mixWriter.Write(_mixFrames * 4);
                _report.entryChecks.Add(FormattableString.Invariant(
                    $"Stereo mix {_mixFrames} frames at {_mixRate} Hz, peak {_mixPeak:F5}, clipped {_mixClipped}"));
                if (_mixFrames < _mixRate || _mixPeak < .005f || _mixClipped != 0)
                    _report.errors.Add("Short, silent or clipped audit mix");
            }
            catch (Exception ex) { _report.errors.Add("Mix finalization: " + ex.Message); }
            finally
            {
                Time.captureDeltaTime = _originalCaptureStep;
                _mixOwner = null;
                _mixBuffer = null;
                _mixWriter?.Dispose();
                _mixWriter = null;
            }
        }

        private IEnumerator ReviewCounterMix(Func<IInteractable, IEnumerator> press)
        {
            var game = Require(GameStateManager.Instance, "shift");
            var player = Require(PlayerFPSController.Instance, "player");
            var booth = Require(VeronikaBoothController.Instance, "counter");
            var ui = Require(GameUIManager.Instance, "UI");
            EntryCheck(!game.MetVeronika && game.CurrentFloor == 1 && game.Cash == 0, "dirty desk fixture");
            string lang = Array.IndexOf(Environment.GetCommandLineArgs(), "-auditEnglish") >= 0
                ? LocalizationDB.LangEn : LocalizationDB.LangRu;
            LocalizationDB.SetLanguage(lang);
            yield return null;
            _report.auditModeNote = "AudioRenderer. Real invitation, E conversation, staged pocket frog and pass inquiry. No public session.";
            var face = booth.transform.position + 1.65f * Vector3.up;
            var counter = new Vector3(0, .05f, 12);
            var aisle = new Vector3(0, .05f, 6);
            OpenReviewMix();
            var voice = _mixOwner.VeronikaVoiceSource;

            IEnumerator Hear(string id, string caption, bool reply = false)
            {
                var channel = reply ? _mixOwner.NarrationVoiceSource : voice;
                var other = reply ? voice : _mixOwner.NarrationVoiceSource;
                var clip = Require(GameAssetRegistry.Instance.GetVoAudio(lang, id), "voice bank " + id);
                int start = _mixFrames;
                while ((!channel.isPlaying || channel.clip != clip) && _mixFrames < start + 2 * _mixRate)
                    yield return null;
                EntryCheck(channel.isPlaying && channel.clip == clip && channel.volume > 0f &&
                    channel.ignoreListenerVolume && !channel.mute, "expected " + id);
                int begin = _mixFrames;
                string line = ui.VisibleBanner;
                EntryCheck(!string.IsNullOrEmpty(line) && line.Contains(caption), id + " subtitle: " + line);
                while (_mixFrames - begin < .35f * _mixRate) yield return null;
                yield return CaptureFrame(id + ".png", GameScreen.Playing, lang);
                int last = 0;
                var lips = Require(booth.LipSync, "counter visemes");
                float energy = 0;
                while (channel.isPlaying && channel.clip == clip && _mixFrames < begin + (clip.length + .8f) * _mixRate)
                {
                    EntryCheck(!other.isPlaying, "overlapping voices " + id);
                    last = Mathf.Max(last, channel.timeSamples);
                    if (lips.IsSpeaking && lips.VoiceSource == channel)
                        energy = Mathf.Max(energy, lips.SpeechEnergy);
                    if (last < clip.samples - clip.frequency * .2f)
                        EntryCheck(ui.VisibleBanner == line, "caption replaced " + id);
                    yield return null;
                }
                EntryCheck(last > clip.samples - clip.frequency * .20f && !channel.isPlaying, "truncated " + id);
                EntryCheck(reply || energy > .04f, "silent face " + id);
                _report.entryChecks.Add($"{id} {lang} frames {begin} to {_mixFrames} samples {last}/{clip.samples}");
                for (int i = 0; i < 3; ++i) yield return null;
            }

            try
            {
                AimPlayerAt(player, aisle, face);
                yield return Hear("vo_veronika_intro", lang == "ru" ? "хозяин" : "boss");
                AimPlayerAt(player, counter, face);
                for (int i = 0; i < 6; ++i) yield return null;
                bool lift = Array.IndexOf(Environment.GetCommandLineArgs(), "-auditLift") >= 0;
                if (lift)
                {
                    // Older shifts can reach reception with a net and a frog.
                    game.TriedLobbyLift = true;
                    game.OwnedWeaponsMask |= 1 << (int)WeaponType.CaptureNet;
                    game.PocketFrogCount = 1;
                }
                yield return press(booth);
                EntryCheck(game.HasWeapon(WeaponType.CaptureNet) && game.Cash == 0, "net or wallet");
                if (lift) yield return Hear("vo_petrovich_lift", lang == "ru" ? "Лифт даже" : "Lift’s dead", true);
                else yield return Hear("vo_petrovich_factory", lang == "ru" ? "Как наверх" : "How do I get up", true);
                yield return Hear("vo_veronika_director", lang == "ru" ? "Сократил" : "Laid off");
                if (lift)
                {
                    yield return Hear("vo_petrovich_staff", lang == "ru" ? "лягушек" : "frogs", true);
                    while (booth.ExplainingLift) yield return null;
                }
                else
                {
                    yield return Hear("vo_petrovich_solder", lang == "ru" ? "Паяльник" : "soldering", true);
                    yield return Hear("vo_veronika_buynet", "$15");
                }
                AimPlayerAt(player, aisle, face);
                for (int i = 0; i < 18; ++i) yield return null;
                game.PocketFrogCount = 1;
                AimPlayerAt(player, counter, face);
                yield return Hear("vo_veronika_frogs", lang == "ru" ? "доллар" : "dollar");
                game.PocketFrogCount = 0;
                game.OwnedWeaponsMask |= 1 << (int)WeaponType.SolderingIron;
                game.HasGuruAccessChip = true;
                for (int i = 0; i < 16; ++i) yield return null;
                EntryCheck(!voice.isPlaying && game.CurrentKeycardPrice == 750, "full price offered with chip");
                game.HasGuruAccessChip = false;
                yield return Hear("vo_veronika_done", "$1500");
                EntryCheck(!game.HasElevatorKeycard && game.CurrentKeycardPrice == 1500, "pass was sold");
                _mixOwner.QuietReviewMix();
                yield return null;
                yield return null;
            }
            finally { CloseReviewMix(); }
            yield return null;
            EntryCheck(AudioListener.volume == 0f && !voice.ignoreListenerVolume && voice.mute, "silence not restored");
        }
    }
}
