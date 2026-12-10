using HowToVibeCoder.Player;
using UnityEngine;

namespace HowToVibeCoder.Audio
{
    public enum MouthViseme
    {
        Closed = 0,
        Slight = 1,
        Open = 2,
        Round = 3
    }

    /// <summary>
    /// Language-agnostic real-time PCM audio lip-sync for HR Veronika.
    /// Analyzes ANY playing AudioClip via AudioClip.GetData() at 30Hz (280Hz HPF -> RMS energy + ZCR brightness)
    /// to drive her 4 3D head viseme meshes (Closed, Slight, Open, Round) + Blink, plus speech-synced head nods
    /// and Tarot arm gestures across RU, EN, and any future language automatically.
    /// </summary>
    public sealed class VeronikaAudioLipSync : MonoBehaviour
    {
        [Header("Audio Source (auto-binds to StudioAudioSystem.VeronikaVoiceSource if null)")]
        public AudioSource VoiceSource;

        [Header("3D Head Viseme Meshes (all share exact neck pivot)")]
        public GameObject HeadClosed;
        public GameObject HeadBlink;
        public GameObject HeadTalkSlight;
        public GameObject HeadTalkOpen;
        public GameObject HeadTalkRound;

        [Header("Articulated Head & Tarot Arms")]
        public Transform HeadPivot;
        public Transform LeftArmPivot;
        public Transform RightArmPivot;
        public Transform TorsoTransform;

        [Header("Tuning")]
        [Range(15f, 45f)] public float AnalysisHz = 30f;
        [Range(0.02f, 0.12f)] public float MinVisemeHoldSeconds = 0.048f;
        public float HeadNodMaxDegrees = 3.5f;
        public float MaxTrackYawDegrees = 35f;
        public float MaxTrackPitchDegrees = 12f;
        public float HeadTrackMaxDistance = 14f;

        public MouthViseme CurrentViseme { get; private set; } = MouthViseme.Closed;
        public float SpeechEnergy { get; private set; }
        public float SpeechBrightness { get; private set; }
        public bool IsSpeaking { get; private set; }

        private AudioClip _analyzedClip;
        private float _windowsPerSecond;
        private float[] _frameEnergies;
        private float[] _frameBrightness;
        private float _visemeHoldTimer;
        private float _blinkTimer = 2.6f;
        private bool _isBlinking;
        private float _fallbackSpeakTimer;
        private float _gesturePhase;
        private SkinnedMeshRenderer _receptionHead;
        private Mesh _restHeadMesh;
        private Mesh _speechHeadMesh;
        private Vector2 _appliedMouthWeights;

        private Quaternion _headRestLocalRot = Quaternion.identity;
        private Vector3 _headRestLocalPos;
        private Quaternion _leftArmRestLocalRot = Quaternion.identity;
        private Vector3 _leftArmRestLocalPos;
        private Quaternion _rightArmRestLocalRot = Quaternion.identity;
        private Vector3 _rightArmRestLocalPos;
        private Quaternion _torsoRestLocalRot = Quaternion.identity;
        private Vector3 _torsoRestLocalScale = Vector3.one;
        private bool _restCaptured;

        private void Start()
        {
            CaptureRestPoses();
            BindReceptionMouth();
            ApplyVisemeMeshes(MouthViseme.Closed, false);
        }

