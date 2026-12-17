using System;
using System.Collections.Generic;
using System.IO;
using HowToVibeCoder.Core;
using PlayerPrefs = HowToVibeCoder.Core.GameProfile;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace HowToVibeCoder.Audio
{
    public enum MusicTrack
    {
        None,
        MainMenu,
        Office90s,
        BossFight
    }

    /// <summary>
    /// Persistent tower audio:
    /// - Auto-discovers VO language folders (ru, en, and any future locale) under StreamingAssets/Audio/VO/<lang>/ or Resources/Audio/VO/<lang>/
    /// - Decodes 16-bit PCM WAVs synchronously on demand for zero-latency studio voice playback
    /// - Crossfades menu, department themes and phased boss music with automatic voice ducking
    /// - Routes HR Veronika voice lines through dedicated VeronikaVoiceSource for real-time PCM lip-sync.
    /// </summary>
    public sealed partial class StudioAudioSystem : MonoBehaviour
    {
        public static StudioAudioSystem Instance { get; private set; }

        private static bool _silentReview;
        private static float _firstUnexpectedReviewVolume;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ConfigureReviewAudio()
        {
            _silentReview = Application.isBatchMode || Environment.GetEnvironmentVariable("HTVC_AGENT_REVIEW") == "1";
            _firstUnexpectedReviewVolume = 0f;
            if (_silentReview) AudioListener.volume = 0f;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void CheckReviewAudioBeforeSceneLoad() => EnforceReviewSilence();

        // Keep the first violation for both QA receipts even if the audio owner observes it first.
        // Never pause the listener: regression checks need the actual DSP and source clocks.
        internal static float EnforceReviewSilence()
        {
            float volume = AudioListener.volume;
            if (_silentReview && volume != 0f)
            {
                AudioListener.volume = 0f;
                if (_firstUnexpectedReviewVolume == 0f) _firstUnexpectedReviewVolume = volume;
                volume = 0f;
            }
            if (Instance != null) Instance.SetStudioMuted(volume == 0f && !Instance.RoutingReview);
            return _firstUnexpectedReviewVolume;
        }

        [Header("Mixer Volumes (0..1)")]
        [Range(0f, 1f)] public float MasterVolume = 0.82f;
        [Range(0f, 1f)] public float MusicVolume = 0.55f;
        [Range(0f, 1f)] public float SfxVolume = 0.85f;
        [Range(0f, 1f)] public float VoiceVolume = 0.85f;
        private const float SfxOutputBoost = 1.42f;

        private AudioSource _musicSourceA;
        private AudioSource _musicSourceB;
        private AudioSource[] _musicSources;
        private readonly float[] _musicGains = new float[3];
        private readonly float[] _fadeStartGains = new float[3];
        private readonly float[] _musicTrackGains = { 1f, 1f, 1f };
        private int _activeMusicSource = -1;
        private float _outsideCabin = 1f;
        private float _crossfadeT = 1f;
        private const float CrossfadeDuration = 1.25f;
        private const float MainMenuMusicGain = 0.25f;

        private AudioSource _veronikaVoiceSource;
        private AudioSource _narrationVoiceSource;
        private bool _bossVoiceActive;
        private const int GameplaySfx2DSlots = 16;
        // The extra slot keeps menu clicks usable even when every gameplay voice is paused.
        private const int Sfx2DPoolSize = GameplaySfx2DSlots + 1;
        private AudioSource[] _sfx2DPool;
        private readonly float[] _sfx2DScales = new float[Sfx2DPoolSize];
        private int _sfx2DNextIndex;
        private readonly int[] _receiptFrames = new int[GameplaySfx2DSlots];
        private readonly HashSet<AudioSource> _pausedSources = new HashSet<AudioSource>();
        private bool _gameplayPaused;
        private bool _initialized;
        private static bool _creatingPersistentOwner;
        private readonly List<AudioSource> _studioSources = new List<AudioSource>();
        private bool _studioMuted;
        private AudioSource[] _ambientSources;
        private readonly float[] _ambientGains = new float[2];
        private int _activeAmbientSource;
        private int _ambientFloor;
        private AudioSource[] _sfx3DPool;
        private readonly float[] _sfx3DScales = new float[Sfx3DPoolSize];
        private int _sfx3DNextIndex;
        private const int Sfx3DPoolSize = 12;

        private readonly Dictionary<string, AudioClip> _sfxCache = new Dictionary<string, AudioClip>(StringComparer.OrdinalIgnoreCase);
        private readonly HashSet<string> _reportedMissingSfx = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, AudioClip[]> _weaponSfxTakes = new Dictionary<string, AudioClip[]>(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, int> _lastWeaponSfxTake = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, AudioClip> _musicCache = new Dictionary<string, AudioClip>(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, Dictionary<string, AudioClip>> _voCacheByLang = new Dictionary<string, Dictionary<string, AudioClip>>(StringComparer.OrdinalIgnoreCase);
        private readonly List<string> _discoveredVoLanguages = new List<string>();
        private readonly List<AudioClip> _decodedClips = new List<AudioClip>();

        private MusicTrack _currentTrack = MusicTrack.None;
        private float _musicDuckFactor = 1f;

        public AudioSource VeronikaVoiceSource => _veronikaVoiceSource;
        public AudioSource NarrationVoiceSource => _narrationVoiceSource;
        public IReadOnlyList<string> DiscoveredVoLanguages => _discoveredVoLanguages;
        public bool IsVeronikaPlaying => _veronikaVoiceSource != null && _veronikaVoiceSource.isPlaying;
        public bool IsComicNarrationPlaying => _narrationVoiceSource != null && _narrationVoiceSource.isPlaying;

        private void Awake()
        {
            if (_initialized) return;
            if (Instance != null && Instance != this)
            {
                // Scene builders put this component on a shared Systems object.
                // Never destroy or persist that object and its other managers.
                Destroy(this);
                return;
            }
            if (Application.isPlaying && !_creatingPersistentOwner)
            {
                var owner = new GameObject("StudioAudioPersistent");
                try
                {
                    _creatingPersistentOwner = true;
                    owner.AddComponent<StudioAudioSystem>();
                }
                finally { _creatingPersistentOwner = false; }
                Destroy(this);
                return;
            }
            _initialized = true;
            Instance = this;
            EnforceReviewSilence();
            if (Application.isPlaying) DontDestroyOnLoad(gameObject);
            LoadVolumePrefs();
            CreateAudioSources();
            DiscoverVoLanguages();
            LocalizationDB.OnLanguageChanged += HandleLanguageChanged;
            SceneManager.sceneLoaded += HandleSceneLoaded;
        }

        private void OnDestroy()
        {
            if (!_initialized) return;
            StopReviewMix();
            _initialized = false;
            LocalizationDB.OnLanguageChanged -= HandleLanguageChanged;
            SceneManager.sceneLoaded -= HandleSceneLoaded;
            if (Instance == this) Instance = null;
            // Only disk-decoded WAVs belong to this owner. Registry and Resources clips are shared.
            foreach (var clip in _decodedClips) ReleaseDecodedClip(clip);
            _decodedClips.Clear();
        }

        private void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            EnforceReviewSilence();
            if (mode == LoadSceneMode.Additive) return;
            EndIncident();
            LeaveOffice();
            // The outgoing decks stay alive through the ride. Bind the new floor under the cabin fade.
            StopSource(_veronikaVoiceSource);
            StopSource(_narrationVoiceSource);
            foreach (var source in _sfx2DPool) StopSource(source);
            foreach (var source in _sfx3DPool) StopSource(source);
            _pausedSources.Clear();
            _gameplayPaused = false;
        }

        private static float Unit(float value, float fallback)
        {
            return float.IsNaN(value) || float.IsInfinity(value) ? fallback : Mathf.Clamp01(value);
        }

        private static float SafePitch(float pitch)
        {
            return float.IsNaN(pitch) || float.IsInfinity(pitch) ? 1f : Mathf.Clamp(pitch, 0.5f, 2f);
        }

        private void NormalizeVolumes()
        {
            MasterVolume = Unit(MasterVolume, 0.82f);
            MusicVolume = Unit(MusicVolume, 0.55f);
            SfxVolume = Unit(SfxVolume, 0.85f);
            VoiceVolume = Unit(VoiceVolume, 0.85f);
        }

        private bool ShouldPauseGameplay()
        {
            var state = GameStateManager.Instance;
            return state != null && (state.CurrentScreen == GameScreen.Pause ||
                (state.CurrentScreen == GameScreen.Settings && state.HasStartedShift));
        }

        private void PauseSource(AudioSource source)
        {
            if (source != null && source.isPlaying && _pausedSources.Add(source)) source.Pause();
        }

        // -audibleAudit redirects the standalone review mix to AudioRenderer.
        // Never change the master listener. Only studio sources enter the
        // recorder, and only while Unity has taken over the output device.
        private bool _toRecorder;
        private bool _changedDevice, _mixTail;

        internal bool StartReviewMix()
        {
            if (!_initialized || !_silentReview || !GameProfile.IsCampaignAudit || !GameProfile.ReviewRequested ||
                _toRecorder || EnforceReviewSilence() != 0f || AudioListener.pause ||
                Array.IndexOf(Environment.GetCommandLineArgs(), "-audibleAudit") < 0 ||
                Array.IndexOf(Environment.GetCommandLineArgs(), "-reviewF1Entry") < 0) return false;
            if (!AudioRenderer.Start()) return false;
            _toRecorder = true;
            _changedDevice = _mixTail = false;
            AudioSettings.OnAudioConfigurationChanged += ReviewDeviceChanged;
            SetStudioMuted(false);
            return true;
        }

        private void ReviewDeviceChanged(bool changed)
        {
            _changedDevice = true;
            SetStudioMuted(true);
        }

        internal bool RecordingReview => _toRecorder && !_changedDevice;
        private bool RoutingReview => RecordingReview && !_mixTail;

        internal void QuietReviewMix()
        {
            if (!_toRecorder) return;
            _mixTail = true;
            SetStudioMuted(true);
        }

        internal bool StopReviewMix()
        {
            if (!_toRecorder) return true;
            _toRecorder = false;
            SetStudioMuted(true);
            AudioSettings.OnAudioConfigurationChanged -= ReviewDeviceChanged;
            return AudioRenderer.Stop() && !_changedDevice;
        }

        private void SetStudioMuted(bool muted)
        {
            if (_studioMuted == muted) return;
            _studioMuted = muted;
            // Silence inputs to the mix without interrupting VO timing, fades or pooled one-shot cleanup.
            foreach (var source in _studioSources)
            {
                if (!source) continue;
                if (muted) source.mute = true;
                source.ignoreListenerVolume = !muted && RoutingReview;
                if (!muted) source.mute = false;
            }
        }

        private static void PlaySource(AudioSource source)
        {
            EnforceReviewSilence();
            source.Play();
        }

        private static void ResumeSource(AudioSource source)
        {
            EnforceReviewSilence();
            if (source.clip != null) source.UnPause();
        }

        private void StopSource(AudioSource source)
        {
            if (source == null) return;
            if (source == _narrationVoiceSource) _bossVoiceActive = false;
            _pausedSources.Remove(source);
            source.Stop();
            source.clip = null;
        }

        private bool OneShotFinished(AudioSource source)
        {
            // Both gameplay pause and listener pause can report isPlaying == false
            // while the source still owns a resumable clip.
            if (source.isPlaying) return false;
            var loadState = source.clip.loadState;
            return loadState == AudioDataLoadState.Failed ||
                (loadState != AudioDataLoadState.Loading && !AudioListener.pause && !_pausedSources.Contains(source));
        }

        private void UpdateOneShot(AudioSource source, float volume)
        {
            if (source == null || source.clip == null) return;
            if (OneShotFinished(source))
            {
                StopSource(source);
                return;
            }
            source.volume = Mathf.Clamp01(volume);
        }

        private void ApplyGameplayPause(bool paused)
        {
            if (_gameplayPaused == paused) return;
            _gameplayPaused = paused;
            if (paused)
            {
                if (_details != null)
                    foreach (var detail in _details) detail.Pause(this);
                foreach (var key in _keystrokes) PauseSource(key);
                PauseSource(_p1Relay);
                for (int i = 0; i < _runningBlowers; i++) PauseSource(_blowers[i]);
                PauseSource(_veronikaVoiceSource);
                PauseSource(_narrationVoiceSource);
                foreach (var source in _sfx2DPool) PauseSource(source);
                foreach (var source in _sfx3DPool) PauseSource(source);
            }
            else
            {
                foreach (var source in _pausedSources) if (source != null) ResumeSource(source);
                _pausedSources.Clear();
            }
        }

        private void Update()
        {
            if (!_initialized) return;
            EnforceReviewSilence();
            NormalizeVolumes();
            ApplyGameplayPause(ShouldPauseGameplay());
            if (GameStateManager.Instance && GameStateManager.Instance.CurrentScreen == GameScreen.Playing &&
                (_currentTrack == MusicTrack.Office90s || _currentTrack == MusicTrack.BossFight) &&
                _musicFloor != MusicFloor(_currentTrack))
                PlayMusic(_currentTrack);
            if (_crossfadeT < 1f)
            {
                _crossfadeT = Mathf.Min(1f, _crossfadeT + HowToVibeCoder.Core.GameStateManager.UnscaledStep / CrossfadeDuration);
            }

            bool voiceActive = IsVeronikaPlaying || IsComicNarrationPlaying;
            var state = GameStateManager.Instance;
            bool paused = state != null && (state.CurrentScreen == GameScreen.Pause ||
                (state.CurrentScreen == GameScreen.Settings && state.HasStartedShift));
            float targetDuck = voiceActive ? 0.36f : paused ? 0.5f : 1f;
            _musicDuckFactor = Mathf.MoveTowards(_musicDuckFactor, targetDuck, HowToVibeCoder.Core.GameStateManager.UnscaledStep * 3.2f);

            _outsideCabin = Mathf.MoveTowards(_outsideCabin, CampaignLiftTransition.IsActive ? 0f : 1f,
                GameStateManager.UnscaledStep / .75f);
            float targetMusicVol = IncidentMix(state, MasterVolume * MusicVolume * _musicDuckFactor * _outsideCabin);
            float fade = Mathf.SmoothStep(0f, 1f, _crossfadeT);
            for (int i = 0; _musicSources != null && i < _musicSources.Length; i++)
            {
                var source = _musicSources[i];
                if (source == null) continue;
                _musicGains[i] = Mathf.Lerp(_fadeStartGains[i], i == _activeMusicSource ? 1f : 0f, fade);
                float gain = targetMusicVol * _musicGains[i] * _musicTrackGains[i];
                if (_battle[i] != null && _battle[i].Running)
                    _battle[i].Mix(source, gain, _musicFloor, i == _activeMusicSource);
                else source.volume = gain;
                if (_crossfadeT >= 1f && i != _activeMusicSource && source.clip) ReleaseDeck(i);
            }

            UpdateOneShot(_veronikaVoiceSource, MasterVolume * VoiceVolume);
            UpdateOneShot(_narrationVoiceSource, MasterVolume * VoiceVolume);
            float sfxGain = MasterVolume * SfxVolume * SfxOutputBoost;
            for (int i = 0; _sfx2DPool != null && i < _sfx2DPool.Length; i++)
                UpdateOneShot(_sfx2DPool[i], sfxGain * _sfx2DScales[i]);
            for (int i = 0; _sfx3DPool != null && i < _sfx3DPool.Length; i++)
                UpdateOneShot(_sfx3DPool[i], sfxGain * _sfx3DScales[i]);

            UpdateOfficeAmbient();
            MixOffice(state);
        }

        private void UpdateOfficeAmbient()
        {
            if (_ambientSources == null) return;
            var state = GameStateManager.Instance;
            bool playing = state != null && state.CurrentScreen == GameScreen.Playing;
            bool travelling = CampaignLiftTransition.IsActive;
            int floor = state != null ? Mathf.Clamp(state.CurrentFloor, 1, 4) : 1;
            if (playing && floor != _ambientFloor)
            {
                string clipName = floor switch
                {
                    2 => "department_design_ambient",
                    3 => "department_gpu_ambient",
                    4 => "department_security_ambient",
                    _ => "office_ambient_loop"
                };
                var clip = LoadSfxClip(clipName);
                if (clip != null)
                {
                    _activeAmbientSource = 1 - _activeAmbientSource;
                    var source = _ambientSources[_activeAmbientSource];
                    source.Stop();
                    source.clip = clip;
                    source.volume = 0f;
                    PlaySource(source);
                    _ambientFloor = floor;
                }
            }
            for (int i = 0; i < _ambientSources.Length; i++)
            {
                var source = _ambientSources[i];
                float target = (playing || travelling) && i == _activeAmbientSource ? 1f : 0f;
                _ambientGains[i] = Mathf.MoveTowards(_ambientGains[i], target, GameStateManager.UnscaledStep / 1.8f);
                source.volume = MasterVolume * SfxVolume * 0.22f * _ambientGains[i] * _outsideCabin;
                if (target > 0f && source.clip != null && !source.isPlaying) ResumeSource(source);
                if (target <= 0f && _ambientGains[i] <= 0f && source.isPlaying) source.Pause();
            }
        }

        private void CreateAudioSources()
        {
            _musicSourceA = CreateSource("Music_A", loop: true, spatial: false);
            _musicSourceB = CreateSource("Music_B", loop: true, spatial: false);
            _musicSources = new[] { _musicSourceA, _musicSourceB, CreateSource("Music_C", loop: true, spatial: false) };
            foreach (var source in _musicSources)
            {
                source.priority = 48;
                source.volume = 0f;
            }
            _veronikaVoiceSource = CreateSource("VO_Veronika", loop: false, spatial: false);
            _narrationVoiceSource = CreateSource("VO_Narration", loop: false, spatial: false);
            _sfx2DPool = new AudioSource[Sfx2DPoolSize];
            for (int i = 0; i < Sfx2DPoolSize; i++)
                _sfx2DPool[i] = CreateSource($"SFX_2D_{i}", loop: false, spatial: false);
            _ambientSources = new[] { CreateSource("Ambient_A", loop: true, spatial: false), CreateSource("Ambient_B", loop: true, spatial: false) };
            foreach (var source in _ambientSources) source.volume = 0f;

            _sfx3DPool = new AudioSource[Sfx3DPoolSize];
            for (int i = 0; i < Sfx3DPoolSize; i++)
            {
                var src = CreateSource($"SFX_3D_{i}", loop: false, spatial: true);
                src.rolloffMode = AudioRolloffMode.Logarithmic;
                src.minDistance = 2.5f;
                src.maxDistance = 22f;
                src.dopplerLevel = 0f;
                _sfx3DPool[i] = src;
            }
        }

        private AudioSource CreateSource(string label, bool loop, bool spatial)
        {
            var go = new GameObject(label);
            go.transform.SetParent(transform, false);
            var src = go.AddComponent<AudioSource>();
            src.playOnAwake = false;
            src.ignoreListenerVolume = RoutingReview && !_studioMuted;
            src.mute = _studioMuted;
            _studioSources.Add(src);
            src.loop = loop;
            src.spatialBlend = spatial ? 1f : 0f;
            return src;
        }

        private void LoadVolumePrefs()
        {
            MasterVolume = PlayerPrefs.GetFloat("HTVC_Vol_Master", 0.82f);
            MusicVolume = PlayerPrefs.GetFloat("HTVC_Vol_Music", 0.55f);
            SfxVolume = PlayerPrefs.GetFloat("HTVC_Vol_Sfx", 0.85f);
            VoiceVolume = PlayerPrefs.GetFloat("HTVC_Vol_Voice", 0.85f);
            NormalizeVolumes();
        }

        public void SaveVolumePrefs()
        {
            NormalizeVolumes();
            PlayerPrefs.SetFloat("HTVC_Vol_Master", MasterVolume);
            PlayerPrefs.SetFloat("HTVC_Vol_Music", MusicVolume);
            PlayerPrefs.SetFloat("HTVC_Vol_Sfx", SfxVolume);
            PlayerPrefs.SetFloat("HTVC_Vol_Voice", VoiceVolume);
            PlayerPrefs.Save();
        }

        private static readonly Dictionary<string, string> SfxAliases = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            { "solder_zap", "solder_sizzle" },
            { "bait_deploy", "macbook_bait" }
        };

        private void DiscoverVoLanguages()
        {
            _discoveredVoLanguages.Clear();

            // 1. Bundled languages from standalone-safe GameAssetRegistry FIRST
            var registry = GameAssetRegistry.Instance;
            if (registry != null && registry.BundledVoLanguages != null)
            {
                for (int i = 0; i < registry.BundledVoLanguages.Count; i++)
                {
                    string lang = registry.BundledVoLanguages[i];
                    if (!string.IsNullOrWhiteSpace(lang))
                    {
                        string norm = lang.Trim().ToLowerInvariant();
                        if (!_discoveredVoLanguages.Contains(norm))
                        {
                            _discoveredVoLanguages.Add(norm);
                        }
                    }
                }
            }

            // 2. Dynamically discover any extra StreamingAssets/Audio/VO/<lang>/ or Assets/Audio/VO/<lang>/ folders
            string[] voRoots =
            {
                Path.Combine(Application.streamingAssetsPath, "Audio", "VO"),
                Path.Combine(Application.dataPath, "Audio", "VO")
            };

            foreach (string root in voRoots)
            {
                if (!Directory.Exists(root)) continue;
                foreach (string dir in Directory.GetDirectories(root))
                {
                    string lang = Path.GetFileName(dir).ToLowerInvariant();
                    if (!_discoveredVoLanguages.Contains(lang))
                    {
                        _discoveredVoLanguages.Add(lang);
                    }
                }
            }

            if (!_discoveredVoLanguages.Contains("ru")) _discoveredVoLanguages.Add("ru");
            if (!_discoveredVoLanguages.Contains("en")) _discoveredVoLanguages.Add("en");
        }

        private void HandleLanguageChanged(string newLang)
        {
            StopSource(_veronikaVoiceSource);
            StopSource(_narrationVoiceSource);
        }

        public void PlayMusic(MusicTrack track)
        {
            if (!_initialized) { if (Instance != null && Instance != this) Instance.PlayMusic(track); return; }
            if (track == MusicTrack.MainMenu && CampaignLiftTransition.IsActive) return;
            if (track == MusicTrack.None)
            {
                if (_currentTrack == MusicTrack.None) return;
                Array.Copy(_musicGains, _fadeStartGains, _musicGains.Length);
                _activeMusicSource = -1;
                _currentTrack = MusicTrack.None;
                _crossfadeT = 0f;
                return;
            }
            int floor = MusicFloor(track);
            if (_currentTrack == track && floor == _musicFloor && _activeMusicSource >= 0 &&
                _musicSources[_activeMusicSource].isPlaying) return;

            AudioClip clip = LoadMusicClip(Score(track, floor));
            if (!clip || _musicSources == null) return;
            int nextIndex = DeckFor(clip);
            if (nextIndex < 0) return;
            var next = _musicSources[nextIndex];
            bool start = next.clip != clip || !next.isPlaying;
            if (start)
            {
                ReleaseDeck(nextIndex);
                next.clip = clip;
            }
            Array.Copy(_musicGains, _fadeStartGains, _musicGains.Length);
            // Keep the menu trim on its own deck, including while it fades out.
            // Set the initial level before Play so the first audio buffer is quiet.
            _musicTrackGains[nextIndex] = track == MusicTrack.MainMenu ? MainMenuMusicGain : 1f;
            next.volume = MasterVolume * MusicVolume * _musicDuckFactor * _outsideCabin * _musicGains[nextIndex] * _musicTrackGains[nextIndex];
            if (start && track == MusicTrack.BossFight)
            {
                _battle[nextIndex] ??= new BattleMix(this, nextIndex);
                _battle[nextIndex].Start(this, next, floor);
            }
            else if (start) PlaySource(next);
            _musicFloor = floor;
            _activeMusicSource = nextIndex;
            _currentTrack = track;
            _crossfadeT = 0f;
        }

        private AudioClip ResolvePlaybackSfx(string clipName)
        {
            bool weapon = string.Equals(clipName, "uzi_shot", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(clipName, "shotgun_blast", StringComparison.OrdinalIgnoreCase);
            if (!weapon) return LoadRequestedSfx(clipName);
            if (!_weaponSfxTakes.TryGetValue(clipName, out var takes))
            {
                var available = new List<AudioClip>(3);
                foreach (string suffix in new[] { "", "_02", "_03" })
                {
                    var take = LoadSfxClip(clipName + suffix);
                    if (take != null && !available.Contains(take)) available.Add(take);
                }
                takes = available.ToArray();
                _weaponSfxTakes[clipName] = takes;
            }
            // Optional takes may be absent in an older asset catalog. Never synthesize
            // a missing variant, and keep the original take usable on its own.
            if (takes.Length == 0) return LoadRequestedSfx(clipName);
            int previous = _lastWeaponSfxTake.TryGetValue(clipName, out int last) ? last : -1;
            int draw = UnityEngine.Random.Range(0, takes.Length - (previous >= 0 && takes.Length > 1 ? 1 : 0));
            int selected = SelectSfxTake(takes.Length, previous, draw);
            _lastWeaponSfxTake[clipName] = selected;
            return takes[selected];
        }

        private static int SelectSfxTake(int count, int previous, int draw)
        {
            if (count <= 1) return 0;
            return previous >= 0 && draw >= previous ? draw + 1 : draw;
        }

        public void PlaySfx(string clipName, float volumeScale = 1f, float pitch = 1f)
        {
            if (!_initialized) return;
            AudioClip clip = ResolvePlaybackSfx(clipName);
            if (clip == null) return;
            NormalizeVolumes();
            ApplyGameplayPause(ShouldPauseGameplay());
            bool ui = string.Equals(clipName, "ui_click", StringComparison.OrdinalIgnoreCase)
                || string.Equals(clipName, "ui_hover", StringComparison.OrdinalIgnoreCase);
            // Two desks can confirm in the same frame. Identical 2D
            // confirmations sum coherently (+6 dB for two) and can clip.
            // Keep different pitches, levels and every spatial hit separate.
            bool receipt = string.Equals(clipName, "case_tick", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(clipName, "slot_win_fanfare", StringComparison.OrdinalIgnoreCase);
            if (receipt)
            {
                for (int i = 0; i < GameplaySfx2DSlots; ++i)
                {
                    if (_receiptFrames[i] != Time.frameCount) continue;
                    var other = _sfx2DPool[i];
                    if (other && other.clip == clip && other.isPlaying &&
                        Mathf.Approximately(other.pitch, SafePitch(pitch)) &&
                        _sfx2DScales[i] == Unit(volumeScale, 1f)) return;
                }
            }
            int index = AcquireSfxSlot(_sfx2DPool, GameplaySfx2DSlots, ref _sfx2DNextIndex);
            if (index < 0 && ui && _gameplayPaused && !AudioListener.pause) index = GameplaySfx2DSlots;
            if (index < 0) return;
            AudioSource source = _sfx2DPool[index];
            if (source == null) return;
            StopSource(source);
            // The siren master sustains -6.8 dB RMS. Leave the warning in
            // front, but don't bury the attack and score for two seconds.
            float trim = string.Equals(clipName, "boss_siren", StringComparison.OrdinalIgnoreCase) ? .45f : 1f;
            _sfx2DScales[index] = Unit(volumeScale, 1f) * trim;
            if (receipt) _receiptFrames[index] = Time.frameCount;
            source.pitch = SafePitch(pitch);
            source.volume = Mathf.Clamp01(MasterVolume * SfxVolume * _sfx2DScales[index] * SfxOutputBoost);
            source.clip = clip;
            PlaySource(source);
            if (_gameplayPaused && !ui) PauseSource(source);
        }

        // A hit can start a stumble, a cry and a fall on the same actor
        // in one frame. Keep the impact, but let one voice finish per actor.
        // Pitch is drawn by the caller even on a suppressed reaction.
        internal void PlayCoderReaction(ref float ready, Vector3 worldPos, float level, float pitch)
        {
            if (!_initialized || Time.time < ready) return;
            var clip = LoadRequestedSfx("voice_vibecoder");
            if (!clip) return;
            ready = Time.time + clip.length / SafePitch(pitch);
            PlaySfxAtPoint(clip, worldPos, level * .68f, pitch);
        }

        public void PlaySfxAtPoint(string clipName, Vector3 worldPos, float volumeScale = 1f, float pitch = 1f)
        {
            if (!_initialized) return;
            AudioClip clip = ResolvePlaybackSfx(clipName);
            PlaySfxAtPoint(clip, worldPos, volumeScale, pitch);
        }

        public void PlaySfxAtPoint(AudioClip clip, Vector3 worldPos, float volumeScale = 1f, float pitch = 1f)
        {
            if (!_initialized) return;
            if (clip == null) return;
            NormalizeVolumes();
            ApplyGameplayPause(ShouldPauseGameplay());
            int index = AcquireSfxSlot(_sfx3DPool, Sfx3DPoolSize, ref _sfx3DNextIndex);
            if (index < 0) return;
            AudioSource source = _sfx3DPool[index];
            StopSource(source);
            source.transform.position = worldPos;
            source.pitch = SafePitch(pitch);
            _sfx3DScales[index] = Unit(volumeScale, 1f);
            source.volume = Mathf.Clamp01(MasterVolume * SfxVolume * _sfx3DScales[index] * SfxOutputBoost);
            source.clip = clip;
            PlaySource(source);
            if (_gameplayPaused) PauseSource(source);
        }

        private int AcquireSfxSlot(AudioSource[] pool, int capacity, ref int nextIndex)
        {
            int selected = -1;
            for (int i = 0; i < capacity; i++)
            {
                int index = (nextIndex + i) % capacity;
                var candidate = pool[index];
                if (candidate == null) continue;
                if (candidate.clip == null || OneShotFinished(candidate))
                {
                    selected = index;
                    break;
                }
                // Under load, replace a running voice, never a resumable one.
                if (selected < 0 && !AudioListener.pause && !_pausedSources.Contains(candidate)
                    && candidate.clip.loadState != AudioDataLoadState.Loading)
                    selected = index;
            }
            if (selected >= 0) nextIndex = (selected + 1) % capacity;
            return selected;
        }

        public float PlayVeronikaVo(string clipName)
        {
            return PlayVoice(_veronikaVoiceSource, LoadVoClip(clipName, LocalizationDB.CurrentLanguage));
        }

        public float PlayComicNarration(int panelOneBased)
        {
            AudioClip clip = LoadVoClip($"vo_comic_{panelOneBased}", LocalizationDB.CurrentLanguage)
                ?? LoadVoClip($"vo_comic_p{panelOneBased}", LocalizationDB.CurrentLanguage);
            return PlayVoice(_narrationVoiceSource, clip, 4.5f);
        }

        public float PlayNarratorVo(string clipName)
        {
            return PlayVoice(_narrationVoiceSource, LoadVoClip(clipName, LocalizationDB.CurrentLanguage));
        }

        public void StopComicNarration()
        {
            StopSource(_narrationVoiceSource);
        }

        public float PlayBossVo(string clipName)
        {
            float duration = PlayNarratorVo(clipName);
            _bossVoiceActive = duration > 0f;
            return duration;
        }

        public void StopBossVo()
        {
            if (_bossVoiceActive) StopSource(_narrationVoiceSource);
        }

        private float PlayVoice(AudioSource source, AudioClip clip, float fallbackDuration = 0f)
        {
            if (source == null) return fallbackDuration;
            // A missing replacement still supersedes the old line, including a paused one.
            StopSource(source);
            if (clip == null) return fallbackDuration;
            NormalizeVolumes();
            ApplyGameplayPause(ShouldPauseGameplay());
            source.clip = clip;
            source.volume = MasterVolume * VoiceVolume;
            PlaySource(source);
            if (_gameplayPaused) PauseSource(source);
            return clip.length;
        }

        // A tick belongs to an actual card crossing the pointer, not a second
        // free-running loop. Keep reward transients below the spoken verdict.
        public void PlayRewardSfx(string clipName, float volumeScale, float pitch = 1f)
        {
            bool speaking = IsVeronikaPlaying && VoiceVolume > 0f;
            PlaySfx(clipName, volumeScale * (speaking ? .32f : 1f), pitch);
        }

        private AudioClip LoadMusicClip(string clipName)
        {
            if (string.IsNullOrEmpty(clipName)) return null;
            if (_musicCache.TryGetValue(clipName, out var cached)) return cached;

            AudioClip clip = GameAssetRegistry.Instance?.GetMusicAudio(clipName);
            if (clip == null)
            {
                clip = Resources.Load<AudioClip>($"Audio/Music/{clipName}");
            }
            if (clip == null)
            {
                clip = TryLoadWavFromCandidates(
                    Path.Combine(Application.streamingAssetsPath, "Audio", "Music", clipName + ".wav"),
                    Path.Combine(Application.dataPath, "Audio", "Music", clipName + ".wav"));
            }
            if (clip != null) _musicCache[clipName] = clip;
            return clip;
        }

        private AudioClip LoadRequestedSfx(string clipName)
        {
            var clip = LoadSfxClip(clipName);
            if (clip == null && !string.IsNullOrEmpty(clipName) && _reportedMissingSfx.Add(clipName))
                Debug.LogWarning($"[StudioAudioSystem] Missing SFX: {clipName}");
            return clip;
        }

        private AudioClip LoadSfxClip(string clipName)
        {
            if (string.IsNullOrEmpty(clipName)) return null;
            if (_sfxCache.TryGetValue(clipName, out var cached)) return cached;

            AudioClip clip = TryLoadSfxExact(clipName);
            if (clip == null && SfxAliases.TryGetValue(clipName, out string aliasName))
            {
                clip = TryLoadSfxExact(aliasName);
            }

            if (clip != null)
            {
                _sfxCache[clipName] = clip;
            }
            return clip;
        }

        private static AudioClip TryLoadSfxExact(string clipName)
        {
            AudioClip clip = GameAssetRegistry.Instance?.GetSfxAudio(clipName);
            if (clip != null) return clip;

            clip = Resources.Load<AudioClip>($"Audio/SFX/{clipName}");
            if (clip != null) return clip;

            if (Instance == null) return null;
            return Instance.TryLoadWavFromCandidates(
                Path.Combine(Application.streamingAssetsPath, "Audio", "SFX", clipName + ".wav"),
                Path.Combine(Application.dataPath, "Audio", "SFX", clipName + ".wav"));
        }

        public AudioClip LoadVoClip(string clipName, string langCode)
        {
            if (!_initialized || string.IsNullOrEmpty(clipName)) return null;
            string lang = string.IsNullOrEmpty(langCode) ? "ru" : langCode.ToLowerInvariant();
            if (!_voCacheByLang.TryGetValue(lang, out var langDict))
            {
                langDict = new Dictionary<string, AudioClip>(StringComparer.OrdinalIgnoreCase);
                _voCacheByLang[lang] = langDict;
            }
            if (langDict.TryGetValue(clipName, out var cached)) return cached;

            // 1. Standalone-safe GameAssetRegistry FIRST (zero-latency + DecompressOnLoad for AudioClip.GetData() PCM lip-sync)
            AudioClip clip = GameAssetRegistry.Instance?.GetVoAudio(lang, clipName);

            // 2. Resources fallback
            if (clip == null)
            {
                clip = Resources.Load<AudioClip>($"Audio/VO/{lang}/{clipName}");
            }

            // 3. Dynamic external StreamingAssets/Audio/VO/<lang>/ or Assets/Audio/VO/<lang>/ WAV discovery (players/modders)
            if (clip == null)
            {
                clip = TryLoadWavFromCandidates(
                    Path.Combine(Application.streamingAssetsPath, "Audio", "VO", lang, clipName + ".wav"),
                    Path.Combine(Application.dataPath, "Audio", "VO", lang, clipName + ".wav"));
            }

            if (clip == null && lang != "en" && lang != "ru")
            {
                clip = LoadVoClip(clipName, "en");
                if (clip != null)
                {
                    langDict[clipName] = clip;
                    return clip;
                }
            }

            if (clip == null && lang != "ru")
            {
                clip = LoadVoClip(clipName, "ru");
                if (clip != null)
                {
                    langDict[clipName] = clip;
                    return clip;
                }
            }

            if (clip != null) langDict[clipName] = clip;
            return clip;
        }

        private AudioClip TryLoadWavFromCandidates(params string[] paths)
        {
            for (int i = 0; i < paths.Length; i++)
            {
                if (File.Exists(paths[i]))
                {
                    var clip = DecodePcmWavFile(paths[i]);
                    if (clip == null) continue;
                    _decodedClips.Add(clip);
                    return clip;
                }
            }
            return null;
        }

        private static void ReleaseDecodedClip(AudioClip clip)
        {
            if (clip == null) return;
            if (Application.isPlaying) Destroy(clip);
            else DestroyImmediate(clip);
        }

        public static AudioClip DecodePcmWavFile(string filePath)
        {
            AudioClip clip = null;
            try
            {
                byte[] data = File.ReadAllBytes(filePath);
                if (data.Length < 44) return null;
                if (data[0] != 'R' || data[1] != 'I' || data[2] != 'F' || data[3] != 'F') return null;
                if (data[8] != 'W' || data[9] != 'A' || data[10] != 'V' || data[11] != 'E') return null;

                // Only allocate a clip for a real, supported PCM payload, never a placeholder tone.
                int channels = 0;
                int sampleRate = 0;
                int bitsPerSample = 0;
                int audioFormat = 0;
                int dataOffset = -1;
                int dataSize = 0;

                int pos = 12;
                while (pos <= data.Length - 8)
                {
                    string chunkId = System.Text.Encoding.ASCII.GetString(data, pos, 4);
                    int chunkSize = BitConverter.ToInt32(data, pos + 4);
                    pos += 8;
                    if (chunkSize < 0 || chunkSize > data.Length - pos) return null;
                    if (chunkId == "fmt ")
                    {
                        if (chunkSize < 16) return null;
                        audioFormat = BitConverter.ToInt16(data, pos);
                        channels = BitConverter.ToInt16(data, pos + 2);
                        sampleRate = BitConverter.ToInt32(data, pos + 4);
                        bitsPerSample = BitConverter.ToInt16(data, pos + 14);
                    }
                    else if (chunkId == "data")
                    {
                        dataOffset = pos;
                        dataSize = chunkSize;
                        break;
                    }
                    pos += chunkSize;
                    if (pos < data.Length) pos += (chunkSize & 1);
                }

                if (dataOffset < 0 || dataSize <= 0 || channels <= 0 || sampleRate <= 0) return null;
                bool pcm16 = audioFormat == 1 && bitsPerSample == 16;
                bool float32 = audioFormat == 3 && bitsPerSample == 32;
                if (!pcm16 && !float32) return null;

                int bytesPerSample = bitsPerSample / 8;
                if (dataSize % (channels * bytesPerSample) != 0) return null;
                int totalSamples = dataSize / bytesPerSample;
                float[] samples = new float[totalSamples];

                if (pcm16)
                {
                    for (int i = 0; i < totalSamples; i++)
                    {
                        short s = BitConverter.ToInt16(data, dataOffset + i * 2);
                        samples[i] = s / 32768f;
                    }
                }
                else
                {
                    for (int i = 0; i < totalSamples; i++)
                    {
                        samples[i] = BitConverter.ToSingle(data, dataOffset + i * 4);
                    }
                }

                int frameCount = totalSamples / channels;
                clip = AudioClip.Create(Path.GetFileNameWithoutExtension(filePath), frameCount, channels, sampleRate, false);
                if (clip != null && clip.SetData(samples, 0)) return clip;
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[StudioAudioSystem] WAV decode failed for {filePath}: {ex.Message}");
            }
            ReleaseDecodedClip(clip);
            return null;
        }
    }
}
