using System;
using System.Collections.Generic;
using HowToVibeCoder.Audio;
using HowToVibeCoder.Core;
using HowToVibeCoder.Player;
using Steamworks;
using UnityEngine;

namespace HowToVibeCoder.Coop
{
    /// <summary>
    /// Steamworks.NET 3D Proximity Voice Chat:
    /// - Captures local microphone via SteamUser voice API (Push-to-Talk on V, or open-mic with V mute toggle).
    /// - Immediately stops recording on SetLocalKnockedOut(true) so voice cuts off mid-scream!
    /// - Streams decompressed 16-bit PCM into per-peer ring-buffer AudioClips on 3D spatial AudioSources
    ///   with real Physics.Linecast wall occlusion (AudioLowPassFilter 22000Hz -> 950Hz, 0.55x volume).
    /// </summary>
    public sealed class SteamProximityVoice : MonoBehaviour
    {
        public static SteamProximityVoice Instance { get; private set; }

        public bool PushToTalk { get; set; } = true;
        public bool IsMuted { get; set; }
        public bool IsLocalSpeaking { get; private set; }
        public float MaxHearDistance = 22f;

        private const int DefaultSampleRate = 24000;
        private const int RingBufferSeconds = 2;
        private const float CaptureRetrySeconds = 1f;
        private const float SpeakingHoldSeconds = 0.3f;
        private const float ClearCutoffHz = 22000f;
        private const float OccludedCutoffHz = 950f;
        private const float OccludedVolumeScale = 0.55f;
        private const float PeerHeadHeightOffset = 1.55f;

        private int _sampleRate = DefaultSampleRate;
        private bool _sampleRateResolved;
        private bool _isRecording;
        private bool _localKnockedOut;
        private bool _steamSpeakingFlag;
        // Steam's native recorder outlives this component if voice is disabled or recreated.
        private static SteamCoopTransport _captureTailOwner;
        private static bool _retryCaptureStop;
        private static bool _discardRestartBacklog;
        private float _lastLocalVoiceTime = -10f;
        private float _nextCaptureAttempt;

        private byte[] _compressedCaptureBuffer = new byte[8192];
        private byte[] _decompressedPcmBuffer = new byte[32768];
        private readonly float[] _zeroClearChunk = new float[256];

        private readonly Dictionary<ulong, PeerVoiceEmitter> _emitters = new Dictionary<ulong, PeerVoiceEmitter>();
        private readonly List<ulong> _staleEmitterKeys = new List<ulong>(4);
        private SteamCoopTransport _subscribedTransport;

        private sealed class PeerVoiceEmitter
        {
            public ulong SteamId;
            public GameObject Root;
            public AudioSource Source;
            public AudioLowPassFilter LowPass;
            public AudioClip Clip;
            public int RingSamples;
            public int SampleRate;
            public int WritePos;
            public int LastPlayHead;
            public float LastVoiceTime = -10f;
            public bool IsOccluded;
            public float CurrentCutoff = ClearCutoffHz;
            public float CurrentVolume = 1f;
        }

        public static SteamProximityVoice EnsureInstance()
        {
            if (Instance != null) return Instance;

            var existing = FindFirstObjectByType<SteamProximityVoice>();
            if (existing != null)
            {
                Instance = existing;
                return Instance;
            }

            var go = new GameObject("SteamProximityVoice");
            if (Application.isPlaying) DontDestroyOnLoad(go);
            Instance = go.AddComponent<SteamProximityVoice>();
            return Instance;
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }

            Instance = this;
            if (transform.parent == null)
            {
                if (Application.isPlaying) DontDestroyOnLoad(gameObject);
            }
        }

        private void OnEnable()
        {
            StudioAudioSystem.EnforceReviewSilence();
            BindTransport();
        }

        private void OnDisable()
        {
            StopRecordingImmediate();
            UnbindTransport();
            ClearAllEmitters();
        }

        private void OnDestroy()
        {
            if (Instance == this)
            {
                Instance = null;
            }
        }

        public bool IsPeerSpeaking(ulong steamId)
        {
            if (steamId == 0) return false;
            return _emitters.TryGetValue(steamId, out var emitter) &&
                   emitter != null &&
                   (Time.unscaledTime - emitter.LastVoiceTime) <= SpeakingHoldSeconds;
        }

        public bool IsAnyPeerSpeaking()
        {
            float now = Time.unscaledTime;
            foreach (var kv in _emitters)
            {
                if (kv.Value != null && (now - kv.Value.LastVoiceTime) <= SpeakingHoldSeconds)
                {
                    return true;
                }
            }
            return false;
        }