        private void BindReceptionMouth()
        {
            // The reception model has a skinned head but no facial bones or authored morphs.
            // These masks are in its bind-pose metres, not bounds-relative guesses on arbitrary heads.
            var body = transform.Find("Veronika_AAA_Body");
            if (body == null || HeadTalkSlight != null) return;
            foreach (var renderer in body.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                var mesh = renderer.sharedMesh;
                if (mesh == null || mesh.name != "veronika_BlackwellHead" || !mesh.isReadable ||
                    mesh.vertexCount != 31206 || mesh.blendShapeCount != 0) continue;

                var vertices = mesh.vertices;
                var open = new Vector3[vertices.Length];
                var round = new Vector3[vertices.Length];
                for (int i = 0; i < vertices.Length; i++)
                {
                    Vector3 p = vertices[i];
                    float front = Mathf.InverseLerp(0.100f, 0.125f, p.z);
                    float lips = front * Mathf.SmoothStep(1f, 0f, Mathf.Abs(p.x) / 0.036f);
                    float lower = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(1.525f, 1.516f, p.y))
                        * Mathf.InverseLerp(1.478f, 1.510f, p.y);
                    float rim = Mathf.SmoothStep(1f, 0f, Mathf.Abs(p.y - 1.522f) / 0.019f);
                    open[i] = Vector3.down * (0.008f * lips * lower);
                    round[i] = new Vector3(-p.x * 0.23f, 0f, 0.0035f) * (lips * rim);
                }

                _restHeadMesh = mesh;
                _speechHeadMesh = Instantiate(mesh);
                _speechHeadMesh.AddBlendShapeFrame("SpeechOpen", 100f, open, null, null);
                _speechHeadMesh.AddBlendShapeFrame("SpeechRound", 100f, round, null, null);
                renderer.sharedMesh = _speechHeadMesh;
                _receptionHead = renderer;
                return;
            }
        }

        private void OnDestroy()
        {
            if (_speechHeadMesh == null) return;
            if (_receptionHead != null && _receptionHead.sharedMesh == _speechHeadMesh)
                _receptionHead.sharedMesh = _restHeadMesh;
            Destroy(_speechHeadMesh);
        }

        private void OnDisable()
        {
            ClearClipAnalysis();
            IsSpeaking = false;
            SpeechEnergy = SpeechBrightness = 0f;
            CurrentViseme = MouthViseme.Closed;
            _fallbackSpeakTimer = _visemeHoldTimer = _gesturePhase = 0f;
            _isBlinking = false;
            _blinkTimer = 2.6f;
            ApplyReceptionMouth();

            if (!_restCaptured) return;
            if (gameObject.activeInHierarchy) ApplyVisemeMeshes(CurrentViseme, false);
            if (HeadPivot != null) HeadPivot.SetLocalPositionAndRotation(_headRestLocalPos, _headRestLocalRot);
            if (LeftArmPivot != null) LeftArmPivot.SetLocalPositionAndRotation(_leftArmRestLocalPos, _leftArmRestLocalRot);
            if (RightArmPivot != null) RightArmPivot.SetLocalPositionAndRotation(_rightArmRestLocalPos, _rightArmRestLocalRot);
            if (TorsoTransform != null)
            {
                TorsoTransform.localRotation = _torsoRestLocalRot;
                TorsoTransform.localScale = _torsoRestLocalScale;
            }
        }

        private void ClearClipAnalysis()
        {
            _analyzedClip = null;
            _frameEnergies = null;
            _frameBrightness = null;
        }

        public void CaptureRestPoses()
        {
            if (_restCaptured) return;
            _restCaptured = true;
            if (TorsoTransform == null)
            {
                TorsoTransform = transform.Find("Veronika_Body");
            }
            if (HeadPivot != null)
            {
                _headRestLocalRot = HeadPivot.localRotation;
                _headRestLocalPos = HeadPivot.localPosition;
            }
            if (LeftArmPivot != null)
            {
                _leftArmRestLocalRot = LeftArmPivot.localRotation;
                _leftArmRestLocalPos = LeftArmPivot.localPosition;
            }
            if (RightArmPivot != null)
            {
                _rightArmRestLocalRot = RightArmPivot.localRotation;
                _rightArmRestLocalPos = RightArmPivot.localPosition;
            }
            if (TorsoTransform != null)
            {
                _torsoRestLocalRot = TorsoTransform.localRotation;
                _torsoRestLocalScale = TorsoTransform.localScale;
            }
        }

        /// <summary>
        /// Triggers procedural syllable fallback animation if speaking subtitle without a WAV clip.
        /// </summary>
        public void TriggerFallbackSpeech(float durationSeconds)
        {
            if (isActiveAndEnabled) _fallbackSpeakTimer = Mathf.Max(_fallbackSpeakTimer, durationSeconds);
        }

