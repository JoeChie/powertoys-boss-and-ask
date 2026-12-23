using System;
using System.Collections.Generic;
using System.Diagnostics;
using Wox.Plugin;
using System.Threading;
using System.Runtime.InteropServices;
using System.IO;

static class VolumeKeyboardHook
{
    private const int WH_KEYBOARD_LL = 13;
    private const int WM_KEYDOWN = 0x0100, WM_KEYUP = 0x0101, WM_SYSKEYDOWN = 0x0104, WM_SYSKEYUP = 0x0105;
    private const uint LLKHF_INJECTED = 0x10, LLKHF_ALTDOWN = 0x20;
    private static readonly ManualResetEvent ready = new ManualResetEvent(false);
    private static readonly HookProcedure callback = Hook;
    private static IntPtr hook;
    private static uint threadId;
    private static int running, downKey, upKey, workBuddyKey, minimizeKey, maximizeKey, minimizeCaptured, maximizeCaptured, downHeld, upHeld, downCaptured, upCaptured, workBuddyCaptured, workBuddyDelegated, downPending, upPending;
    private static string home;
    [StructLayout(LayoutKind.Sequential)] private struct KeyboardData { public uint virtualKey, scanCode, flags, time; public UIntPtr extraInfo; }
    [StructLayout(LayoutKind.Sequential)] private struct Message { public IntPtr window; public uint message; public UIntPtr wParam; public IntPtr lParam; public uint time; public int x, y; public uint reserved; }
    private delegate IntPtr HookProcedure(int code, IntPtr wParam, IntPtr lParam);
    [DllImport("user32.dll", SetLastError = true)] private static extern IntPtr SetWindowsHookEx(int id, HookProcedure procedure, IntPtr module, uint thread);
    [DllImport("user32.dll")] private static extern bool UnhookWindowsHookEx(IntPtr hook);
    [DllImport("user32.dll")] private static extern IntPtr CallNextHookEx(IntPtr hook, int code, IntPtr wParam, IntPtr lParam);
    [DllImport("user32.dll")] private static extern int GetMessage(out Message message, IntPtr window, uint min, uint max);
    [DllImport("user32.dll")] private static extern bool PeekMessage(out Message message, IntPtr window, uint min, uint max, uint remove);
    [DllImport("user32.dll")] private static extern bool PostThreadMessage(uint thread, uint message, UIntPtr wParam, IntPtr lParam);
    [DllImport("user32.dll")] private static extern void keybd_event(byte key, byte scan, uint flags, UIntPtr extra);
    [DllImport("user32.dll")] private static extern short GetAsyncKeyState(int key);
    [DllImport("user32.dll")] private static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr window, out uint processId);
    [ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IMMDeviceEnumerator {
        [PreserveSig] int EnumAudioEndpoints(int flow, uint stateMask, out IntPtr devices);
        [PreserveSig] int GetDefaultAudioEndpoint(int flow, int role, out IMMDevice endpoint);
        [PreserveSig] int GetDevice([MarshalAs(UnmanagedType.LPWStr)] string id, out IMMDevice endpoint);
        [PreserveSig] int RegisterEndpointNotificationCallback(IntPtr client);
        [PreserveSig] int UnregisterEndpointNotificationCallback(IntPtr client);
    }
    [ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IMMDevice {
        [PreserveSig] int Activate(ref Guid iid, uint context, IntPtr activationParams, [MarshalAs(UnmanagedType.IUnknown)] out object instance);
        [PreserveSig] int OpenPropertyStore(uint access, out IntPtr properties);
        [PreserveSig] int GetId(out IntPtr id);
        [PreserveSig] int GetState(out uint state);
    }
    [ComImport, Guid("5CDF2C82-841E-4546-9722-0CF74078229A"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IAudioEndpointVolume {
        [PreserveSig] int RegisterControlChangeNotify(IntPtr client);
        [PreserveSig] int UnregisterControlChangeNotify(IntPtr client);
        [PreserveSig] int GetChannelCount(out uint count);
        [PreserveSig] int SetMasterVolumeLevel(float level, ref Guid context);
        [PreserveSig] int SetMasterVolumeLevelScalar(float level, ref Guid context);
        [PreserveSig] int GetMasterVolumeLevel(out float level);
        [PreserveSig] int GetMasterVolumeLevelScalar(out float level);
        [PreserveSig] int SetChannelVolumeLevel(uint channel, float level, ref Guid context);
        [PreserveSig] int SetChannelVolumeLevelScalar(uint channel, float level, ref Guid context);
        [PreserveSig] int GetChannelVolumeLevel(uint channel, out float level);
        [PreserveSig] int GetChannelVolumeLevelScalar(uint channel, out float level);
        [PreserveSig] int SetMute([MarshalAs(UnmanagedType.Bool)] bool mute, ref Guid context);
        [PreserveSig] int GetMute([MarshalAs(UnmanagedType.Bool)] out bool mute);
        [PreserveSig] int GetVolumeStepInfo(out uint step, out uint count);
        [PreserveSig] int VolumeStepUp(ref Guid context);
        [PreserveSig] int VolumeStepDown(ref Guid context);
        [PreserveSig] int QueryHardwareSupport(out uint mask);
        [PreserveSig] int GetVolumeRange(out float min, out float max, out float increment);
    }
    [ComImport, Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")] private class MMDeviceEnumeratorClass { }
    private static IAudioEndpointVolume CreateEndpointVolume()
    {
        var enumerator = (IMMDeviceEnumerator)new MMDeviceEnumeratorClass();
        IMMDevice device = null;
        object endpointObject = null;
        try {
            Marshal.ThrowExceptionForHR(enumerator.GetDefaultAudioEndpoint(0, 1, out device));
            Guid iid = new Guid("5CDF2C82-841E-4546-9722-0CF74078229A");
            Marshal.ThrowExceptionForHR(device.Activate(ref iid, 23, IntPtr.Zero, out endpointObject));
            return (IAudioEndpointVolume)endpointObject;
        } finally {
            if (device != null) Marshal.ReleaseComObject(device);
            if (enumerator != null) Marshal.ReleaseComObject(enumerator);
        }
    }
    private static int ReadKey(string name, int fallback)
    {
        try {
            int value;
            string path = Path.Combine(home, name);
            return File.Exists(path) && int.TryParse(File.ReadAllText(path).Trim(), out value) && (value == 0 || (value >= 0x70 && value <= 0x7B)) ? value : fallback;
        } catch { return fallback; }
    }
    private static int ReadLetterKey(string name, int fallback)
    {
        try {
            int value;
            string path = Path.Combine(home, name);
            return File.Exists(path) && int.TryParse(File.ReadAllText(path).Trim(), out value) && (value == 0 || (value >= 65 && value <= 90)) ? value : fallback;
        } catch { return fallback; }
    }
    private static bool IsWorkBuddyForeground()
    {
        IntPtr foreground = GetForegroundWindow();
        uint foregroundPid;
        if (foreground == IntPtr.Zero || GetWindowThreadProcessId(foreground, out foregroundPid) == 0) return false;
        Process[][] candidates = new Process[][] { Process.GetProcessesByName("WorkBuddy-app"), Process.GetProcessesByName("WorkBuddy") };
        foreach (Process[] group in candidates) foreach (Process process in group)
        {
            using (process) if ((uint)process.Id == foregroundPid) return true;
        }
        return false;
    }
    public static void Start(string pluginFolder)
    {
        if (Interlocked.Exchange(ref running, 1) != 0) return;
        home = pluginFolder;
        downKey = ReadKey("volume-down-hotkey.txt", 0x71);
        upKey = ReadKey("volume-up-hotkey.txt", 0x72);
        MinimizeShortcutConfig minimize = MinimizeShortcutConfig.Read(Path.Combine(pluginFolder, "minimize-hotkey.txt"));
        MinimizeShortcutConfig maximize = MinimizeShortcutConfig.Read(Path.Combine(pluginFolder, "maximize-hotkey.txt"));
        minimizeKey = minimize.Enabled && minimize.Modifiers == 3 ? minimize.Key : 0;
        maximizeKey = maximize.Enabled && maximize.Modifiers == 3 ? maximize.Key : 0;
        workBuddyKey = 0; // Alt+R is managed dynamically by CodexRegisteredHotkey; never intercept WorkBuddy's own binding.
        ready.Reset();
        var worker = new Thread(Run);
        worker.IsBackground = true; worker.Name = "Boss fullscreen volume keyboard hook"; worker.SetApartmentState(ApartmentState.STA); worker.Start();
        ready.WaitOne(3000);
    }
    public static void Stop() { if (threadId != 0) PostThreadMessage(threadId, 0x0012, UIntPtr.Zero, IntPtr.Zero); }
    private static void Run()
    {
        Message message;
        try {
            threadId = GetCurrentThreadId();
            PeekMessage(out message, IntPtr.Zero, 0, 0, 0);
            hook = SetWindowsHookEx(WH_KEYBOARD_LL, callback, IntPtr.Zero, 0);
            int error = hook == IntPtr.Zero ? Marshal.GetLastWin32Error() : 0;
            WriteStatus("volume-down-hotkey-status.txt", downKey, hook != IntPtr.Zero && downKey != 0, error, "low-level-hook+media-key+Core-Audio-fallback");
            WriteStatus("volume-up-hotkey-status.txt", upKey, hook != IntPtr.Zero && upKey != 0, error, "low-level-hook+media-key+Core-Audio-fallback");
            File.WriteAllText(Path.Combine(home, "win-shortcuts-status.txt"), DateTime.Now.ToString("s") + " Win+Q->Win+N Notifications; Win+W uses native Widgets; PowerToys Keyboard Manager profile");
            ready.Set();
            if (hook != IntPtr.Zero) while (GetMessage(out message, IntPtr.Zero, 0, 0) > 0) { }
        } catch (Exception ex) {
            try { File.WriteAllText(Path.Combine(home, "volume-hook-error.txt"), DateTime.Now.ToString("s") + " " + ex.ToString()); } catch { }
            ready.Set();
        } finally {
            if (hook != IntPtr.Zero) UnhookWindowsHookEx(hook);
            hook = IntPtr.Zero; threadId = 0; Interlocked.Exchange(ref downHeld, 0); Interlocked.Exchange(ref upHeld, 0); Interlocked.Exchange(ref running, 0);
        }
    }
    private static uint GetCurrentThreadId() { return NativeThreadId(); }
    [DllImport("kernel32.dll", EntryPoint = "GetCurrentThreadId")] private static extern uint NativeThreadId();
    private static void WriteStatus(string file, int key, bool registered, int error, string mode)
    {
        File.WriteAllText(Path.Combine(home, file), DateTime.Now.ToString("s") + " registered=" + registered + " enabled=" + (key != 0) + " key=" + (key == 0 ? "disabled" : "Alt+F" + (key - 0x6F)) + " mode=" + mode + " PID=" + Process.GetCurrentProcess().Id + " error=" + error);
    }
    private static IntPtr Hook(int code, IntPtr wParam, IntPtr lParam)
    {
        if (code >= 0) {
            int message = wParam.ToInt32();
            bool down = message == WM_KEYDOWN || message == WM_SYSKEYDOWN;
            bool up = message == WM_KEYUP || message == WM_SYSKEYUP;
            if (down || up) {
                KeyboardData data = (KeyboardData)Marshal.PtrToStructure(lParam, typeof(KeyboardData));
                int key = (int)data.virtualKey;
                bool alt = (data.flags & LLKHF_ALTDOWN) != 0;
                bool ctrl = GetAsyncKeyState(0x11) < 0;
                bool injected = (data.flags & LLKHF_INJECTED) != 0;
                if (injected) return CallNextHookEx(hook, code, wParam, lParam);
                if (minimizeKey != 0 && key == minimizeKey && down && alt && ctrl) { Interlocked.Exchange(ref minimizeCaptured, 1); return (IntPtr)1; }
                if (minimizeKey != 0 && key == minimizeKey && up && Interlocked.Exchange(ref minimizeCaptured, 0) != 0) { MinimizeToggle.Queue(minimizeKey); return (IntPtr)1; }
                if (maximizeKey != 0 && key == maximizeKey && down && alt && ctrl) { Interlocked.Exchange(ref maximizeCaptured, 1); return (IntPtr)1; }
                if (maximizeKey != 0 && key == maximizeKey && up && Interlocked.Exchange(ref maximizeCaptured, 0) != 0) { MaximizeToggle.Queue(maximizeKey); return (IntPtr)1; }
                if (workBuddyKey != 0 && key == workBuddyKey && down && alt) {
                    if (IsWorkBuddyForeground()) { Interlocked.Exchange(ref workBuddyDelegated, 1); Interlocked.Exchange(ref workBuddyCaptured, 0); return CallNextHookEx(hook, code, wParam, lParam); }
                    Interlocked.Exchange(ref workBuddyDelegated, 0); Interlocked.Exchange(ref workBuddyCaptured, 1); return (IntPtr)1;
                }
                if (workBuddyKey != 0 && key == workBuddyKey && up) {
                    if (Interlocked.Exchange(ref workBuddyDelegated, 0) != 0) return CallNextHookEx(hook, code, wParam, lParam);
                    if (Interlocked.Exchange(ref workBuddyCaptured, 0) != 0) {
                        CodexRegisteredHotkey.QueueAction(7, workBuddyKey, "WorkBuddy", home);
                        return (IntPtr)1;
                    }
                }
                if (key == downKey && down && alt) { Interlocked.Exchange(ref downCaptured, 1); if (Interlocked.Exchange(ref downHeld, 1) == 0) QueueRepeat(0xAE, downKey, 0, ref downPending); return (IntPtr)1; }
                if (key == downKey && up && Interlocked.Exchange(ref downCaptured, 0) != 0) { Interlocked.Exchange(ref downHeld, 0); return (IntPtr)1; }
                if (key == upKey && down && alt) { Interlocked.Exchange(ref upCaptured, 1); if (Interlocked.Exchange(ref upHeld, 1) == 0) QueueRepeat(0xAF, upKey, 1, ref upPending); return (IntPtr)1; }
                if (key == upKey && up && Interlocked.Exchange(ref upCaptured, 0) != 0) { Interlocked.Exchange(ref upHeld, 0); return (IntPtr)1; }
            }
        }
        return CallNextHookEx(hook, code, wParam, lParam);
    }
    private static void QueueRepeat(byte mediaKey, int functionKey, int direction, ref int pending)
    {
        if (Interlocked.CompareExchange(ref pending, 1, 0) != 0) return;
        ThreadPool.QueueUserWorkItem(_ => {
            try {
                var endpoint = CreateEndpointVolume();
                int steps = 0;
                float lastBefore = -1, lastAfter = -1;
                string lastSource = "none";
                try {
                    do {
                        Guid context = Guid.Empty;
                        Marshal.ThrowExceptionForHR(endpoint.GetMasterVolumeLevelScalar(out lastBefore));
                        keybd_event(mediaKey, 0, 0, UIntPtr.Zero);
                        keybd_event(mediaKey, 0, 2, UIntPtr.Zero);
                        int settleWaited = 0;
                        do {
                            Thread.Sleep(5);
                            settleWaited += 5;
                            Marshal.ThrowExceptionForHR(endpoint.GetMasterVolumeLevelScalar(out lastAfter));
                        } while (Math.Abs(lastAfter - lastBefore) < 0.001f && settleWaited < 30);
                        if (Math.Abs(lastAfter - lastBefore) < 0.001f) {
                            if (direction == 0) Marshal.ThrowExceptionForHR(endpoint.VolumeStepDown(ref context));
                            else Marshal.ThrowExceptionForHR(endpoint.VolumeStepUp(ref context));
                            Marshal.ThrowExceptionForHR(endpoint.GetMasterVolumeLevelScalar(out lastAfter));
                            lastSource = "CoreAudio-fallback";
                        } else lastSource = "native-media-key";
                        steps++;
                        if (IsHeld(direction) == 0) break;
                        int delay = steps == 1 ? 180 : 30, waited = 0;
                        while (waited < delay && IsHeld(direction) != 0) { Thread.Sleep(5); waited += 5; }
                    } while (IsHeld(direction) != 0);
                } finally { if (endpoint != null) Marshal.ReleaseComObject(endpoint); }
                File.AppendAllText(Path.Combine(home, "volume-hotkeys.log"), DateTime.Now.ToString("s") + " Direction=" + (direction == 0 ? "down" : "up") + " F" + (functionKey - 0x6F) + " changes=" + steps + " lastVolume=" + lastBefore.ToString("P0") + "->" + lastAfter.ToString("P0") + " source=" + lastSource + " stoppedOnKeyRelease=True" + Environment.NewLine);
            } catch (Exception ex) { try { File.AppendAllText(Path.Combine(home, "volume-hotkeys.log"), DateTime.Now.ToString("s") + " hookError=" + ex.GetType().Name + Environment.NewLine); } catch { } }
            finally { if (direction == 0) Interlocked.Exchange(ref downPending, 0); else Interlocked.Exchange(ref upPending, 0); }
        });
    }
    private static int IsHeld(int direction) { return direction == 0 ? Volatile.Read(ref downHeld) : Volatile.Read(ref upHeld); }
}