        public void SetLocalKnockedOut(bool knockedOut)
        {
            _localKnockedOut = knockedOut;
            if (knockedOut)
            {
                StopRecordingImmediate();
            }
        }

        public void UpdatePeerPosition(ulong steamId, Vector3 worldPos)
        {
            if (!isActiveAndEnabled || steamId == 0) return;

            var emitter = GetOrCreateEmitter(steamId);
            if (emitter == null || emitter.Root == null) return;

            Vector3 peerHead = worldPos + Vector3.up * PeerHeadHeightOffset;
            emitter.Root.transform.position = peerHead;
            emitter.IsOccluded = CheckWallOcclusion(peerHead);
        }

        private void Update()
        {
            BindTransport();
            UpdateLocalVoiceCapture();
            UpdatePeerEmitters();
        }

        private void BindTransport()
        {
            var transport = SteamCoopTransport.Instance;
            if (ReferenceEquals(transport, _subscribedTransport)) return;

            if (!ReferenceEquals(_subscribedTransport, null))
            {
                StopRecordingImmediate();
                UnbindTransport();
                ClearAllEmitters();
                _sampleRateResolved = false;
            }
            if (transport == null) return;
            _subscribedTransport = transport;
            _subscribedTransport.OnVoicePacketReceived += HandleVoicePacketReceived;
            _subscribedTransport.OnLobbyMembersChanged += HandleLobbyMembersChanged;
        }

        private void UnbindTransport()
        {
            if (ReferenceEquals(_subscribedTransport, null)) return;
            _subscribedTransport.OnVoicePacketReceived -= HandleVoicePacketReceived;
            _subscribedTransport.OnLobbyMembersChanged -= HandleLobbyMembersChanged;
            _subscribedTransport = null;
        }

        private void HandleLobbyMembersChanged(int memberCount)
        {
            var transport = _subscribedTransport;
            if (transport == null || !transport.InSteamLobby || memberCount <= 1)
            {
                StopRecordingImmediate();
                ClearAllEmitters();
                return;
            }

            _staleEmitterKeys.Clear();
            foreach (var kv in _emitters)
            {
                if (!transport.IsOtherLobbyMember(kv.Key))
                {
                    _staleEmitterKeys.Add(kv.Key);
                }
            }

            for (int i = 0; i < _staleEmitterKeys.Count; i++)
            {
                RemoveEmitter(_staleEmitterKeys[i]);
            }
        }

