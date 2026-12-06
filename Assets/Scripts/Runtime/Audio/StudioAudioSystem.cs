using System;
using System.Collections.Generic;
using System.IO;
using HowToVibeCoder.Core;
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
    /// Complete Floor 1 Audio System:
    /// - Auto-discovers VO language folders (ru, en, and any future locale) under StreamingAssets/Audio/VO/<lang>/ or Resources/Audio/VO/<lang>/
    /// - Decodes 16-bit PCM WAVs synchronously on demand for zero-latency studio voice playback
    /// - Crossfades 1990s jazz-noir lobby / menu / boss music with automatic voice ducking
    /// - Routes HR Veronika voice lines through dedicated VeronikaVoiceSource for real-time PCM lip-sync.
    /// </summary>
    public sealed class StudioAudioSystem : MonoBehaviour
    {
        public static StudioAudioSystem Instance { get; private set; }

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
        private float _crossfadeT = 1f;
        private const float CrossfadeDuration = 1.25f;
        private const float MainMenuMusicGain = 0.25f;

        private AudioSource _veronikaVoiceSource;
        private AudioSource _narrationVoiceSource;
        private const int Sfx2DPoolSize = 16;
        private AudioSource[] _sfx2DPool;
        private readonly float[] _sfx2DScales = new float[Sfx2DPoolSize];
        private int _sfx2DNextIndex;
        private readonly HashSet<AudioSource> _pausedSources = new HashSet<AudioSource>();
        private bool _gameplayPaused;
        private bool _initialized;
        private static bool _creatingPersistentOwner;
        private AudioSource _slotLoopSource;
        private AudioSource[] _ambientSources;
        private readonly float[] _ambientGains = new float[2];
        private int _activeAmbientSource;
        private int _ambientFloor;
        private AudioSource[] _sfx3DPool;
        private readonly float[] _sfx3DScales = new float[Sfx3DPoolSize];
        private int _sfx3DNextIndex;
        private const int Sfx3DPoolSize = 12;

        private readonly Dictionary<string, AudioClip> _sfxCache = new Dictionary<string, AudioClip>(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, AudioClip[]> _weaponSfxTakes = new Dictionary<string, AudioClip[]>(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, int> _lastWeaponSfxTake = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, AudioClip> _musicCache = new Dictionary<string, AudioClip>(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, Dictionary<string, AudioClip>> _voCacheByLang = new Dictionary<string, Dictionary<string, AudioClip>>(StringComparer.OrdinalIgnoreCase);
        private readonly List<string> _discoveredVoLanguages = new List<string>();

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
            LocalizationDB.OnLanguageChanged -= HandleLanguageChanged;
            SceneManager.sceneLoaded -= HandleSceneLoaded;
            if (Instance == this) Instance = null;
        }

        private void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (mode == LoadSceneMode.Additive) return;
            // Music and ambience keep their sample positions through the lift.
            StopSource(_veronikaVoiceSource);
            StopSource(_narrationVoiceSource);
            StopSource(_slotLoopSource);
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

        private void StopSource(AudioSource source)
        {
            if (source == null) return;
            _pausedSources.Remove(source);
            source.Stop();
        }

        private void ApplyGameplayPause(bool paused)
        {
            if (_gameplayPaused == paused) return;
            _gameplayPaused = paused;
            if (paused)
            {
                PauseSource(_veronikaVoiceSource);
                PauseSource(_narrationVoiceSource);
                PauseSource(_slotLoopSource);
                foreach (var source in _sfx2DPool) PauseSource(source);
                foreach (var source in _sfx3DPool) PauseSource(source);
            }
            else
            {
                foreach (var source in _pausedSources) if (source != null) source.UnPause();
                _pausedSources.Clear();
            }
        }

        private void Update()
        {
            if (!_initialized) return;
            NormalizeVolumes();
            ApplyGameplayPause(ShouldPauseGameplay());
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

            float targetMusicVol = MasterVolume * MusicVolume * _musicDuckFactor;
            float fade = Mathf.SmoothStep(0f, 1f, _crossfadeT);
            for (int i = 0; _musicSources != null && i < _musicSources.Length; i++)
            {
                var source = _musicSources[i];
                if (source == null) continue;
                _musicGains[i] = Mathf.Lerp(_fadeStartGains[i], i == _activeMusicSource ? 1f : 0f, fade);
                source.volume = targetMusicVol * _musicGains[i] * _musicTrackGains[i];
                if (_crossfadeT >= 1f && i != _activeMusicSource && source.isPlaying) source.Stop();
            }

            if (_veronikaVoiceSource != null) _veronikaVoiceSource.volume = MasterVolume * VoiceVolume;
            if (_narrationVoiceSource != null) _narrationVoiceSource.volume = MasterVolume * VoiceVolume;
            for (int i = 0; _sfx2DPool != null && i < _sfx2DPool.Length; i++)
                if (_sfx2DPool[i] != null) _sfx2DPool[i].volume = Mathf.Clamp01(MasterVolume * SfxVolume * _sfx2DScales[i] * SfxOutputBoost);
            if (_slotLoopSource != null) _slotLoopSource.volume = Mathf.Clamp01(MasterVolume * SfxVolume * 0.72f * SfxOutputBoost);
            for (int i = 0; _sfx3DPool != null && i < _sfx3DPool.Length; i++)
                if (_sfx3DPool[i] != null) _sfx3DPool[i].volume = Mathf.Clamp01(MasterVolume * SfxVolume * _sfx3DScales[i] * SfxOutputBoost);

            UpdateOfficeAmbient();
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
                    source.Play();
                    _ambientFloor = floor;
                }
            }
            for (int i = 0; i < _ambientSources.Length; i++)
            {
                var source = _ambientSources[i];
                float target = (playing || travelling) && i == _activeAmbientSource ? 1f : 0f;
                _ambientGains[i] = Mathf.MoveTowards(_ambientGains[i], target, GameStateManager.UnscaledStep / 1.8f);
                source.volume = MasterVolume * SfxVolume * 0.22f * _ambientGains[i];
                if (target > 0f && source.clip != null && !source.isPlaying) source.UnPause();
                if (target <= 0f && _ambientGains[i] <= 0f && source.isPlaying) source.Pause();
            }
        }

        private void CreateAudioSources()
        {
            _musicSourceA = CreateSource("Music_A", loop: true, spatial: false);
            _musicSourceB = CreateSource("Music_B", loop: true, spatial: false);
            _musicSources = new[] { _musicSourceA, _musicSourceB, CreateSource("Music_C", loop: true, spatial: false) };
            foreach (var source in _musicSources) source.volume = 0f;
            _veronikaVoiceSource = CreateSource("VO_Veronika", loop: false, spatial: false);
            _narrationVoiceSource = CreateSource("VO_Narration", loop: false, spatial: false);
            _sfx2DPool = new AudioSource[Sfx2DPoolSize];
            for (int i = 0; i < Sfx2DPoolSize; i++)
                _sfx2DPool[i] = CreateSource($"SFX_2D_{i}", loop: false, spatial: false);
            _slotLoopSource = CreateSource("SFX_SlotLoop", loop: true, spatial: false);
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
            { "bait_deploy", "macbook_bait" },
            { "slot_win_fanfare", "tarot_cash" },
            { "slot_win_jackpot", "tarot_cash" }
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
            if (_currentTrack == track && _activeMusicSource >= 0 && _musicSources[_activeMusicSource].isPlaying) return;

            string clipName = track switch
            {
                MusicTrack.MainMenu => "music_main_menu",
                MusicTrack.Office90s => "music_office_90s",
                MusicTrack.BossFight => "music_boss_fight",
                _ => null
            };

            AudioClip clip = LoadMusicClip(clipName);
            if (clip == null || _musicSources == null) return;
            int nextIndex = Array.FindIndex(_musicSources, source => source.clip == clip);
            if (nextIndex < 0) nextIndex = Array.FindIndex(_musicSources, source => source.clip == null);
            if (nextIndex < 0) return; // Three authored tracks have three stable decks.
            Array.Copy(_musicGains, _fadeStartGains, _musicGains.Length);
            var next = _musicSources[nextIndex];
            if (next.clip != clip) next.clip = clip;
            // Keep the menu trim on its own deck, including while it fades out.
            // Set the initial level before Play so the first audio buffer is quiet.
            _musicTrackGains[nextIndex] = track == MusicTrack.MainMenu ? MainMenuMusicGain : 1f;
            next.volume = MasterVolume * MusicVolume * _musicDuckFactor * _musicGains[nextIndex] * _musicTrackGains[nextIndex];
            if (!next.isPlaying) next.Play();
            _activeMusicSource = nextIndex;
            _currentTrack = track;
            _crossfadeT = 0f;
        }

        private AudioClip ResolvePlaybackSfx(string clipName)
        {
            bool weapon = string.Equals(clipName, "uzi_shot", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(clipName, "shotgun_blast", StringComparison.OrdinalIgnoreCase);
            if (!weapon) return LoadSfxClip(clipName) ?? CreateProceduralFallbackSfx(clipName);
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
            if (takes.Length == 0) return LoadSfxClip(clipName) ?? CreateProceduralFallbackSfx(clipName);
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
            AudioSource source = AcquireSfxSource(_sfx2DPool, ref _sfx2DNextIndex);
            if (source == null) return;
            int index = Array.IndexOf(_sfx2DPool, source);
            _sfx2DScales[index] = Unit(volumeScale, 1f);
            source.pitch = SafePitch(pitch);
            source.volume = Mathf.Clamp01(MasterVolume * SfxVolume * _sfx2DScales[index] * SfxOutputBoost);
            source.clip = clip;
            source.Play();
            bool ui = clipName == "ui_click" || clipName == "ui_hover";
            if (_gameplayPaused && !ui) PauseSource(source);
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
            AudioSource source = AcquireSfxSource(_sfx3DPool, ref _sfx3DNextIndex);
            if (source == null) return;
            source.transform.position = worldPos;
            source.pitch = SafePitch(pitch);
            int index = Array.IndexOf(_sfx3DPool, source);
            _sfx3DScales[index] = Unit(volumeScale, 1f);
            source.volume = Mathf.Clamp01(MasterVolume * SfxVolume * _sfx3DScales[index] * SfxOutputBoost);
            source.clip = clip;
            source.Play();
            if (_gameplayPaused) PauseSource(source);
        }

        private AudioSource AcquireSfxSource(AudioSource[] pool, ref int nextIndex)
        {
            if (pool == null || pool.Length == 0) return null;
            for (int i = 0; i < pool.Length; i++)
            {
                int index = (nextIndex + i) % pool.Length;
                var candidate = pool[index];
                if (candidate == null || candidate.isPlaying || _pausedSources.Contains(candidate)) continue;
                nextIndex = (index + 1) % pool.Length;
                StopSource(candidate);
                return candidate;
            }
            // A bounded pool may steal its oldest slot; remove its old pause record.
            var source = pool[nextIndex];
            nextIndex = (nextIndex + 1) % pool.Length;
            StopSource(source);
            return source;
        }

        public float PlayVeronikaVo(string clipName)
        {
            AudioClip clip = LoadVoClip(clipName, LocalizationDB.CurrentLanguage);
            if (clip == null || _veronikaVoiceSource == null) return 0f;
            StopSource(_veronikaVoiceSource);
            NormalizeVolumes();
            _veronikaVoiceSource.clip = clip;
            _veronikaVoiceSource.volume = MasterVolume * VoiceVolume;
            _veronikaVoiceSource.Play();
            if (ShouldPauseGameplay()) PauseSource(_veronikaVoiceSource);
            return clip.length;
        }

        public float PlayComicNarration(int panelOneBased)
        {
            AudioClip clip = LoadVoClip($"vo_comic_{panelOneBased}", LocalizationDB.CurrentLanguage)
                ?? LoadVoClip($"vo_comic_p{panelOneBased}", LocalizationDB.CurrentLanguage);
            if (clip == null || _narrationVoiceSource == null) return 4.5f;
            StopSource(_narrationVoiceSource);
            NormalizeVolumes();
            _narrationVoiceSource.clip = clip;
            _narrationVoiceSource.volume = MasterVolume * VoiceVolume;
            _narrationVoiceSource.Play();
            if (ShouldPauseGameplay()) PauseSource(_narrationVoiceSource);
            return clip.length;
        }

        public float PlayNarratorVo(string clipName)
        {
            AudioClip clip = LoadVoClip(clipName, LocalizationDB.CurrentLanguage);
            if (clip == null || _narrationVoiceSource == null) return 0f;
            StopSource(_narrationVoiceSource);
            NormalizeVolumes();
            _narrationVoiceSource.clip = clip;
            _narrationVoiceSource.volume = MasterVolume * VoiceVolume;
            _narrationVoiceSource.Play();
            if (ShouldPauseGameplay()) PauseSource(_narrationVoiceSource);
            return clip.length;
        }

        public void StopComicNarration()
        {
            StopSource(_narrationVoiceSource);
        }

        public float PlayBossVo(string clipName)
        {
            AudioClip clip = LoadVoClip(clipName, LocalizationDB.CurrentLanguage);
            if (clip == null || _narrationVoiceSource == null) return 0f;
            StopSource(_narrationVoiceSource);
            NormalizeVolumes();
            _narrationVoiceSource.clip = clip;
            _narrationVoiceSource.volume = MasterVolume * VoiceVolume;
            _narrationVoiceSource.Play();
            if (ShouldPauseGameplay()) PauseSource(_narrationVoiceSource);
            return clip.length;
        }

        public void StartSlotLoop()
        {
            if (_slotLoopSource == null) return;
            AudioClip clip = LoadSfxClip("case_tick") ?? CreateProceduralFallbackSfx("case_tick");
            if (clip == null) return;
            _slotLoopSource.clip = clip;
            StopSource(_slotLoopSource);
            _slotLoopSource.Play();
            if (ShouldPauseGameplay()) PauseSource(_slotLoopSource);
        }

        public void StopSlotLoop()
        {
            StopSource(_slotLoopSource);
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
                clip = EnhanceCombatSfx(clipName, clip);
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

            return TryLoadWavFromCandidates(
                Path.Combine(Application.streamingAssetsPath, "Audio", "SFX", clipName + ".wav"),
                Path.Combine(Application.dataPath, "Audio", "SFX", clipName + ".wav"));
        }

        public AudioClip LoadVoClip(string clipName, string langCode)
        {
            if (string.IsNullOrEmpty(clipName)) return null;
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

        private static AudioClip TryLoadWavFromCandidates(params string[] paths)
        {
            for (int i = 0; i < paths.Length; i++)
            {
                if (File.Exists(paths[i]))
                {
                    var clip = DecodePcmWavFile(paths[i]);
                    if (clip != null) return clip;
                }
            }
            return null;
        }

        public static AudioClip DecodePcmWavFile(string filePath)
        {
            try
            {
                byte[] data = File.ReadAllBytes(filePath);
                if (data.Length < 44) return null;
                if (data[0] != 'R' || data[1] != 'I' || data[2] != 'F' || data[3] != 'F') return null;

                int channels = 1;
                int sampleRate = 44100;
                int bitsPerSample = 16;
                int audioFormat = 1;
                int dataOffset = -1;
                int dataSize = 0;

                int pos = 12;
                while (pos + 8 <= data.Length)
                {
                    string chunkId = System.Text.Encoding.ASCII.GetString(data, pos, 4);
                    int chunkSize = BitConverter.ToInt32(data, pos + 4);
                    pos += 8;
                    if (chunkId == "fmt " && pos + 16 <= data.Length)
                    {
                        audioFormat = BitConverter.ToInt16(data, pos);
                        channels = BitConverter.ToInt16(data, pos + 2);
                        sampleRate = BitConverter.ToInt32(data, pos + 4);
                        bitsPerSample = BitConverter.ToInt16(data, pos + 14);
                    }
                    else if (chunkId == "data")
                    {
                        dataOffset = pos;
                        dataSize = Mathf.Min(chunkSize, data.Length - pos);
                        break;
                    }
                    pos += chunkSize + (chunkSize & 1);
                }

                if (dataOffset < 0 || dataSize <= 0 || channels <= 0 || sampleRate <= 0) return null;

                int bytesPerSample = bitsPerSample / 8;
                if (bytesPerSample <= 0) return null;
                int totalSamples = dataSize / bytesPerSample;
                float[] samples = new float[totalSamples];

                if (audioFormat == 1 && bitsPerSample == 16)
                {
                    for (int i = 0; i < totalSamples; i++)
                    {
                        short s = BitConverter.ToInt16(data, dataOffset + i * 2);
                        samples[i] = s / 32768f;
                    }
                }
                else if (audioFormat == 3 && bitsPerSample == 32)
                {
                    for (int i = 0; i < totalSamples; i++)
                    {
                        samples[i] = BitConverter.ToSingle(data, dataOffset + i * 4);
                    }
                }
                else
                {
                    return null;
                }

                int frameCount = totalSamples / channels;
                var clip = AudioClip.Create(Path.GetFileNameWithoutExtension(filePath), frameCount, channels, sampleRate, false);
                clip.SetData(samples, 0);
                return clip;
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[StudioAudioSystem] WAV decode failed for {filePath}: {ex.Message}");
                return null;
            }
        }

        private enum SfxPunchProfile
        {
            None,
            BeltWhip,
            NetWhoosh,
            SolderArc,
            UziPunch,
            ShotgunBoom,
            CashBell,
            GlassShatter,
            FistPunch
        }

        private static SfxPunchProfile ResolvePunchProfile(string clipName)
        {
            if (string.IsNullOrEmpty(clipName)) return SfxPunchProfile.None;
            string n = clipName.ToLowerInvariant();
            if (n.Contains("belt_whip")) return SfxPunchProfile.BeltWhip;
            if (n.Contains("galley_whack")) return SfxPunchProfile.NetWhoosh;
            if (n.Contains("solder")) return SfxPunchProfile.SolderArc;
            if (n.Contains("uzi_shot")) return SfxPunchProfile.UziPunch;
            if (n.Contains("shotgun_blast")) return SfxPunchProfile.ShotgunBoom;
            if (n.Contains("tarot_cash") || n.Contains("slot_win") || n.Contains("shiny_sparkle")) return SfxPunchProfile.CashBell;
            if (n.Contains("glass_break")) return SfxPunchProfile.GlassShatter;
            if (n.Contains("fist_punch")) return SfxPunchProfile.FistPunch;
            return SfxPunchProfile.None;
        }

        /// <summary>
        /// Studio DSP punch enhancer: adds tailored low-end sub-punch, crack transients,
        /// analog soft-saturation, and peak normalization to key combat &amp; feedback SFX
        /// so weapons, cash chimes, and glass shatter hit with full commercial weight.
        /// </summary>
        private static AudioClip EnhanceCombatSfx(string clipName, AudioClip src)
        {
            SfxPunchProfile profile = ResolvePunchProfile(clipName);
            if (profile == SfxPunchProfile.None || src == null || src.samples <= 0 || src.channels <= 0)
                return src;

            try
            {
                int frames = src.samples;
                int channels = src.channels;
                int sr = Mathf.Max(8000, src.frequency);
                float[] data = new float[frames * channels];
                if (!src.GetData(data, 0)) return src;

                // Measure source peak so quiet WAVs are brought up cleanly before layering
                float srcPeak = 0.0001f;
                for (int i = 0; i < data.Length; i++)
                {
                    float a = Mathf.Abs(data[i]);
                    if (a > srcPeak) srcPeak = a;
                }
                float srcNorm = Mathf.Clamp(0.82f / srcPeak, 0.75f, 2.8f);

                float[] layer = SynthesizePunchLayer(profile, frames, sr);
                float layerMix = profile switch
                {
                    SfxPunchProfile.BeltWhip => 0.62f,
                    SfxPunchProfile.NetWhoosh => 0.58f,
                    SfxPunchProfile.SolderArc => 0.60f,
                    SfxPunchProfile.UziPunch => 0.52f,
                    SfxPunchProfile.ShotgunBoom => 0.64f,
                    SfxPunchProfile.CashBell => 0.48f,
                    SfxPunchProfile.GlassShatter => 0.56f,
                    SfxPunchProfile.FistPunch => 0.58f,
                    _ => 0.45f
                };

                // Mix + warm analog soft-clipping (atan saturation) + peak normalize to 0.95
                const float drive = 1.42f;
                float invDriveNorm = 1f / Mathf.Atan(drive);
                float outPeak = 0.0001f;
                for (int f = 0; f < frames; f++)
                {
                    float add = f < layer.Length ? layer[f] * layerMix : 0f;
                    for (int c = 0; c < channels; c++)
                    {
                        int idx = f * channels + c;
                        float mixed = data[idx] * srcNorm + add;
                        float sat = Mathf.Atan(mixed * drive) * invDriveNorm;
                        data[idx] = sat;
                        float a = Mathf.Abs(sat);
                        if (a > outPeak) outPeak = a;
                    }
                }

                float finalGain = Mathf.Min(1.25f, 0.95f / outPeak);
                for (int i = 0; i < data.Length; i++)
                {
                    data[i] = Mathf.Clamp(data[i] * finalGain, -0.98f, 0.98f);
                }

                var enhanced = AudioClip.Create(src.name, frames, channels, sr, false);
                enhanced.SetData(data, 0);
                return enhanced;
            }
            catch
            {
                return src;
            }
        }

        private static float[] SynthesizePunchLayer(SfxPunchProfile profile, int frames, int sr)
        {
            float[] buf = new float[frames];
            uint seed = (uint)(profile.GetHashCode() * 7919 + 1337);
            float lp = 0f, hpPrev = 0f, prevIn = 0f;

            float NextNoise()
            {
                seed ^= seed << 13;
                seed ^= seed >> 17;
                seed ^= seed << 5;
                return ((seed & 0xFFFF) / 32767.5f) - 1f;
            }

            for (int i = 0; i < frames; i++)
            {
                float t = i / (float)sr;
                float n = NextNoise();
                // Simple 1-pole lowpass & highpass helpers
                lp += (n - lp) * 0.18f;
                float hp = n - prevIn + 0.86f * hpPrev;
                prevIn = n;
                hpPrev = hp;

                float s = 0f;
                switch (profile)
                {
                    case SfxPunchProfile.BeltWhip:
                    {
                        // Leather air whoosh -> sharp whip crack at 24ms -> 90Hz sub-punch thump
                        float whooshEnv = Mathf.Clamp01(t / 0.022f) * Mathf.Exp(-Mathf.Max(0f, t - 0.022f) * 38f);
                        float crackDt = t - 0.024f;
                        float crackEnv = crackDt >= 0f ? Mathf.Exp(-crackDt * 95f) : 0f;
                        float subEnv = crackDt >= 0f ? Mathf.Exp(-crackDt * 22f) : 0f;
                        float subFreq = 96f - Mathf.Min(crackDt, 0.12f) * 210f;
                        float sub = Mathf.Sin(2f * Mathf.PI * Mathf.Max(55f, subFreq) * Mathf.Max(0f, crackDt)) * subEnv;
                        float slap = Mathf.Sin(2f * Mathf.PI * 340f * Mathf.Max(0f, crackDt)) * Mathf.Exp(-Mathf.Max(0f, crackDt) * 58f);
                        s = lp * whooshEnv * 0.55f + hp * crackEnv * 1.15f + sub * 0.85f + slap * 0.35f;
                        break;
                    }
                    case SfxPunchProfile.NetWhoosh:
                    {
                        // Juicy net swoosh + cloth pop + 130Hz body thud
                        float swooshEnv = Mathf.Sin(Mathf.Clamp01(t / 0.11f) * Mathf.PI) * Mathf.Exp(-t * 9f);
                        float popDt = t - 0.032f;
                        float popEnv = popDt >= 0f ? Mathf.Exp(-popDt * 45f) : 0f;
                        float body = Mathf.Sin(2f * Mathf.PI * (145f - t * 280f) * Mathf.Max(0f, popDt)) * popEnv;
                        s = (lp * 0.85f + hp * 0.25f) * swooshEnv * 0.85f + (body * 0.72f + hp * 0.55f * popEnv);
                        break;
                    }
                    case SfxPunchProfile.SolderArc:
                    {
                        // Dense 60/120/240Hz electric arc buzz + sharp stochastic micro-sparks
                        float env = Mathf.Exp(-t * 6.5f);
                        float hum = Mathf.Sin(2f * Mathf.PI * 120f * t) * 0.45f
                                  + Mathf.Sin(2f * Mathf.PI * 240f * t) * 0.28f
                                  + Mathf.Sin(2f * Mathf.PI * 60f * t) * 0.32f;
                        float sparkGate = Mathf.Abs(n) > 0.72f ? 1.35f : 0.28f;
                        s = (hum * 0.65f + hp * sparkGate * 0.95f) * env;
                        break;
                    }
                    case SfxPunchProfile.UziPunch:
                    {
                        // Tight punchy gun crack + 145Hz chest kick + brief brass shell clink tail
                        float crackEnv = Mathf.Exp(-t * 72f);
                        float kickEnv = Mathf.Exp(-t * 28f);
                        float kick = Mathf.Sin(2f * Mathf.PI * (155f - Mathf.Min(t, 0.08f) * 650f) * t) * kickEnv;
                        float shellDt = t - 0.055f;
                        float shell = shellDt > 0f
                            ? (Mathf.Sin(2f * Mathf.PI * 4650f * shellDt) + Mathf.Sin(2f * Mathf.PI * 6120f * shellDt) * 0.6f) * Mathf.Exp(-shellDt * 42f) * 0.22f
                            : 0f;
                        s = hp * crackEnv * 1.05f + kick * 0.82f + shell;
                        break;
                    }
                    case SfxPunchProfile.ShotgunBoom:
                    {
                        // Deep double-barrel sub-bass boom (55-105Hz drop) + thick blast roar
                        float subEnv = Mathf.Exp(-t * 7.2f);
                        float blastEnv = Mathf.Exp(-t * 14f);
                        float snapEnv = Mathf.Exp(-t * 55f);
                        float subFreq = 108f * Mathf.Exp(-t * 8.5f) + 46f;
                        float sub = Mathf.Sin(2f * Mathf.PI * subFreq * t) * subEnv;
                        float mid = Mathf.Sin(2f * Mathf.PI * 165f * t) * Mathf.Exp(-t * 18f);
                        s = sub * 1.05f + mid * 0.42f + lp * blastEnv * 0.92f + hp * snapEnv * 0.95f;
                        break;
                    }
                    case SfxPunchProfile.CashBell:
                    {
                        // Bright metallic cash register bell + mechanical clack
                        float clack = Mathf.Exp(-t * 110f) * hp * 0.75f;
                        float bellDt = Mathf.Max(0f, t - 0.012f);
                        float bellEnv = t >= 0.012f ? Mathf.Exp(-bellDt * 7.5f) : 0f;
                        float bell = (Mathf.Sin(2f * Mathf.PI * 1860f * bellDt)
                                   + Mathf.Sin(2f * Mathf.PI * 3720f * bellDt) * 0.55f
                                   + Mathf.Sin(2f * Mathf.PI * 5580f * bellDt) * 0.30f) * bellEnv * 0.52f;
                        s = clack + bell;
                        break;
                    }
                    case SfxPunchProfile.GlassShatter:
                    {
                        // Explosive glass crash + cascading bright crystalline shard pings
                        float crashEnv = Mathf.Exp(-t * 22f);
                        float cascadeEnv = Mathf.Exp(-t * 5.8f);
                        float ping1 = Mathf.Sin(2f * Mathf.PI * 3650f * t) * Mathf.Exp(-t * 16f);
                        float ping2 = Mathf.Sin(2f * Mathf.PI * 5240f * t) * Mathf.Exp(-Mathf.Max(0f, t - 0.03f) * 14f);
                        float ping3 = Mathf.Sin(2f * Mathf.PI * 6890f * t) * Mathf.Exp(-Mathf.Max(0f, t - 0.06f) * 12f);
                        float sparkle = Mathf.Abs(n) > 0.65f ? hp * 1.2f : hp * 0.35f;
                        s = hp * crashEnv * 1.1f + sparkle * cascadeEnv * 0.72f + (ping1 + ping2 * 0.75f + ping3 * 0.55f) * 0.45f;
                        break;
                    }
                    case SfxPunchProfile.FistPunch:
                    {
                        // Meaty 95Hz thud + crisp impact transient
                        float thudEnv = Mathf.Exp(-t * 24f);
                        float snapEnv = Mathf.Exp(-t * 85f);
                        float thud = Mathf.Sin(2f * Mathf.PI * (110f - t * 240f) * t) * thudEnv;
                        s = thud * 0.92f + hp * snapEnv * 0.75f;
                        break;
                    }
                }
                buf[i] = s;
            }
            return buf;
        }

        private AudioClip CreateProceduralFallbackSfx(string clipName)
        {
            if (string.IsNullOrEmpty(clipName) || clipName == "glass_break") return null;
            const int sr = 44100;
            SfxPunchProfile profile = ResolvePunchProfile(clipName);
            float dur = profile switch
            {
                SfxPunchProfile.ShotgunBoom => 0.46f,
                SfxPunchProfile.GlassShatter => 0.52f,
                SfxPunchProfile.CashBell => 0.42f,
                SfxPunchProfile.SolderArc => 0.34f,
                SfxPunchProfile.BeltWhip => 0.24f,
                SfxPunchProfile.NetWhoosh => 0.22f,
                SfxPunchProfile.UziPunch => 0.18f,
                _ => (clipName.Contains("explosion") || clipName.Contains("shotgun") ? 0.42f : 0.16f)
            };
            int count = Mathf.Max(512, Mathf.RoundToInt(sr * dur));
            float[] buf;
            if (profile != SfxPunchProfile.None)
            {
                buf = SynthesizePunchLayer(profile, count, sr);
                float peak = 0.0001f;
                for (int i = 0; i < count; i++)
                {
                    float a = Mathf.Abs(buf[i]);
                    if (a > peak) peak = a;
                }
                float g = 0.92f / peak;
                for (int i = 0; i < count; i++) buf[i] = Mathf.Clamp(buf[i] * g, -0.96f, 0.96f);
            }
            else
            {
                buf = new float[count];
                float freq = clipName.Contains("tick") ? 1350f : clipName.Contains("zap") ? 560f : 240f;
                for (int i = 0; i < count; i++)
                {
                    float t = i / (float)sr;
                    float env = Mathf.Exp(-t * 16f);
                    float noise = (UnityEngine.Random.value * 2f - 1f) * 0.38f;
                    float tone = Mathf.Sin(t * freq * Mathf.PI * 2f) * 0.62f;
                    buf[i] = (tone + noise) * env * 0.72f;
                }
            }
            var clip = AudioClip.Create("proc_" + clipName, count, 1, sr, false);
            clip.SetData(buf, 0);
            _sfxCache[clipName] = clip;
            return clip;
        }
    }
}