        private void Update()
        {
            if (VoiceSource == null && StudioAudioSystem.Instance != null)
            {
                VoiceSource = StudioAudioSystem.Instance.VeronikaVoiceSource;
            }

            float dt = Time.deltaTime;
            UpdateBlink(dt);
            _fallbackSpeakTimer = Mathf.Max(0f, _fallbackSpeakTimer - dt);

            var clip = VoiceSource != null ? VoiceSource.clip : null;
            // A paused source keeps its clip; a stopped or destroyed source must not pin its PCM analysis.
            if (clip == null) ClearClipAnalysis();
            if (clip != null && VoiceSource.isPlaying)
            {
                _fallbackSpeakTimer = 0f;
                if (_analyzedClip != clip)
                {
                    AnalyzeClipPcm(clip);
                }

                IsSpeaking = true;
                EvaluateAnalyzedFrame(VoiceSource.time, dt);
            }
            else if (_fallbackSpeakTimer > 0f)
            {
                IsSpeaking = true;
                EvaluateFallbackOscillator(dt);
            }
            else
            {
                IsSpeaking = false;
                SpeechEnergy = Mathf.MoveTowards(SpeechEnergy, 0f, dt * 8f);
                SpeechBrightness = Mathf.MoveTowards(SpeechBrightness, 0f, dt * 8f);
                SetVisemeHysteresis(MouthViseme.Closed, dt);
            }

            ApplyVisemeMeshes(CurrentViseme, _isBlinking && CurrentViseme == MouthViseme.Closed);
            ApplyReceptionMouth();
            ApplySpeechMotion(dt);
        }