        private void UpdateLocalVoiceCapture()
        {
            var transport = SteamCoopTransport.Instance;
            bool steamReady = transport != null && transport.IsSteamAvailable && transport.InSteamLobby && transport.LobbyMemberCount > 1;

            if (!PushToTalk && GameInput.GetKeyDown(KeyCode.V))
            {
                IsMuted = !IsMuted;
            }

            if (!ReferenceEquals(_captureTailOwner, null))
            {
                if (_captureTailOwner != null && _captureTailOwner == transport && transport.IsSteamAvailable)
                {
                    if (Time.unscaledTime < _nextCaptureAttempt || !DiscardStoppedCapture()) return;
                }
                _captureTailOwner = null;
            }

            bool wantRecord = steamReady && !_localKnockedOut && !IsMuted &&
                              (!PushToTalk || GameInput.GetKey(KeyCode.V));

            if (!wantRecord)
            {
                if (_isRecording)
                {
                    StopRecordingImmediate();
                }
                else
                {
                    IsLocalSpeaking = false;
                    SyncSteamVoiceSpeakingFlag(transport, false);
                }
                return;
            }

            ResolveOptimalSampleRate();

            if (!_isRecording)
            {
                if (Time.unscaledTime < _nextCaptureAttempt) return;
                try
                {
                    SteamUser.StartVoiceRecording();
                    _isRecording = true;
                }
                catch (Exception ex)
                {
                    _nextCaptureAttempt = Time.unscaledTime + CaptureRetrySeconds;
                    Debug.LogWarning($"[SteamProximityVoice] StartVoiceRecording failed: {ex.Message}");
                    return;
                }
            }

            try
            {
                EVoiceResult avail = SteamUser.GetAvailableVoice(out uint compressedBytes);
                if ((avail != EVoiceResult.k_EVoiceResultOK && avail != EVoiceResult.k_EVoiceResultNoData) ||
                    compressedBytes > SteamCoopTransport.MaxVoicePacketBytes)
                {
                    StopRecordingAfterError();
                    return;
                }
                if (avail == EVoiceResult.k_EVoiceResultOK && compressedBytes > 0)
                {
                    if (compressedBytes > _compressedCaptureBuffer.Length)
                    {
                        _compressedCaptureBuffer = new byte[Mathf.Min((int)compressedBytes * 2, SteamCoopTransport.MaxVoicePacketBytes)];
                    }

                    EVoiceResult voiceRes = SteamUser.GetVoice(
                        true,
                        _compressedCaptureBuffer,
                        (uint)_compressedCaptureBuffer.Length,
                        out uint bytesWritten);

                    if (voiceRes != EVoiceResult.k_EVoiceResultOK && voiceRes != EVoiceResult.k_EVoiceResultNoData &&
                        voiceRes != EVoiceResult.k_EVoiceResultBufferTooSmall)
                    {
                        StopRecordingAfterError();
                        return;
                    }
                    if (voiceRes == EVoiceResult.k_EVoiceResultOK && bytesWritten > 0 &&
                        bytesWritten <= _compressedCaptureBuffer.Length && bytesWritten <= SteamCoopTransport.MaxVoicePacketBytes)
                    {
                        // After a failed drain, this first batch can still contain the previous recording.
                        if (_discardRestartBacklog)
                        {
                            _discardRestartBacklog = false;
                            return;
                        }
                        transport.BroadcastVoiceCompressed(_compressedCaptureBuffer, (int)bytesWritten);
                        _lastLocalVoiceTime = Time.unscaledTime;
                        IsLocalSpeaking = true;
                    }
                }
                else _discardRestartBacklog = false; // The SDK confirmed there is no queued audio.
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[SteamProximityVoice] Voice capture error: {ex.Message}");
                StopRecordingAfterError();
                return;
            }

            if (Time.unscaledTime - _lastLocalVoiceTime > SpeakingHoldSeconds)
            {
                IsLocalSpeaking = false;
            }

            SyncSteamVoiceSpeakingFlag(transport, IsLocalSpeaking);
        }

        private void StopRecordingAfterError()
        {
            _nextCaptureAttempt = Time.unscaledTime + CaptureRetrySeconds;
            StopRecordingImmediate();
        }

        private bool DiscardStoppedCapture()
        {
            // StopVoiceRecording keeps a short microphone tail. Never send it after
            // a knockout, mute, PTT release or room change, even on an immediate rejoin.
            try
            {
                if (_retryCaptureStop)
                {
                    SteamUser.StopVoiceRecording();
                    _retryCaptureStop = false;
                }
                EVoiceResult result = SteamUser.GetVoice(true, _compressedCaptureBuffer,
                    (uint)_compressedCaptureBuffer.Length, out _);
                if (result == EVoiceResult.k_EVoiceResultNotRecording)
                {
                    _discardRestartBacklog = false;
                    return true;
                }
                if (result == EVoiceResult.k_EVoiceResultOK || result == EVoiceResult.k_EVoiceResultNoData)
                    return false;
                if (result == EVoiceResult.k_EVoiceResultBufferTooSmall &&
                    SteamUser.GetAvailableVoice(out uint available) == EVoiceResult.k_EVoiceResultOK &&
                    available > _compressedCaptureBuffer.Length && available <= int.MaxValue)
                {
                    // This is the size of the local SDK backlog, not a network packet.
                    _compressedCaptureBuffer = new byte[(int)available];
                    return false;
                }
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[SteamProximityVoice] Voice drain error: {ex.Message}");
            }

            // A failed read (including a buffer that cannot grow) may never report NotRecording.
            _nextCaptureAttempt = Time.unscaledTime + CaptureRetrySeconds;
            _discardRestartBacklog = true;
            return !_retryCaptureStop; // If StopVoiceRecording itself threw, retry the stop first.
        }

        private void StopRecordingImmediate()
        {
            // Stop only against the transport that started this capture; a shut-down API
            // has already released its native recorder and must not be called again.
            var transport = _subscribedTransport;
            bool wasRecording = _isRecording;
            _isRecording = false;
            IsLocalSpeaking = false;
            _lastLocalVoiceTime = -10f;

            if (transport != null && transport.IsSteamAvailable)
            {
                if (wasRecording)
                {
                    _captureTailOwner = transport;
                    _retryCaptureStop = false;
                    try
                    {
                        SteamUser.StopVoiceRecording();
                    }
                    catch
                    {
                        _retryCaptureStop = true;
                        _nextCaptureAttempt = Time.unscaledTime + CaptureRetrySeconds;
                    }
                }
                SyncSteamVoiceSpeakingFlag(transport, false);
            }
            else
            {
                _steamSpeakingFlag = false;
            }
        }

