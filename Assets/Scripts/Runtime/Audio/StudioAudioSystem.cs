using System;
using System.Collections.Generic;
using System.IO;
using HowToVibeCoder.Core;
using UnityEngine;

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
        [Range(0f, 1f)] public float MasterVolume = 0.9f;
        [Range(0f, 1f)] public float MusicVolume = 0.45f;
        [Range(0f, 1f)] public float SfxVolume = 0.85f;
        [Range(0f, 1f)] public float VoiceVolume = 0.95f;

        private AudioSource _musicSourceA;
        private AudioSource _musicSourceB;
        private AudioSource[] _musicSources;
        private readonly float[] _musicGains = new float[3];
        private readonly float[] _fadeStartGains = new float[3];
        private int _activeMusicSource = -1;
        private float _crossfadeT = 1f;
        private const float CrossfadeDuration = 1.25f;

        private AudioSource _veronikaVoiceSource;
        private AudioSource _narrationVoiceSource;
        private AudioSource _sfx2DSource;
        private AudioSource _slotLoopSource;
        private AudioSource _ambientSource;
        private float _ambientFade;
        private AudioSource[] _sfx3DPool;
        private readonly float[] _sfx3DScales = new float[Sfx3DPoolSize];
        private int _sfx3DNextIndex;
        private const int Sfx3DPoolSize = 12;

        private readonly Dictionary<string, AudioClip> _sfxCache = new Dictionary<string, AudioClip>(StringComparer.OrdinalIgnoreCase);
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
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;

            LoadVolumePrefs();
            CreateAudioSources();
            DiscoverVoLanguages();
            LocalizationDB.OnLanguageChanged += HandleLanguageChanged;
        }

        private void OnDestroy()
        {
            LocalizationDB.OnLanguageChanged -= HandleLanguageChanged;
        }

        private void Update()
        {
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
                source.volume = targetMusicVol * _musicGains[i];
                if (_crossfadeT >= 1f && i != _activeMusicSource && source.isPlaying) source.Stop();
            }

            if (_veronikaVoiceSource != null) _veronikaVoiceSource.volume = MasterVolume * VoiceVolume;
            if (_narrationVoiceSource != null) _narrationVoiceSource.volume = MasterVolume * VoiceVolume;
            if (_sfx2DSource != null) _sfx2DSource.volume = MasterVolume * SfxVolume;
            if (_slotLoopSource != null) _slotLoopSource.volume = MasterVolume * SfxVolume * 0.65f;
            for (int i = 0; _sfx3DPool != null && i < _sfx3DPool.Length; i++)
                if (_sfx3DPool[i] != null) _sfx3DPool[i].volume = MasterVolume * SfxVolume * _sfx3DScales[i];

            UpdateOfficeAmbient();
        }

        private void UpdateOfficeAmbient()
        {
            if (_ambientSource == null) return;
            var gsm = GameStateManager.Instance;
            bool shouldPlay = gsm != null && gsm.CurrentScreen == GameScreen.Playing;
            float step = HowToVibeCoder.Core.GameStateManager.UnscaledStep;

            if (shouldPlay)
            {
                if (_ambientSource.clip == null)
                {
                    _ambientSource.clip = LoadSfxClip("office_ambient_loop");
                }
                if (_ambientSource.clip != null && !_ambientSource.isPlaying)
                {
                    _ambientSource.Play();
                }
                _ambientFade = Mathf.MoveTowards(_ambientFade, 1f, step * 1.4f);
            }
            else
            {
                _ambientFade = Mathf.MoveTowards(_ambientFade, 0f, step * 2.2f);
                if (_ambientFade <= 0.001f && _ambientSource.isPlaying)
                {
                    _ambientSource.Stop();
                }
            }

            _ambientSource.volume = MasterVolume * SfxVolume * 0.22f * _ambientFade;
        }

        private void CreateAudioSources()
        {
            _musicSourceA = CreateSource("Music_A", loop: true, spatial: false);
            _musicSourceB = CreateSource("Music_B", loop: true, spatial: false);
            _musicSources = new[] { _musicSourceA, _musicSourceB, CreateSource("Music_C", loop: true, spatial: false) };
            foreach (var source in _musicSources) source.volume = 0f;
            _veronikaVoiceSource = CreateSource("VO_Veronika", loop: false, spatial: false);
            _narrationVoiceSource = CreateSource("VO_Narration", loop: false, spatial: false);
            _sfx2DSource = CreateSource("SFX_2D", loop: false, spatial: false);
            _slotLoopSource = CreateSource("SFX_SlotLoop", loop: true, spatial: false);
            _ambientSource = CreateSource("SFX_OfficeAmbient", loop: true, spatial: false);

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
            MasterVolume = PlayerPrefs.GetFloat("HTVC_Vol_Master", 0.9f);
            MusicVolume = PlayerPrefs.GetFloat("HTVC_Vol_Music", 0.45f);
            SfxVolume = PlayerPrefs.GetFloat("HTVC_Vol_Sfx", 0.85f);
            VoiceVolume = PlayerPrefs.GetFloat("HTVC_Vol_Voice", 0.95f);
        }

        public void SaveVolumePrefs()
        {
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
            if (_veronikaVoiceSource != null && _veronikaVoiceSource.isPlaying) _veronikaVoiceSource.Stop();
            if (_narrationVoiceSource != null && _narrationVoiceSource.isPlaying) _narrationVoiceSource.Stop();
        }

        public void PlayMusic(MusicTrack track)
        {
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
            if (!next.isPlaying) next.Play();
            _activeMusicSource = nextIndex;
            _currentTrack = track;
            _crossfadeT = 0f;
        }

        public void PlaySfx(string clipName, float volumeScale = 1f, float pitch = 1f)
        {
            AudioClip clip = LoadSfxClip(clipName) ?? CreateProceduralFallbackSfx(clipName);
            if (clip == null || _sfx2DSource == null) return;

            _sfx2DSource.pitch = Mathf.Clamp(pitch, 0.5f, 2f);
            _sfx2DSource.PlayOneShot(clip, Mathf.Clamp01(volumeScale));
        }

        public void PlaySfxAtPoint(string clipName, Vector3 worldPos, float volumeScale = 1f, float pitch = 1f)
        {
            AudioClip clip = LoadSfxClip(clipName) ?? CreateProceduralFallbackSfx(clipName);
            if (clip == null) return;

            AudioSource src = Acquire3DSfxSource();
            if (src == null)
            {
                AudioSource.PlayClipAtPoint(clip, worldPos, Mathf.Clamp01(MasterVolume * SfxVolume * volumeScale));
                return;
            }

            src.transform.position = worldPos;
            src.pitch = Mathf.Clamp(pitch, 0.5f, 2f);
            int poolIndex = Array.IndexOf(_sfx3DPool, src);
            if (poolIndex >= 0) _sfx3DScales[poolIndex] = Mathf.Clamp01(volumeScale);
            src.volume = Mathf.Clamp01(MasterVolume * SfxVolume * volumeScale);
            src.clip = clip;
            src.Play();
        }

        private AudioSource Acquire3DSfxSource()
        {
            if (_sfx3DPool == null || _sfx3DPool.Length == 0) return null;
            for (int i = 0; i < _sfx3DPool.Length; i++)
            {
                int idx = (_sfx3DNextIndex + i) % _sfx3DPool.Length;
                var candidate = _sfx3DPool[idx];
                if (candidate != null && !candidate.isPlaying)
                {
                    _sfx3DNextIndex = (idx + 1) % _sfx3DPool.Length;
                    return candidate;
                }
            }

            var fallback = _sfx3DPool[_sfx3DNextIndex % _sfx3DPool.Length];
            _sfx3DNextIndex = (_sfx3DNextIndex + 1) % _sfx3DPool.Length;
            return fallback;
        }

        public float PlayVeronikaVo(string clipName)
        {
            AudioClip clip = LoadVoClip(clipName, LocalizationDB.CurrentLanguage);
            if (clip == null || _veronikaVoiceSource == null) return 0f;
            _veronikaVoiceSource.Stop();
            _veronikaVoiceSource.clip = clip;
            _veronikaVoiceSource.volume = MasterVolume * VoiceVolume;
            _veronikaVoiceSource.Play();
            return clip.length;
        }

        public float PlayComicNarration(int panelOneBased)
        {
            AudioClip clip = LoadVoClip($"vo_comic_{panelOneBased}", LocalizationDB.CurrentLanguage)
                ?? LoadVoClip($"vo_comic_p{panelOneBased}", LocalizationDB.CurrentLanguage);
            if (clip == null || _narrationVoiceSource == null) return 4.5f;
            _narrationVoiceSource.Stop();
            _narrationVoiceSource.clip = clip;
            _narrationVoiceSource.volume = MasterVolume * VoiceVolume;
            _narrationVoiceSource.Play();
            return clip.length;
        }

        public float PlayNarratorVo(string clipName)
        {
            AudioClip clip = LoadVoClip(clipName, LocalizationDB.CurrentLanguage);
            if (clip == null || _narrationVoiceSource == null) return 0f;
            _narrationVoiceSource.Stop();
            _narrationVoiceSource.clip = clip;
            _narrationVoiceSource.volume = MasterVolume * VoiceVolume;
            _narrationVoiceSource.Play();
            return clip.length;
        }

        public void StopComicNarration()
        {
            if (_narrationVoiceSource != null && _narrationVoiceSource.isPlaying)
            {
                _narrationVoiceSource.Stop();
            }
        }

        public float PlayBossVo(string clipName)
        {
            AudioClip clip = LoadVoClip(clipName, LocalizationDB.CurrentLanguage);
            if (clip == null || _narrationVoiceSource == null) return 0f;
            _narrationVoiceSource.Stop();
            _narrationVoiceSource.clip = clip;
            _narrationVoiceSource.volume = MasterVolume * VoiceVolume;
            _narrationVoiceSource.Play();
            return clip.length;
        }

        public void StartSlotLoop()
        {
            if (_slotLoopSource == null) return;
            AudioClip clip = LoadSfxClip("case_tick") ?? CreateProceduralFallbackSfx("case_tick");
            if (clip == null) return;
            _slotLoopSource.clip = clip;
            _slotLoopSource.Play();
        }

        public void StopSlotLoop()
        {
            if (_slotLoopSource != null && _slotLoopSource.isPlaying)
            {
                _slotLoopSource.Stop();
            }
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

            if (clip != null) _sfxCache[clipName] = clip;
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
                        samples[i] = BitConverter.ToSingle(data, dataOffset