        private void ApplyReceptionMouth()
        {
            if (_receptionHead == null || _receptionHead.sharedMesh != _speechHeadMesh) return;
            float opening = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.09f, 0.85f, SpeechEnergy));
            float rounded = Mathf.SmoothStep(1f, 0f, Mathf.InverseLerp(0.24f, 0.44f, SpeechBrightness));
            var weights = new Vector2(100f * opening * (1f - 0.35f * rounded), 100f * opening * rounded);
            if (weights.Equals(_appliedMouthWeights)) return;
            _appliedMouthWeights = weights;
            _receptionHead.SetBlendShapeWeight(0, weights.x);
            _receptionHead.SetBlendShapeWeight(1, weights.y);
        }

        private void UpdateBlink(float dt)
        {
            _blinkTimer -= dt;
            if (_isBlinking)
            {
                if (_blinkTimer <= 0f)
                {
                    _isBlinking = false;
                    _blinkTimer = UnityEngine.Random.Range(2.4f, 5.2f);
                }
            }
            else if (_blinkTimer <= 0f)
            {
                _isBlinking = true;
                _blinkTimer = 0.13f;
            }
        }

        /// <summary>
        /// Pre-analyzes any AudioClip's raw PCM waveform via AudioClip.GetData():
        /// 280Hz 2-stage high-pass filter -> 30Hz windows -> adaptive noise-floor-gated perceptual energy
        /// + voiced-normalized zero-crossing brightness (distinguishes rounded O/U vowels from bright open/slight vowels).
        /// </summary>
        private void AnalyzeClipPcm(AudioClip clip)
        {
            _analyzedClip = clip;
            if (clip == null || clip.samples <= 0)
            {
                _frameEnergies = null;
                _frameBrightness = null;
                return;
            }

            int channels = Mathf.Max(1, clip.channels);
            int sampleRate = clip.frequency;
            int totalFrames = clip.samples;
            // Read clip PCM, not listener output: muted dialogue still animates.
            float[] interleaved = new float[totalFrames * channels];
            if (!clip.GetData(interleaved, 0))
            {
                _frameEnergies = null;
                _frameBrightness = null;
                return;
            }

            float rc = 1f / (2f * Mathf.PI * 280f);
            float dtSample = 1f / sampleRate;
            float alpha = rc / (rc + dtSample);

            float previousSample = 0f, previousHp1 = 0f, previousHp2 = 0f;

            int hop = Mathf.Max(1, Mathf.RoundToInt(sampleRate / Mathf.Clamp(AnalysisHz, 15f, 45f)));
            _windowsPerSecond = (float)sampleRate / hop;
            int winCount = Mathf.Max(1, (totalFrames + hop - 1) / hop);
            _frameEnergies = new float[winCount];
            _frameBrightness = new float[winCount];

            float peakRms = 0.0001f;
            float minRms = float.MaxValue;

            for (int w = 0; w < winCount; w++)
            {
                int start = w * hop;
                int end = Mathf.Min(totalFrames, start + hop);
                int count = Mathf.Max(1, end - start);

                double sumSq = 0.0;
                int crossings = 0;
                for (int i = start; i < end; i++)
                {
                    float sample = 0f;
                    int idx = i * channels;
                    for (int c = 0; c < channels; c++) sample += interleaved[idx + c];
                    sample /= channels;

                    float hp1 = alpha * (previousHp1 + sample - previousSample);
                    float hp2 = alpha * (previousHp2 + hp1 - previousHp1);
                    sumSq += hp2 * hp2;
                    if (i > start && (hp2 < 0f) != (previousHp2 < 0f)) crossings++;
                    previousSample = sample;
                    previousHp1 = hp1;
                    previousHp2 = hp2;
                }

                float rms = Mathf.Sqrt((float)(sumSq / count));
                float zcr = crossings / (float)count;
                _frameEnergies[w] = rms;
                // Normalize ZCR brightness into 0..1 across typical speech range (0.04 .. 0.34)
                _frameBrightness[w] = Mathf.Clamp01((zcr - 0.04f) / 0.30f);

                if (rms > peakRms) peakRms = rms;
                if (rms < minRms) minRms = rms;
            }

            // A one-window utterance has no separate quiet window to estimate its noise floor.
            float floor = winCount == 1 ? 0.001f : minRms + (peakRms - minRms) * 0.08f;
            float span = Mathf.Max(0.0005f, peakRms - floor);

            for (int w = 0; w < winCount; w++)
            {
                float norm = Mathf.Clamp01((_frameEnergies[w] - floor) / span);
                _frameEnergies[w] = Mathf.Pow(norm, 0.72f);
            }
        }

        private void EvaluateAnalyzedFrame(float playbackTime, float dt)
        {
            if (_frameEnergies == null || _frameEnergies.Length == 0)
            {
                EvaluateFallbackOscillator(dt);
                return;
            }

            // Each measurement represents the centre of its PCM window.
            float frame = Mathf.Clamp(playbackTime * _windowsPerSecond - 0.5f, 0f, _frameEnergies.Length - 1);
            int idx = Mathf.FloorToInt(frame);
            int next = Mathf.Min(idx + 1, _frameEnergies.Length - 1);
            float e = Mathf.Lerp(_frameEnergies[idx], _frameEnergies[next], frame - idx);
            float b = Mathf.Lerp(_frameBrightness[idx], _frameBrightness[next], frame - idx);

            // Catch syllable attacks quickly, but bridge short dips within a vowel.
            float energyRate = e > SpeechEnergy ? 60f : 32f;
            SpeechEnergy = Mathf.Lerp(SpeechEnergy, e, 1f - Mathf.Exp(-energyRate * dt));
            SpeechBrightness = Mathf.Lerp(SpeechBrightness, b, 1f - Mathf.Exp(-42f * dt));

            MouthViseme desired;
            bool darkVowel = SpeechBrightness < (CurrentViseme == MouthViseme.Round ? 0.39f : 0.31f);
            if (SpeechEnergy < (CurrentViseme == MouthViseme.Closed ? 0.17f : 0.11f))
            {
                desired = MouthViseme.Closed;
            }
            else if (!darkVowel && SpeechEnergy > (CurrentViseme == MouthViseme.Open ? 0.49f : 0.57f))
            {
                desired = MouthViseme.Open;
            }
            else if (darkVowel && SpeechEnergy > (CurrentViseme == MouthViseme.Round ? 0.25f : 0.32f))
            {
                desired = MouthViseme.Round;
            }
            else
            {
                desired = MouthViseme.Slight;
            }

            SetVisemeHysteresis(desired, dt);
        }

        private void EvaluateFallbackOscillator(float dt)
        {
            float t = Time.time;
            float wave = 0.5f + 0.5f * Mathf.Sin(t * 21f) * Mathf.Cos(t * 7.3f);
            SpeechEnergy = Mathf.Lerp(SpeechEnergy, wave * 0.85f, dt * 16f);
            SpeechBrightness = 0.5f + 0.5f * Mathf.Sin(t * 9.1f);

            MouthViseme desired = SpeechEnergy < 0.22f
                ? MouthViseme.Closed
                : SpeechEnergy > 0.62f
                    ? MouthViseme.Open
                    : SpeechBrightness < 0.42f ? MouthViseme.Round : MouthViseme.Slight;

            SetVisemeHysteresis(desired, dt);
        }

        private void SetVisemeHysteresis(MouthViseme desired, float dt)
        {
            _visemeHoldTimer = Mathf.Max(0f, _visemeHoldTimer - dt);
            if (desired == CurrentViseme || _visemeHoldTimer > 0f) return;

            // The split rig has discrete heads: pass through the small opening on large jaw changes.
            bool bridge = CurrentViseme != MouthViseme.Slight && desired != MouthViseme.Slight
                && (desired == MouthViseme.Closed || CurrentViseme == MouthViseme.Closed);
            CurrentViseme = bridge ? MouthViseme.Slight : desired;
            _visemeHoldTimer = bridge ? MinVisemeHoldSeconds * 0.5f
                : desired == MouthViseme.Closed ? 0f : MinVisemeHoldSeconds;
        }

        private void ApplyVisemeMeshes(MouthViseme viseme, bool blink)
        {
            if (HeadClosed != null) HeadClosed.SetActive(!blink && viseme == MouthViseme.Closed);
            if (HeadBlink != null) HeadBlink.SetActive(blink);
            if (HeadTalkSlight != null) HeadTalkSlight.SetActive(!blink && viseme == MouthViseme.Slight);
            if (HeadTalkOpen != null) HeadTalkOpen.SetActive(!blink && viseme == MouthViseme.Open);
            if (HeadTalkRound != null) HeadTalkRound.SetActive(!blink && viseme == MouthViseme.Round);
        }

        private void ApplySpeechMotion(float dt)
        {
            CaptureRestPoses();
            _gesturePhase += dt * (IsSpeaking ? 3.8f : 1.1f);
            float e = SpeechEnergy;
            float t = Time.time;

            // Gentle, organic breathing cycle (~17 breaths/min) shared across torso, shoulders, and neck
            float breath = (Mathf.Sin(t * 1.85f) + 0.22f * Mathf.Sin(t * 3.7f - 0.55f)) * 0.82f;
            float breathYScaleDelta = breath * 0.0075f;

            if (TorsoTransform != null)
            {
                TorsoTransform.localScale = new Vector3(
                    _torsoRestLocalScale.x * (1f + breath * 0.0055f),
                    _torsoRestLocalScale.y * (1f + breathYScaleDelta),
                    _torsoRestLocalScale.z * (1f + breath * 0.0095f));
                Quaternion targetTorso = _torsoRestLocalRot * Quaternion.Euler(breath * 0.75f, 0f, Mathf.Sin(t * 0.68f) * 0.55f);
                TorsoTransform.localRotation = Quaternion.Slerp(TorsoTransform.localRotation, targetTorso, 1f - Mathf.Exp(-6f * dt));
            }

            if (HeadPivot != null)
            {
                float headBreathLift = _headRestLocalPos.y * breathYScaleDelta;
                HeadPivot.localPosition = _headRestLocalPos + new Vector3(0f, headBreathLift, 0f);

                float trackYaw = 0f;
                float trackPitch = 0f;
                float trackWeight = 0f;

                var player = PlayerFPSController.Instance;
                if (player != null && HeadPivot.parent != null)
                {
                    Vector3 targetWorld = player.PlayerCamera != null
                        ? player.PlayerCamera.transform.position
                        : player.transform.position + Vector3.up * 1.62f;

                    Vector3 localTarget = HeadPivot.parent.InverseTransformPoint(targetWorld);
                    Vector3 localDir = localTarget - _headRestLocalPos;
                    float dist = localDir.magnitude;

                    if (localDir.z > 0.25f && dist < HeadTrackMaxDistance)
                    {
                        trackWeight = Mathf.Clamp01(1f - Mathf.Max(0f, dist - (HeadTrackMaxDistance * 0.65f)) / (HeadTrackMaxDistance * 0.35f));
                        float rawYaw = Mathf.Atan2(localDir.x, localDir.z) * Mathf.Rad2Deg;
                        float horiz = Mathf.Sqrt(localDir.x * localDir.x + localDir.z * localDir.z);
                        float rawPitch = -Mathf.Atan2(localDir.y, Mathf.Max(0.15f, horiz)) * Mathf.Rad2Deg;
                        trackYaw = Mathf.Clamp(rawYaw, -MaxTrackYawDegrees, MaxTrackYawDegrees) * trackWeight;
                        trackPitch = Mathf.Clamp(rawPitch, -MaxTrackPitchDegrees, MaxTrackPitchDegrees) * trackWeight;
                    }
                }

                float speechPitch = Mathf.Sin(_gesturePhase * 1.4f) * HeadNodMaxDegrees * e;
                float speechRoll = Mathf.Cos(_gesturePhase * 0.9f) * (HeadNodMaxDegrees * 0.7f) * e;
                float idleYaw = Mathf.Sin(t * 0.65f) * 2.5f * (1f - trackWeight * 0.75f);
                float breathPitch = breath * 0.8f;

                Quaternion target = _headRestLocalRot * Quaternion.Euler(
                    Mathf.Clamp(trackPitch + speechPitch + breathPitch, -MaxTrackPitchDegrees - 4f, MaxTrackPitchDegrees + 4f),
                    Mathf.Clamp(trackYaw + idleYaw, -MaxTrackYawDegrees - 3f, MaxTrackYawDegrees + 3f),
                    speechRoll);
                HeadPivot.localRotation = Quaternion.Slerp(HeadPivot.localRotation, target, 1f - Mathf.Exp(-7.5f * dt));
            }

            if (LeftArmPivot != null)
            {
                float shoulderBreathLift = _leftArmRestLocalPos.y * breathYScaleDelta;
                LeftArmPivot.localPosition = _leftArmRestLocalPos + new Vector3(0f, shoulderBreathLift, 0f);
                float lift = Mathf.Sin(_gesturePhase) * 7.5f * e + Mathf.Sin(t * 1.3f) * 1.2f + breath * 1.1f;
                Quaternion target = _leftArmRestLocalRot * Quaternion.Euler(-lift, 0f, lift * 0.35f + breath * 0.9f);
                LeftArmPivot.localRotation = Quaternion.Slerp(LeftArmPivot.localRotation, target, 1f - Mathf.Exp(-8f * dt));
            }

            if (RightArmPivot != null)
            {
                float shoulderBreathLift = _rightArmRestLocalPos.y * breathYScaleDelta;
                RightArmPivot.localPosition = _rightArmRestLocalPos + new Vector3(0f, shoulderBreathLift, 0f);
                float lift = Mathf.Cos(_gesturePhase * 1.15f) * 8.5f * e + Mathf.Cos(t * 1.1f) * 1.4f + breath * 1.1f;
                Quaternion target = _rightArmRestLocalRot * Quaternion.Euler(-lift, 0f, -lift * 0.35f - breath * 0.9f);
                RightArmPivot.localRotation = Quaternion.Slerp(RightArmPivot.localRotation, target, 1f - Mathf.Exp(-8f * dt));
            }
        }
    }
}