        private void SyncSteamVoiceSpeakingFlag(SteamCoopTransport transport, bool speaking)
        {
            if (_steamSpeakingFlag == speaking) return;
            _steamSpeakingFlag = speaking;

            if (transport == null || !transport.IsSteamAvailable || transport.LocalSteamId == 0) return;
            try
            {
                SteamFriends.SetInGameVoiceSpeaking(new CSteamID(transport.LocalSteamId), speaking);
            }
            catch
            {
                // Best-effort Steam voice ducking flag
            }
        }

        private void HandleVoicePacketReceived(ulong senderSteamId, byte[] compressedData, int length)
        {
            if (!IsCurrentPeer(senderSteamId)) return;
            if (compressedData == null || length <= 0 || length > compressedData.Length ||
                length > SteamCoopTransport.MaxVoicePacketBytes) return;

            ResolveOptimalSampleRate();
            int maxPcmBytes = _sampleRate * RingBufferSeconds * sizeof(short);

            try
            {
                EVoiceResult res = SteamUser.DecompressVoice(
                    compressedData,
                    (uint)length,
                    _decompressedPcmBuffer,
                    (uint)_decompressedPcmBuffer.Length,
                    out uint bytesWritten,
                    (uint)_sampleRate);

                if (res == EVoiceResult.k_EVoiceResultBufferTooSmall &&
                    _decompressedPcmBuffer.Length < maxPcmBytes && bytesWritten <= maxPcmBytes)
                {
                    _decompressedPcmBuffer = new byte[maxPcmBytes];
                    res = SteamUser.DecompressVoice(
                        compressedData,
                        (uint)length,
                        _decompressedPcmBuffer,
                        (uint)_decompressedPcmBuffer.Length,
                        out bytesWritten,
                        (uint)_sampleRate);
                }

                if (res != EVoiceResult.k_EVoiceResultOK || bytesWritten < 2 || (bytesWritten & 1u) != 0 ||
                    bytesWritten > _decompressedPcmBuffer.Length || bytesWritten > maxPcmBytes) return;

                var emitter = GetOrCreateEmitter(senderSteamId);
                if (emitter == null) return;

                WritePcm16ToRingBuffer(emitter, _decompressedPcmBuffer, (int)bytesWritten);
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[SteamProximityVoice] DecompressVoice error: {ex.Message}");
            }
        }

        private void WritePcm16ToRingBuffer(PeerVoiceEmitter emitter, byte[] pcmBytes, int byteCount)
        {
            if (emitter.Clip == null || emitter.Source == null) return;

            int sampleCount = byteCount / 2;
            if (sampleCount <= 0) return;
            if (sampleCount > emitter.RingSamples)
            {
                sampleCount = emitter.RingSamples;
            }

            // Keep the speaking indicator, but do not allocate or queue PCM when muted.
            StudioAudioSystem.EnforceReviewSilence();
            float[] samples = AudioListener.volume > 0f ? new float[sampleCount] : null;
            float peak = 0f;
            for (int i = 0; i < sampleCount; i++)
            {
                int idx = i * 2;
                short pcm16 = (short)(pcmBytes[idx] | (pcmBytes[idx + 1] << 8));
                float sample = pcm16 / 32768f;
                if (samples != null) samples[i] = sample;
                float abs = Mathf.Abs(sample);
                if (abs > peak) peak = abs;
            }

            if (peak > 0.004f)
            {
                emitter.LastVoiceTime = Time.unscaledTime;
            }

            if (samples == null) return;

            int playHead = emitter.Source.isPlaying ? emitter.Source.timeSamples : 0;
            int bufferedAhead = (emitter.WritePos - playHead + emitter.RingSamples) % emitter.RingSamples;
            int jitterLead = Mathf.Max(256, emitter.SampleRate / 12); // ~83ms jitter cushion
            int maxLead = Mathf.Max(jitterLead * 4, emitter.SampleRate / 2); // 0.5s max drift

            if (!emitter.Source.isPlaying || bufferedAhead == 0 || bufferedAhead > maxLead)
            {
                emitter.WritePos = (playHead + jitterLead) % emitter.RingSamples;
            }

            int firstChunk = Mathf.Min(sampleCount, emitter.RingSamples - emitter.WritePos);
            if (firstChunk == sampleCount)
            {
                emitter.Clip.SetData(samples, emitter.WritePos);
            }
            else
            {
                float[] part1 = new float[firstChunk];
                Array.Copy(samples, 0, part1, 0, firstChunk);
                emitter.Clip.SetData(part1, emitter.WritePos);

                int secondChunk = sampleCount - firstChunk;
                float[] part2 = new float[secondChunk];
                Array.Copy(samples, firstChunk, part2, 0, secondChunk);
                emitter.Clip.SetData(part2, 0);
            }

            emitter.WritePos = (emitter.WritePos + sampleCount) % emitter.RingSamples;

            if (!emitter.Source.isPlaying)
            {
                emitter.LastPlayHead = playHead;
                emitter.Source.Play();
            }
        }

