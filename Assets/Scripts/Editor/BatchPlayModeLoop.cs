using System;
using System.IO;
using System.Threading.Tasks;
using System.Reflection;
using System.Runtime.InteropServices;
using UnityEditor;
using UnityEngine;

namespace HowToVibeCoder.Editor
{
    // Async validators run without -quit. Let Unity return from executeMethod
    // and finish each editor tick before the next one (including its Temp allocator).
    internal sealed class ReviewPlaySession : IAsyncDisposable
    {
        private readonly bool configured = EditorSettings.enterPlayModeOptionsEnabled;
        private readonly EnterPlayModeOptions options = EditorSettings.enterPlayModeOptions;
        private readonly IDisposable silence;

        internal ReviewPlaySession()
        {
            if (!Application.isBatchMode || Array.IndexOf(Environment.GetCommandLineArgs(), "-quit") >= 0)
                throw new InvalidOperationException("Run the review in batch mode without -quit.");
            BatchPlayModeLoop.SilenceAudio();
            silence = BatchPlayModeLoop.BeginSilentAudioScope();
            EditorSettings.enterPlayModeOptions = EnterPlayModeOptions.DisableDomainReload;
            EditorSettings.enterPlayModeOptionsEnabled = true;
        }

        private static Task WaitUntil(Func<bool> ready)
        {
            var pending = new TaskCompletionSource<bool>();
            double deadline = EditorApplication.timeSinceStartup + 40;
            void Poll()
            {
                bool done = ready();
                if (!done && EditorApplication.timeSinceStartup < deadline) return;
                EditorApplication.update -= Poll;
                if (done) pending.SetResult(true);
                else pending.SetException(new TimeoutException("Timed out waiting for a Play Mode transition or frame."));
            }
            EditorApplication.update += Poll;
            return pending.Task;
        }

        internal async Task Enter()
        {
            EditorApplication.EnterPlaymode();
            await WaitUntil(() => Application.isPlaying);
            BatchPlayModeLoop.MuteAudio();
            Time.captureDeltaTime = .05f;
            Time.fixedDeltaTime = .05f;
        }

        internal async Task Frames(int count)
        {
            for (int i = 0; i < count; i++)
            {
                int frame = Time.frameCount;
                EditorApplication.QueuePlayerLoopUpdate();
                await WaitUntil(() => Time.frameCount != frame);
                if (AudioListener.volume != 0f || !AudioListener.pause)
                {
                    BatchPlayModeLoop.MuteAudio();
                    throw new InvalidOperationException("Mute changed during a review frame.");
                }
            }
        }

        public async ValueTask DisposeAsync()
        {
            try
            {
                BatchPlayModeLoop.MuteAudio();
                EditorApplication.ExitPlaymode();
                await WaitUntil(() => !EditorApplication.isPlayingOrWillChangePlaymode);
            }
            finally
            {
                EditorSettings.enterPlayModeOptions = options;
                EditorSettings.enterPlayModeOptionsEnabled = configured;
                silence.Dispose();
            }
        }
    }

    // -quit runs immediately after executeMethod. EnterPlaymode alone only schedules
    // the transition; awaiting EditorApplication.update here would never advance it.
    // Pump the pinned editor's own main-thread tick, not copies of Update or Awake.
    internal sealed class BatchPlayModeLoop : IDisposable
    {
        [DllImport("kernel32", CharSet=CharSet.Unicode)] static extern IntPtr GetModuleHandle(string module);
        [DllImport("dbghelp", CharSet=CharSet.Unicode)] static extern bool SymInitializeW(IntPtr session,string path,bool invade);
        [DllImport("dbghelp", CharSet=CharSet.Unicode)] static extern ulong SymLoadModuleExW(IntPtr session,IntPtr file,string image,string module,ulong address,uint size,IntPtr data,uint flags);
        [DllImport("dbghelp", CharSet=CharSet.Ansi)] static extern bool SymFromName(IntPtr session,string name,IntPtr symbol);
        [DllImport("dbghelp")] static extern bool SymCleanup(IntPtr session);
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate IntPtr ApplicationPointer();
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate void EditorTick(IntPtr app);
        private IntPtr _session;
        private readonly IntPtr _app;
        private readonly EditorTick _tick;
        private readonly bool _configured = EditorSettings.enterPlayModeOptionsEnabled;
        private readonly EnterPlayModeOptions _options = EditorSettings.enterPlayModeOptions;

