from pathlib import Path
base=Path(__file__).parent
s=(base/'backup/StudioAudioSystem.cs').read_text(encoding='utf-8-sig')
s=s.replace('using UnityEngine;', 'using UnityEngine;\nusing UnityEngine.SceneManagement;')
s=s.replace('private AudioSource _sfx2DSource;', '''private const int Sfx2DPoolSize = 16;
        private AudioSource[] _sfx2DPool;
        private readonly float[] _sfx2DScales = new float[Sfx2DPoolSize];
        private int _sfx2DNextIndex;
        private readonly HashSet<AudioSource> _pausedSources = new HashSet<AudioSource>();
        private bool _gameplayPaused;
        private bool _initialized;
        private static bool _creatingPersistentOwner;''')
s=s.replace('private AudioSource _ambientSource;\n        private float _ambientFade;', '''private AudioSource[] _ambientSources;
        private readonly float[] _ambientGains = new float[2];
        private int _activeAmbientSource;
        private int _ambientFloor;''')
start=s.index('        private void Awake()')
end=s.index('        private void Update()',start)
s=s[:start]+'''        private void Awake()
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
            MasterVolume = Unit(MasterVolume, 0.9f);
            MusicVolume = Unit(MusicVolume, 0.45f);
            SfxVolume = Unit(SfxVolume, 0.85f);
            VoiceVolume = Unit(VoiceVolume, 0.95f);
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

''' + s[end:]
s=s.replace('''        private void Update()
        {
''','''        private void Update()
        {
            if (!_initialized) return;
            NormalizeVolumes();
            ApplyGameplayPause(ShouldPauseGameplay());
''')
s=s.replace('if (_sfx2DSource != null) _sfx2DSource.volume = MasterVolume * SfxVolume;', '''for (int i = 0; _sfx2DPool != null && i < _sfx2DPool.Length; i++)
                if (_sfx2DPool[i] != null) _sfx2DPool[i].volume = MasterVolume * SfxVolume * _sfx2DScales[i];''')
start=s.index('        private void UpdateOfficeAmbient()')
end=s.index('        private void CreateAudioSources()',start)
s=s[:start]+'''        private void UpdateOfficeAmbient()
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

''' + s[end:]
s=s.replace('_sfx2DSource = CreateSource("SFX_2D", loop: false, spatial: false);','''_sfx2DPool = new AudioSource[Sfx2DPoolSize];
            for (int i = 0; i < Sfx2DPoolSize; i++)
                _sfx2DPool[i] = CreateSource($"SFX_2D_{i}", loop: false, spatial: false);''')
s=s.replace('_ambientSource = CreateSource("SFX_OfficeAmbient", loop: true, spatial: false);','''_ambientSources = new[] { CreateSource("Ambient_A", loop: true, spatial: false), CreateSource("Ambient_B", loop: true, spatial: false) };
            foreach (var source in _ambientSources) source.volume = 0f;''')
s=s.replace('VoiceVolume = PlayerPrefs.GetFloat("HTVC_Vol_Voice", 0.95f);','VoiceVolume = PlayerPrefs.GetFloat("HTVC_Vol_Voice", 0.95f);\n            NormalizeVolumes();')
s=s.replace('public void SaveVolumePrefs()\n        {','public void SaveVolumePrefs()\n        {\n            NormalizeVolumes();')
start=s.index('        private void HandleLanguageChanged(')
end=s.index('        public void PlayMusic(',start)
s=s[:start]+'''        private void HandleLanguageChanged(string newLang)
        {
            StopSource(_veronikaVoiceSource);
            StopSource(_narrationVoiceSource);
        }

'''+s[end:]
s=s.replace('public void PlayMusic(MusicTrack track)\n        {','''public void PlayMusic(MusicTrack track)
        {
            if (!_initialized) { if (Instance != null && Instance != this) Instance.PlayMusic(track); return; }
            if (track == MusicTrack.MainMenu && CampaignLiftTransition.IsActive) return;''')
start=s.index('        public void PlaySfx(')
end=s.index('        public float PlayVeronikaVo(',start)
s=s[:start]+'''        public void PlaySfx(string clipName, float volumeScale = 1f, float pitch = 1f)
        {
            if (!_initialized) return;
            AudioClip clip = LoadSfxClip(clipName) ?? CreateProceduralFallbackSfx(clipName);
            if (clip == null) return;
            NormalizeVolumes();
            ApplyGameplayPause(ShouldPauseGameplay());
            AudioSource source = AcquireSfxSource(_sfx2DPool, ref _sfx2DNextIndex);
            if (source == null) return;
            int index = Array.IndexOf(_sfx2DPool, source);
            _sfx2DScales[index] = Unit(volumeScale, 1f);
            source.pitch = SafePitch(pitch);
            source.volume = MasterVolume * SfxVolume * _sfx2DScales[index];
            source.clip = clip;
            source.Play();
            bool ui = clipName == "ui_click" || clipName == "ui_hover";
            if (_gameplayPaused && !ui) PauseSource(source);
        }

        public void PlaySfxAtPoint(string clipName, Vector3 worldPos, float volumeScale = 1f, float pitch = 1f)
        {
            if (!_initialized) return;
            AudioClip clip = LoadSfxClip(clipName) ?? CreateProceduralFallbackSfx(clipName);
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
            source.volume = MasterVolume * SfxVolume * _sfx3DScales[index];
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

''' + s[end:]
s=s.replace('_veronikaVoiceSource.Stop();','StopSource(_veronikaVoiceSource);').replace('_narrationVoiceSource.Stop();','StopSource(_narrationVoiceSource);')
for source in ['_veronikaVoiceSource','_narrationVoiceSource']:
    s=s.replace(source+'.Play();',source+'.Play();\n            if (ShouldPauseGameplay()) PauseSource('+source+');')
    s=s.replace('StopSource('+source+');\n            '+source+'.clip = clip;', 'StopSource('+source+');\n            NormalizeVolumes();\n            '+source+'.clip = clip;')
for method,source in [('StopComicNarration','_narrationVoiceSource'),('StopSlotLoop','_slotLoopSource')]:
    start=s.index('        public void '+method+'()')
    end=s.index('\n        ',s.index('\n        }',start)+10)
    s=s[:start]+f'''        public void {method}()
        {{
            StopSource({source});
        }}
''' + s[end:]
s=s.replace('_slotLoopSource.Play();','StopSource(_slotLoopSource);\n            _slotLoopSource.Play();\n            if (ShouldPauseGameplay()) PauseSource(_slotLoopSource);')
s=s.replace('if (string.IsNullOrEmpty(clipName)) return null;\n            const int sr', '''// Broken glass must resolve to the authored multilayer shatter asset.
            // A generic beep is never an acceptable substitute for this effect.
            if (string.IsNullOrEmpty(clipName) || clipName == "glass_break") return null;
            const int sr''')
(base/'StudioAudioSystem.cs').write_text(s,encoding='utf-8')
print('Created staged StudioAudioSystem.cs')