        private void UpdatePeerEmitters()
        {
            if (_emitters.Count == 0) return;

            StudioAudioSystem.EnforceReviewSilence();
            bool muted = AudioListener.volume <= 0f;
            float dt = Time.unscaledDeltaTime;
            float smooth = 1f - Mathf.Exp(-10f * Mathf.Clamp(dt, 0.001f, 0.1f));
            float clampedMaxDist = Mathf.Max(3f, MaxHearDistance);

            foreach (var kv in _emitters)
            {
                var emitter = kv.Value;
                if (emitter == null || emitter.Source == null) continue;

                emitter.Source.maxDistance = clampedMaxDist;

                float targetCutoff = emitter.IsOccluded ? OccludedCutoffHz : ClearCutoffHz;
                float targetVolume = emitter.IsOccluded ? OccludedVolumeScale : 1f;

                emitter.CurrentCutoff = Mathf.Lerp(emitter.CurrentCutoff, targetCutoff, smooth);
                emitter.CurrentVolume = Mathf.Lerp(emitter.CurrentVolume, targetVolume, smooth);

                if (emitter.LowPass != null)
                {
                    emitter.LowPass.cutoffFrequency = emitter.CurrentCutoff;
                }
                emitter.Source.volume = emitter.CurrentVolume;

                if (emitter.Source.isPlaying && emitter.Clip != null)
                {
                    if (muted)
                    {
                        // Drop queued speech so it cannot resume when the listener is unmuted.
                        emitter.Source.Stop();
                        emitter.Clip.SetData(new float[emitter.RingSamples], 0);
                        emitter.WritePos = emitter.LastPlayHead = 0;
                    }
                    else ClearPlayedRingSamples(emitter);
                }
            }
        }

        private void ClearPlayedRingSamples(PeerVoiceEmitter emitter)
        {
            int playHead = emitter.Source.timeSamples;
            int played = (playHead - emitter.LastPlayHead + emitter.RingSamples) % emitter.RingSamples;
            if (played <= 0) return;

            // Leave a tiny safety margin behind playHead so we never clear samples currently being mixed
            int clearPos = emitter.LastPlayHead;
            int remaining = Mathf.Min(played, emitter.RingSamples);

            while (remaining > 0)
            {
                int toEnd = emitter.RingSamples - clearPos;
                int chunk = Mathf.Min(remaining, Mathf.Min(toEnd, _zeroClearChunk.Length));
                if (chunk == _zeroClearChunk.Length)
                {
                    emitter.Clip.SetData(_zeroClearChunk, clearPos);
                }
                else
                {
                    emitter.Clip.SetData(new float[chunk], clearPos);
                }
                clearPos = (clearPos + chunk) % emitter.RingSamples;
                remaining -= chunk;
            }

            emitter.LastPlayHead = playHead;
        }

