#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using HowToVibeCoder.Audio;
using HowToVibeCoder.Core;
using HowToVibeCoder.Entities;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace HowToVibeCoder.Editor
{
    // Run in a normal audio-enabled Editor process without -quit or -noaudio.
    // The output listener is muted; the DSP and real source sample clocks still run.
    // This verifies runtime behavior, not subjective sound quality or a complete campaign run.
    public static class StudioAudioRegressionValidator
    {
        [Serializable] sealed class Report
        {
            public string utc, status = "RUNNING", failure;
            public float audioListenerVolume;
            public List<string> checks = new(), errors = new();
            public List<int> musicSamples = new();
        }
        static Report report;
        static StudioAudioSystem A => StudioAudioSystem.Instance;
        static GameStateManager G => GameStateManager.Instance;
        static AudioSource[] Sources(string name)
        {
            var field = typeof(StudioAudioSystem).GetField(name, BindingFlags.NonPublic | BindingFlags.Instance)
                ?? throw new MissingFieldException(nameof(StudioAudioSystem), name);
            if (!A || !(field.GetValue(A) is AudioSource[] sources) || sources.Length == 0 || sources.Any(s => !s))
                throw new InvalidOperationException($"Audio pool {name} is missing, empty or contains a destroyed source.");
            return sources;
        }
        static AudioSource[] Sources2 => Sources("_sfx2DPool");
        static AudioSource[] Sources3 => Sources("_sfx3DPool");
        static AudioSource Music(string cue) => Sources("_musicSources").FirstOrDefault(s =>
            s.clip && s.clip.name == cue && s.isPlaying)
            ?? throw new InvalidOperationException("Office music is missing from the music sources.");
        static MethodInfo RequireMethod(string name, BindingFlags scope) =>
            typeof(StudioAudioSystem).GetMethod(name, BindingFlags.NonPublic | scope)
            ?? throw new MissingMethodException(nameof(StudioAudioSystem), name);
        static void Check(bool condition, string description)
        {
            if (!condition) throw new InvalidOperationException(description);
            report.checks.Add(description);
        }
        static bool SameAudio(AudioClip expected, AudioClip actual)
        {
            if (!expected || !actual || expected.samples != actual.samples || expected.channels != actual.channels || expected.frequency != actual.frequency) return false;
            if (ReferenceEquals(expected, actual)) return true;
            var a = new float[expected.samples * expected.channels];
            var b = new float[a.Length];
            return expected.GetData(a, 0) && actual.GetData(b, 0) && a.SequenceEqual(b);
        }
        static void OnLog(string text, string stack, LogType type)
        {
            if (type == LogType.Error || type == LogType.Exception || type == LogType.Assert) report.errors.Add(text + "\n" + stack);
        }
        static async Task WaitUntil(Func<bool> ready, double seconds, string reason)
        {
            double deadline = EditorApplication.timeSinceStartup + seconds;
            while (!ready())
            {
                if (EditorApplication.timeSinceStartup >= deadline)
                    throw new TimeoutException($"{reason} (after {seconds}s; scene={SceneManager.GetActiveScene().name}, playing={Application.isPlaying}, frame={Time.frameCount})");
                await Task.Delay(20);
            }
        }
        static async Task Delay(int milliseconds)
        {
            int before = Time.frameCount;
            await Task.Delay(milliseconds);
            await WaitUntil(() => Time.frameCount != before, 5, "Player frames stopped during audio check");
        }
        static async Task VerifyPause(GameScreen pauseScreen)
        {
            G.HasStartedShift = true;
            G.SetScreen(GameScreen.Playing, true);
            A.PlaySfx("office_ambient_loop", .2f, .8f);
            A.PlaySfxAtPoint("office_ambient_loop", Vector3.zero, .2f, 1.2f);
            Check(A.PlayVeronikaVo("vo_veronika_intro") > .7f, "Veronika fixture resolves a real voice clip");
            Check(A.PlayNarratorVo("vo_petrovich_quarantine") > .7f, "Narrator fixture resolves a real voice clip");
            var tracked = new[] { Sources2.Last(s => s.isPlaying), Sources3.Last(s => s.isPlaying), A.VeronikaVoiceSource, A.NarrationVoiceSource };
            if (tracked.Any(s => !s))
                throw new InvalidOperationException("Missing voice or SFX source before " + pauseScreen);
            await Delay(160);
            Check(tracked.All(s => s.timeSamples > 0), "VO, 2D and 3D source clocks advance before " + pauseScreen);
            G.SetScreen(pauseScreen, true);
            await Delay(120);
            var positions = tracked.Select(s => s.timeSamples).ToArray();
            await Delay(260);
            Check(tracked.Select((s, i) => s.timeSamples == positions[i] && !s.isPlaying).All(v => v), pauseScreen + " freezes VO, 2D and spatial sample clocks");
            A.PlaySfx("ui_click");
            Check(Sources2.Any(s => s.clip && s.clip.name == "ui_click" && s.isPlaying), "UI clicks remain usable during " + pauseScreen);
            G.SetScreen(GameScreen.Playing, true);
            await Delay(200);
            Check(tracked.Select((s, i) => s.isPlaying && s.timeSamples > positions[i]).All(v => v), pauseScreen + " resumes each source from its paused position");
            A.StopComicNarration();
            foreach (var source in Sources2.Concat(Sources3)) source.Stop();
        }
        static async Task<AudioSource> VerifyFloor(string sceneName, int floor, string ambient, int ownerId, AudioSource oldMusic, string cue)
        {
            int oldSample = oldMusic.timeSamples;
            var load = SceneManager.LoadSceneAsync(sceneName, LoadSceneMode.Single)
                ?? throw new InvalidOperationException("Could not start scene load: " + sceneName);
            await WaitUntil(() => load.isDone && G != null && G.CurrentFloor == floor, 60, sceneName + " did not load");
            G.SetScreen(GameScreen.Playing, true);
            A.PlayMusic(MusicTrack.Office90s);
            await Delay(300);
            Check(A.GetInstanceID() == ownerId, "The same dedicated audio owner survives " + sceneName);
            var incoming = Music(cue);
            Check(Sources("_musicSources").Contains(oldMusic) && incoming != oldMusic,
                "Persistent audio decks crossfade into " + cue);
            Check(oldMusic.isPlaying && oldMusic.timeSamples > oldSample,
                "The outgoing clock continues across the load of " + sceneName);
            await WaitUntil(() => !oldMusic.isPlaying && incoming.timeSamples > 0, 5,
                "Music transition did not complete on " + sceneName);
            int sample = incoming.timeSamples;
            A.PlayMusic(MusicTrack.Office90s);
            await Delay(200);
            Check(Music(cue) == incoming && incoming.timeSamples > sample,
                "Repeated play request keeps the department sample position: " + cue);
            Check(G.gameObject.scene.name == sceneName && G.gameObject != A.gameObject, "New scene Systems remains scene-local and intact in " + sceneName);
            Check(A.transform.parent == null && A.gameObject.GetComponents<MonoBehaviour>().Length == 1, "Persistent root contains only the audio manager in " + sceneName);
            await WaitUntil(() => Sources("_ambientSources").Any(s => s.clip && s.clip.name == ambient && s.isPlaying), 5, "Missing department ambience " + ambient);
            Check(true, "Distinct department ambience resolves: " + ambient);
            report.musicSamples.Add(incoming.timeSamples);
            return incoming;
        }
        static async Task VerifyReception()
        {
            var load = SceneManager.LoadSceneAsync("Floor1_Entropic", LoadSceneMode.Single);
            await WaitUntil(() => load.isDone && G && G.CurrentFloor == 1 && VeronikaBoothController.Instance,
                60, "Reception did not load");
            var booth = VeronikaBoothController.Instance;
            var voice = A.VeronikaVoiceSource;
            G.MetVeronika = true;
            foreach (var language in new[] { "ru", "en", "zh" })
            {
                LocalizationDB.SetLanguage(language);
                var bank = language == "zh" ? "en" : language;
                bool Speaking(string id) => voice.isPlaying && voice.clip == GameAssetRegistry.Instance.GetVoAudio(bank, id);
                for (int visit = 1; visit <= 2; visit++)
                {
                    G.SetScreen(GameScreen.Playing, true);
                    int cash = G.Cash;
                    booth.Interact(null);
                    await Delay(100);
                    Check(G.CurrentScreen == GameScreen.Shop && Speaking("vo_veronika_shop_open") && G.Cash == cash,
                        $"{language} shop visit {visit}: arsenal greeting, no bounty");
                }
                foreach (bool shiny in new[] { false, true })
                {
                    G.SetScreen(GameScreen.Playing, true);
                    var npc = new GameObject("ReceptionVoiceFixture").AddComponent<VibeCoderNPC>();
                    npc.Species = GameStateManager.VibeCoderSpecies[0];
                    npc.IsShiny = shiny;
                    G.CarriedCoder = npc;
                    int sold = G.TotalCodersSoldToHr;
                    booth.Interact(null);
                    await Delay(100);
                    Check(!G.CarriedCoder && G.TotalCodersSoldToHr == sold + 1 &&
                        G.CurrentScreen == (shiny ? GameScreen.SlotMachine : GameScreen.Playing) &&
                        Speaking(shiny ? "vo_veronika_slot_spin" : "vo_veronika_tarot_1"),
                        $"{language} turn-in selects the correct line and screen (shiny={shiny})");
                    if (shiny && language == "ru")
                    {
                        await WaitUntil(() => G.Slot.Revealed, 12, "777 did not reveal");
                        Check(Speaking("vo_veronika_slot_spin") && Sources2.Any(s => s.isPlaying && s.clip &&
                            (s.clip.name == "slot_win_fanfare" || s.clip.name == "slot_win_jackpot") && s.volume < .4f),
                            "777 reveal ducks the win cue under the end of the line");
                    }
                }
            }
        }
        public static async void Run()
        {
            if (report != null)
            {
                Debug.LogWarning("[StudioAudioRegression] A validation run is already active.");
                return;
            }
            report = new Report { utc = DateTime.UtcNow.ToString("o") };
            bool requestedPlayMode = false;
            var cleanup = new List<Action>();
            Application.logMessageReceived += OnLog;
            try
            {
                Check(!Application.isPlaying && !EditorApplication.isPlayingOrWillChangePlaymode, "Validator starts outside Play Mode");
                Check(!Environment.GetCommandLineArgs().Contains("-noaudio"), "Real audio engine is enabled");
                Check(!Environment.GetCommandLineArgs().Contains("-quit"), "Editor stays alive for asynchronous audio verification");
                bool originalOptionsEnabled = EditorSettings.enterPlayModeOptionsEnabled;
                var originalOptions = EditorSettings.enterPlayModeOptions;
                bool listenerPaused = AudioListener.pause;
                string[] keys = { "HTVC_Vol_Master", "HTVC_Vol_Music", "HTVC_Vol_Sfx", "HTVC_Vol_Voice" };
                var prefs = keys.Concat(new[] { "HTVC_FOV", "HTVC_MouseSens" }).ToDictionary(k => k, k => (exists: PlayerPrefs.HasKey(k), value: PlayerPrefs.GetFloat(k)));
                var intPrefs = new[] { "HTVC_ResW", "HTVC_ResH", "HTVC_Fullscreen", "HTVC_VSync", "HTVC_Quality" }
                    .ToDictionary(k => k, k => (exists: PlayerPrefs.HasKey(k), value: PlayerPrefs.GetInt(k)));
                bool languageExists = PlayerPrefs.HasKey("HTVC_Language"); string language = PlayerPrefs.GetString("HTVC_Language", "ru");
                string save = Path.Combine(Application.persistentDataPath, "htvc_floor1_save.json");
                var files = new[] { save, save + ".bak", save + ".tmp" }.ToDictionary(p => p, p => File.Exists(p) ? File.ReadAllBytes(p) : null);
                var testScene = AssetDatabase.LoadAssetAtPath<SceneAsset>("Assets/Scenes/Floor2_HR.unity");
                if (!testScene) throw new InvalidOperationException("Audio test scene Floor2_HR is missing.");
                var originalStartScene = EditorSceneManager.playModeStartScene;
                cleanup.Add(() => EditorSceneManager.playModeStartScene = originalStartScene);
                cleanup.Add(() => AudioListener.volume = 0f);
                cleanup.Add(() => AudioListener.pause = listenerPaused);
                cleanup.Add(() => EditorSettings.enterPlayModeOptions = originalOptions);
                cleanup.Add(() => EditorSettings.enterPlayModeOptionsEnabled = originalOptionsEnabled);
                foreach (var p in prefs)
                    cleanup.Add(() => { if (p.Value.exists) PlayerPrefs.SetFloat(p.Key, p.Value.value); else PlayerPrefs.DeleteKey(p.Key); });
                foreach (var p in intPrefs)
                    cleanup.Add(() => { if (p.Value.exists) PlayerPrefs.SetInt(p.Key, p.Value.value); else PlayerPrefs.DeleteKey(p.Key); });
                cleanup.Add(() => LocalizationDB.SetLanguage(language));
                cleanup.Add(() => { if (languageExists) PlayerPrefs.SetString("HTVC_Language", language); else PlayerPrefs.DeleteKey("HTVC_Language"); });
                cleanup.Add(PlayerPrefs.Save);
                foreach (var p in files)
                    cleanup.Add(() =>
                    {
                        if (p.Value != null) File.WriteAllBytes(p.Key, p.Value);
                        else if (File.Exists(p.Key)) File.Delete(p.Key);
                    });
                EditorSettings.enterPlayModeOptionsEnabled = true;
                EditorSettings.enterPlayModeOptions = EnterPlayModeOptions.DisableDomainReload;
                PlayerPrefs.SetFloat(keys[0], float.NaN); PlayerPrefs.SetFloat(keys[1], float.PositiveInfinity);
                PlayerPrefs.SetFloat(keys[2], -2f); PlayerPrefs.SetFloat(keys[3], 8f);
                AudioListener.volume = 0f; AudioListener.pause = false;
                report.audioListenerVolume = AudioListener.volume;
                EditorSceneManager.playModeStartScene = testScene;
                requestedPlayMode = true;
                EditorApplication.EnterPlaymode();
                await WaitUntil(() => Application.isPlaying && A != null && G != null, 60, "Audio scene did not enter Play Mode");
                await Delay(150);
                Check(A.MasterVolume == .82f && A.MusicVolume == .55f && A.SfxVolume == 0f && A.VoiceVolume == 1f, "Nonfinite and out-of-range stored volumes normalize on load");
                A.MasterVolume = float.NegativeInfinity; A.MusicVolume = float.NaN; A.SfxVolume = 10; A.VoiceVolume = -1;
                A.SaveVolumePrefs();
                Check(PlayerPrefs.GetFloat(keys[0]) == .82f && PlayerPrefs.GetFloat(keys[1]) == .55f && PlayerPrefs.GetFloat(keys[2]) == 1f && PlayerPrefs.GetFloat(keys[3]) == 0f, "Save writes only finite clamped volumes");
                A.MasterVolume = .82f; A.MusicVolume = .55f; A.SfxVolume = .85f; A.VoiceVolume = .95f;
                LocalizationDB.SetLanguage("ru"); G.SetScreen(GameScreen.Playing, true);
                // Editor file fallback can hide missing registry links. Verify identity before testing routing.
                var voices = GameAssetRegistry.Instance;
                foreach (string voiceId in ShippingVoices.ReadIds())
                {
                    var ru = voices.GetVoAudio("ru", voiceId);
                    var en = voices.GetVoAudio("en", voiceId);
                    Check(ru && en && ru != en &&
                        AssetDatabase.GetAssetPath(ru) == $"Assets/Audio/VO/ru/{voiceId}.wav" &&
                        AssetDatabase.GetAssetPath(en) == $"Assets/Audio/VO/en/{voiceId}.wav" &&
                        A.LoadVoClip(voiceId, "ru") == ru && A.LoadVoClip(voiceId, "en") == en &&
                        A.LoadVoClip(voiceId, "zh") == en, "Bundled RU/EN and ZH fallback: " + voiceId);
                }
                // A virtual RU-only take exercises the last fallback without moving any source WAV.
                var voiceCache = (Dictionary<string, Dictionary<string, AudioClip>>)typeof(StudioAudioSystem)
                    .GetField("_voCacheByLang", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(A);
                string probe = "__ru_only_" + Guid.NewGuid().ToString("N");
                var reference = voices.GetVoAudio("ru", "vo_veronika_intro");
                voiceCache["ru"].Add(probe, reference);
                try
                {
                    Check(reference && A.LoadVoClip(probe, "zh") == reference &&
                        A.LoadVoClip(probe, "en") == reference, "Missing EN voice falls back to RU for ZH and EN");
                }
                finally
                {
                    foreach (var bank in voiceCache.Values) bank.Remove(probe);
                }
                A.PlaySfx("office_ambient_loop", .25f, .6f);
                var first = Sources2.First(s => s.isPlaying && s.clip && s.clip.name == "office_ambient_loop");
                A.PlaySfx("office_ambient_loop", .5f, 1.6f);
                var second = Sources2.First(s => s.isPlaying && s != first && s.clip && s.clip.name == "office_ambient_loop");
                Check(first.pitch == .6f && second.pitch == 1.6f, "Overlapping 2D sounds keep independent pitch");
                await Delay(180);
                Check(first.timeSamples > 0 && second.timeSamples > first.timeSamples, "Independent pitches produce distinct real sample rates");
                Check(Math.Abs(second.volume - first.volume * 2f) < .001f, "Overlapping 2D sounds keep independent volume scales");
                first.Stop(); second.Stop();
                var loadSfx = RequireMethod("LoadSfxClip", BindingFlags.Instance);
                var loadExact = RequireMethod("TryLoadSfxExact", BindingFlags.Static);
                foreach (string name in new[] { "belt_whip", "galley_whack", "slot_win_jackpot", "lift_motor", "footstep_carpet_1", "footstep_carpet_2", "footstep_marble_1", "footstep_marble_2", "land_thud", "ui_hover", "ui_click", "uzi_shot", "uzi_shot_02", "uzi_shot_03", "shotgun_blast", "shotgun_blast_02", "shotgun_blast_03", "tarot_cash", "shiny_sparkle", "glass_break", "fist_punch", "toilet_flush", "slot_win_fanfare" })
                {
                    var source = (AudioClip)loadExact.Invoke(null, new object[] { name });
                    if (source == null && (name.EndsWith("_02") || name.EndsWith("_03"))) continue;
                    Check(SameAudio(source, (AudioClip)loadSfx.Invoke(A, new object[] { name })), name + " uses its unmodified source clip");
                }
                foreach (var pair in new[] { ("solder_zap", "solder_sizzle"), ("bait_deploy", "macbook_bait") })
                {
                    var expected = (AudioClip)loadExact.Invoke(null, new object[] { pair.Item1 }) ?? (AudioClip)loadExact.Invoke(null, new object[] { pair.Item2 });
                    Check(SameAudio(expected, (AudioClip)loadSfx.Invoke(A, new object[] { pair.Item1 })), pair.Item1 + " resolves its authored clip or clean fallback");
                }
                var resolveSfx = RequireMethod("ResolvePlaybackSfx", BindingFlags.Instance);
                Check(resolveSfx.Invoke(A, new object[] { "__missing_audio_regression_fixture__" }) == null, "Missing SFX returns null instead of a synthesized beep");
                A.PlaySfx("glass_break");
                Check(Sources2.Any(s => s.isPlaying && s.clip && s.clip.name == "glass_break" && s.clip.length > 1f), "Glass resolves the real 1.3-second shatter asset, never a procedural beep");
                var overrideClip = A.LoadVoClip("vo_petrovich_quarantine", "ru");
                if (!overrideClip) throw new InvalidOperationException("Missing vo_petrovich_quarantine clip for the explicit spatial override.");
                A.PlaySfxAtPoint(overrideClip, new Vector3(3, 2, 1), .2f, .9f);
                Check(Sources3.Any(s => s.clip == overrideClip && s.spatialBlend == 1f && s.transform.position == new Vector3(3, 2, 1)), "Explicit clip overrides use the tracked spatial pool");
                foreach (var s in Sources2.Concat(Sources3)) s.Stop();
                await VerifyPause(GameScreen.Pause);
                await VerifyPause(GameScreen.Settings);
                A.PlayNarratorVo("vo_petrovich_quarantine"); G.SetScreen(GameScreen.Pause, true); await Delay(100);
                A.StopComicNarration(); G.SetScreen(GameScreen.Playing, true); await Delay(100);
                Check(!A.NarrationVoiceSource.isPlaying, "Stopping paused narration cannot revive it on resume");
                A.PlayMusic(MusicTrack.Office90s); await Delay(200);
                int id = A.GetInstanceID(); var deck = Music("music_office_90s");
                var shared = new GameObject("DuplicateSceneSystemsFixture"); shared.AddComponent<BoxCollider>(); shared.AddComponent<StudioAudioSystem>();
                await Delay(80);
                Check(shared && shared.GetComponent<BoxCollider>() && !shared.GetComponent<StudioAudioSystem>(), "Duplicate audio component leaves shared Systems object and sibling components intact");
                Object.Destroy(shared);
                deck = await VerifyFloor("Floor3_Fintech", 3, "department_gpu_ambient", id, deck, "music_clearing");
                deck = await VerifyFloor("Floor4_Security", 4, "department_security_ambient", id, deck, "music_signature");
                await VerifyFloor("Floor2_HR", 2, "department_design_ambient", id, deck, "music_queue");
                Check(Object.FindObjectsByType<StudioAudioSystem>(FindObjectsSortMode.None).Length == 1, "Only one audio owner remains after three scene loads");
                await VerifyReception();
                Check(AudioListener.volume == 0f, "Output AudioListener stays muted at 0.0 throughout audio verification");
                Check(report.errors.Count == 0, "No runtime errors or assertions during audio verification");
                report.audioListenerVolume = AudioListener.volume;
                report.status = "PASS";
            }
            catch (Exception ex) { RecordFailure(ex); }
            finally
            {
                try
                {
                    if (requestedPlayMode && (Application.isPlaying || EditorApplication.isPlayingOrWillChangePlaymode))
                    {
                        EditorApplication.ExitPlaymode();
                        await WaitUntil(() => !Application.isPlaying && !EditorApplication.isPlayingOrWillChangePlaymode, 30, "Play Mode did not exit");
                    }
                }
                catch (Exception ex) { RecordFailure(ex); }
                foreach (var restore in cleanup)
                {
                    try { restore(); }
                    catch (Exception ex) { RecordFailure(ex); }
                }
                Application.logMessageReceived -= OnLog;
                if (report.errors.Count > 0) report.status = "FAIL";
                try
                {
                    string path = Path.GetFullPath(Path.Combine(Application.dataPath, "../Logs/studio-audio-regression.json"));
                    Directory.CreateDirectory(Path.GetDirectoryName(path)); File.WriteAllText(path, JsonUtility.ToJson(report, true));
                }
                catch (Exception ex) { RecordFailure(ex); Debug.LogException(ex); }
                Debug.Log("[StudioAudioRegression] " + report.status + ": " + report.checks.Count + " checks");
                bool passed = report.status == "PASS";
                report = null;
                if (Application.isBatchMode) EditorApplication.Exit(passed ? 0 : 1);
            }
        }

        static void RecordFailure(Exception ex)
        {
            report.status = "FAIL";
            report.failure = string.IsNullOrEmpty(report.failure) ? ex.ToString() : report.failure + "\n" + ex;
        }
    }
}
#endif