        internal BatchPlayModeLoop()
        {
            if (!Application.isBatchMode || Application.platform != RuntimePlatform.WindowsEditor ||
                Application.unityVersion != "6000.3.29f1")
                throw new InvalidOperationException("Requires the project's pinned Windows batch editor.");
            SilenceAudio();
            string dir = EditorApplication.applicationContentsPath + "/..";
            IntPtr module = GetModuleHandle("Unity.dll");
            if (module == IntPtr.Zero) throw new InvalidOperationException("Unity.dll is not loaded.");
            _session = Marshal.AllocHGlobal(1);
            bool initialized = false;
            try
            {
                initialized = SymInitializeW(_session, Path.GetFullPath(dir), false);
                if (!initialized || SymLoadModuleExW(_session, IntPtr.Zero, Path.GetFullPath(dir + "/Unity.dll"),
                        "HTVCEditor", (ulong)module.ToInt64(), 0, IntPtr.Zero, 0) == 0)
                    throw new InvalidOperationException("Shipped Unity editor symbols unavailable.");
                _app = Resolve<ApplicationPointer>("GetApplicationPtr")();
                if (_app == IntPtr.Zero) throw new InvalidOperationException("No editor application.");
                _tick = Resolve<EditorTick>("Application::TickTimer");
                EditorSettings.enterPlayModeOptions = EnterPlayModeOptions.DisableDomainReload;
                EditorSettings.enterPlayModeOptionsEnabled = true;
            }
            catch
            {
                if (initialized) SymCleanup(_session);
                Marshal.FreeHGlobal(_session);
                throw;
            }
        }

        private T Resolve<T>(string name) where T : Delegate
        {
            // Windows SDK SYMBOL_INFO, x64 ABI: sizeof 88, Address at 56, MaxNameLen at 80.
            IntPtr info = Marshal.AllocHGlobal(1104);
            try
            {
                Marshal.Copy(new byte[1104],0,info,1104);
                Marshal.WriteInt32(info,88);
                Marshal.WriteInt32(info,80,1024);
                if (!SymFromName(_session,"HTVCEditor!"+name,info))
                    throw new MissingMethodException(name);
                IntPtr address = new IntPtr(Marshal.ReadInt64(info,56));
                if (address == IntPtr.Zero) throw new MissingMethodException(name);
                return Marshal.GetDelegateForFunctionPointer<T>(address);
            }
            finally { Marshal.FreeHGlobal(info); }
        }

        public void Enter()
        {
            if (_session == IntPtr.Zero) throw new ObjectDisposedException(nameof(BatchPlayModeLoop));
            SilenceAudio();
            EditorApplication.EnterPlaymode();
            for (int i=0; !Application.isPlaying && i<200; i++) Tick();
            if (!Application.isPlaying) throw new InvalidOperationException("Play Mode did not start.");
            SilenceAudio();
            Time.captureDeltaTime = .05f;
            Time.fixedDeltaTime = .05f;
        }

        internal static void MuteAudio()
        {
            AudioListener.volume = 0f;
            AudioListener.pause = true;
        }

        internal static void SilenceAudio()
        {
            MuteAudio();
            if (!Array.Exists(Environment.GetCommandLineArgs(), arg => arg == "-noaudio"))
                throw new InvalidOperationException("Silent verification requires -noaudio.");
        }

        // Editor preview audio can bypass AudioListener. Keep both muted while a scene
        // is opened/inspected, without changing the user's interactive audio settings.
        internal static IDisposable BeginSilentAudioScope() => new SilentAudioScope();

        private sealed class SilentAudioScope : IDisposable
        {
            private readonly float previousVolume = AudioListener.volume;
            private readonly bool previousPause = AudioListener.pause;
            private readonly bool previousEditorMute = EditorUtility.audioMasterMute;
            private bool disposed;

            internal SilentAudioScope()
            {
                MuteAudio();
                EditorUtility.audioMasterMute = true;
            }

            public void Dispose()
            {
                if (disposed) return;
                disposed = true;
                // Batch QA must remain silent even during process shutdown.
                AudioListener.volume = Application.isBatchMode ? 0f : previousVolume;
                AudioListener.pause = Application.isBatchMode || previousPause;
                EditorUtility.audioMasterMute = previousEditorMute;
            }
        }

        private void Tick(bool verifySilence = false)
        {
            bool wasUnmuted = AudioListener.volume != 0f || !AudioListener.pause;
            MuteAudio();
            try
            {
                _tick(_app);
                // Do not hide a regression from callers that check silence after Frame().
                if (verifySilence && (wasUnmuted || AudioListener.volume != 0f || !AudioListener.pause))
                    throw new InvalidOperationException("AudioListener mute changed during a silent QA frame.");
            }
            finally { MuteAudio(); }
        }

        public void Frame()
        {
            if (_session == IntPtr.Zero) throw new ObjectDisposedException(nameof(BatchPlayModeLoop));
            int frame = Time.frameCount;
            for (int i=0; i<200 && Time.frameCount==frame; i++)
            {
                EditorApplication.QueuePlayerLoopUpdate();
                Tick(verifySilence: true);
            }
            if (Time.frameCount == frame) throw new InvalidOperationException("Player loop did not advance.");
        }

        public void Dispose()
        {
            if (_session == IntPtr.Zero) return;
            try
            {
                MuteAudio();
                EditorApplication.ExitPlaymode();
                for (int i=0; Application.isPlaying && i<200; i++) Tick();
            }
            finally
            {
                try
                {
                    MuteAudio();
                    EditorSettings.enterPlayModeOptions = _options;
                    EditorSettings.enterPlayModeOptionsEnabled = _configured;
                }
                finally
                {
                    SymCleanup(_session);
                    Marshal.FreeHGlobal(_session);
                    _session = IntPtr.Zero;
                }
            }
        }
    }
}