        private bool CheckWallOcclusion(Vector3 peerHead)
        {
            Camera cam = null;
            if (PlayerFPSController.Instance != null && PlayerFPSController.Instance.PlayerCamera != null)
            {
                cam = PlayerFPSController.Instance.PlayerCamera;
            }
            if (cam == null)
            {
                cam = Camera.main;
            }
            if (cam == null) return false;

            Vector3 origin = cam.transform.position;
            Vector3 toPeer = peerHead - origin;
            float dist = toPeer.magnitude;
            if (dist < 0.25f) return false;

            if (!Physics.Linecast(origin, peerHead, out RaycastHit hit, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            {
                return false;
            }

            // If the linecast grazed the local player's own CharacterController, step past it once
            if (IsLocalPlayerCollider(hit.collider))
            {
                Vector3 dir = toPeer / dist;
                Vector3 steppedOrigin = hit.point + dir * 0.12f;
                if (Vector3.Dot(peerHead - steppedOrigin, dir) <= 0.1f)
                {
                    return false;
                }
                return Physics.Linecast(steppedOrigin, peerHead, out _, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            }

            return true;
        }

        private static bool IsLocalPlayerCollider(Collider col)
        {
            if (col == null) return false;
            var localPlayer = PlayerFPSController.Instance;
            if (localPlayer == null) return false;
            return col.transform == localPlayer.transform || col.transform.IsChildOf(localPlayer.transform);
        }

        private bool IsCurrentPeer(ulong steamId)
        {
            return _subscribedTransport != null && _subscribedTransport == SteamCoopTransport.Instance &&
                   _subscribedTransport.IsSteamAvailable && _subscribedTransport.InSteamLobby &&
                   _subscribedTransport.IsOtherLobbyMember(steamId);
        }

        private PeerVoiceEmitter GetOrCreateEmitter(ulong steamId)
        {
            // The edit-mode acoustic preview positions a synthetic peer without opening a lobby.
            if (Application.isPlaying && !IsCurrentPeer(steamId))
            {
                RemoveEmitter(steamId);
                return null;
            }
            if (_emitters.TryGetValue(steamId, out var existing) && existing != null && existing.Root != null)
            {
                return existing;
            }

            RemoveEmitter(steamId);
            if (_emitters.Count >= LanCoopSession.MaxPlayers - 1) return null;
            ResolveOptimalSampleRate();

            var root = new GameObject($"SteamVoice_{steamId}");
            root.transform.SetParent(transform, false);

            var source = root.AddComponent<AudioSource>();
            source.spatialBlend = 1f;
            source.rolloffMode = AudioRolloffMode.Linear;
            source.minDistance = 2.2f;
            source.maxDistance = Mathf.Max(3f, MaxHearDistance);
            source.dopplerLevel = 0f;
            source.loop = true;
            source.playOnAwake = false;
            source.ignoreListenerVolume = false;
            source.volume = 1f;

            var lowPass = root.AddComponent<AudioLowPassFilter>();
            lowPass.cutoffFrequency = ClearCutoffHz;
            lowPass.lowpassResonanceQ = 1f;

            int ringSamples = _sampleRate * RingBufferSeconds;
            var clip = AudioClip.Create($"SteamVoiceStream_{steamId}", ringSamples, 1, _sampleRate, false);
            source.clip = clip;

            var emitter = new PeerVoiceEmitter
            {
                SteamId = steamId,
                Root = root,
                Source = source,
                LowPass = lowPass,
                Clip = clip,
                RingSamples = ringSamples,
                SampleRate = _sampleRate,
                WritePos = 0,
                LastPlayHead = 0,
                LastVoiceTime = -10f,
                CurrentCutoff = ClearCutoffHz,
                CurrentVolume = 1f
            };

            _emitters[steamId] = emitter;
            return emitter;
        }

        internal void RemoveEmitter(ulong steamId)
        {
            if (!_emitters.TryGetValue(steamId, out var emitter)) return;
            _emitters.Remove(steamId);
            ReleaseEmitter(emitter);
        }

        private static void ReleaseEmitter(PeerVoiceEmitter emitter)
        {
            if (emitter == null) return;
            if (emitter.Source != null)
            {
                emitter.Source.Stop();
                emitter.Source.clip = null;
            }
            if (emitter.Clip != null)
            {
                if (Application.isPlaying) Destroy(emitter.Clip);
                else DestroyImmediate(emitter.Clip);
            }
            if (emitter.Root != null)
            {
                if (Application.isPlaying) Destroy(emitter.Root);
                else DestroyImmediate(emitter.Root);
            }
        }

        private void ClearAllEmitters()
        {
            foreach (var emitter in _emitters.Values) ReleaseEmitter(emitter);
            _emitters.Clear();
        }

        private void ResolveOptimalSampleRate()
        {
            if (_sampleRateResolved) return;
            var transport = SteamCoopTransport.Instance;
            if (transport == null || !transport.IsSteamAvailable) return;

            try
            {
                uint optimal = SteamUser.GetVoiceOptimalSampleRate();
                _sampleRate = (optimal >= 11025 && optimal <= 48000) ? (int)optimal : DefaultSampleRate;
                _sampleRateResolved = true;
            }
            catch
            {
                _sampleRate = DefaultSampleRate;
            }
        }
    }
}
