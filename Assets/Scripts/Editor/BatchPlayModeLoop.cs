using System;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using UnityEditor;
using UnityEngine;

namespace HowToVibeCoder.Editor
{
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
        private readonly IntPtr _session = Marshal.AllocHGlobal(1);
        private readonly IntPtr _app;
        private readonly EditorTick _tick;
        private readonly bool _configured = EditorSettings.enterPlayModeOptionsEnabled;
        private readonly EnterPlayModeOptions _options = EditorSettings.enterPlayModeOptions;

        internal BatchPlayModeLoop()
        {
            SilenceAudio();
            if (!Application.isBatchMode || Application.platform != RuntimePlatform.WindowsEditor ||
                Application.unityVersion != "6000.3.29f1")
                throw new InvalidOperationException("Requires the project's pinned Windows batch editor.");
            string dir = EditorApplication.applicationContentsPath + "/..";
            if (!SymInitializeW(_session,Path.GetFullPath(dir),false) ||
                SymLoadModuleExW(_session,IntPtr.Zero,Path.GetFullPath(dir+"/Unity.dll"),"HTVCEditor",
                    (ulong)GetModuleHandle("Unity.dll").ToInt64(),0,IntPtr.Zero,0)==0)
                throw new InvalidOperationException("Shipped Unity editor symbols unavailable.");
            _app = Resolve<ApplicationPointer>("GetApplicationPtr")();
            _tick = Resolve<EditorTick>("Application::TickTimer");
            if (_app == IntPtr.Zero) throw new InvalidOperationException("No editor application.");
            EditorSettings.enterPlayModeOptions = EnterPlayModeOptions.DisableDomainReload;
            EditorSettings.enterPlayModeOptionsEnabled = true;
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
                return Marshal.GetDelegateForFunctionPointer<T>(new IntPtr(Marshal.ReadInt64(info,56)));
            }
            finally { Marshal.FreeHGlobal(info); }
        }

        public void Enter()
        {
            SilenceAudio();
            EditorApplication.EnterPlaymode();
            for (int i=0; !Application.isPlaying && i<200; i++) _tick(_app);
            if (!Application.isPlaying) throw new InvalidOperationException("Play Mode did not start.");
            SilenceAudio();
            Time.captureDeltaTime = .05f;
            Time.fixedDeltaTime = .05f;
        }

        internal static void SilenceAudio()
        {
            AudioListener.pause = true;
            AudioListener.volume = 0f;
            if (!Array.Exists(Environment.GetCommandLineArgs(), arg => arg == "-noaudio"))
                throw new InvalidOperationException("Silent verification requires -noaudio.");
        }

        public void Frame()
        {
            int frame = Time.frameCount;
            for (int i=0; i<200 && Time.frameCount==frame; i++)
            {
                EditorApplication.QueuePlayerLoopUpdate();
                _tick(_app);
            }
            if (Time.frameCount == frame) throw new InvalidOperationException("Player loop did not advance.");
        }

        public void Dispose()
        {
            EditorApplication.ExitPlaymode();
            for (int i=0; Application.isPlaying && i<200; i++) _tick(_app);
            EditorSettings.enterPlayModeOptions = _options;
            EditorSettings.enterPlayModeOptionsEnabled = _configured;
            SymCleanup(_session);
            Marshal.FreeHGlobal(_session);
        }
    }
}
