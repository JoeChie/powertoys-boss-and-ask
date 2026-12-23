using System;
using System.Collections.Generic;
using System.Diagnostics;
using Wox.Plugin;
using System.Threading;
using System.Runtime.InteropServices;
using System.IO;

static class JapaneseIme
{
    private static readonly AutoResetEvent changed = new AutoResetEvent(false);
    private static volatile bool enabled;
    private static readonly string folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), @"Microsoft\PowerToys\PowerToys Run\Plugins\Boss");
    private static void ReadEnabled() { enabled = !File.Exists(Path.Combine(folder, "ime-disabled.flag")); changed.Set(); }
    [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr window, IntPtr processId);
    [DllImport("user32.dll")] static extern IntPtr GetKeyboardLayout(uint thread);
    [DllImport("imm32.dll")] static extern IntPtr ImmGetDefaultIMEWnd(IntPtr window);
    [DllImport("imm32.dll")] static extern IntPtr ImmGetContext(IntPtr window);
    [DllImport("imm32.dll")] static extern bool ImmReleaseContext(IntPtr window, IntPtr context);
    [DllImport("imm32.dll")] static extern bool ImmSetOpenStatus(IntPtr context, bool open);
    [DllImport("imm32.dll")] static extern bool ImmSetConversionStatus(IntPtr context, uint conversion, uint sentence);
    [DllImport("user32.dll")] static extern IntPtr SendMessageTimeout(IntPtr window, uint msg, IntPtr command, IntPtr value, uint flags, uint timeout, out IntPtr result);
    [DllImport("user32.dll")] static extern void keybd_event(byte vk, byte scan, uint flags, UIntPtr extra);
    [DllImport("user32.dll")] static extern short GetAsyncKeyState(int key);

    private static bool SetHiragana(IntPtr window)
    {
        IntPtr context = ImmGetContext(window);
        if (context == IntPtr.Zero) return false;
        try
        {
            // Japanese IME: native + full-shape is Hiragana (0x0001 | 0x0008).
            bool opened = ImmSetOpenStatus(context, true);
            bool hiragana = ImmSetConversionStatus(context, 0x00000009, 0);
            return opened && hiragana;
        }
        finally { ImmReleaseContext(window, context); }
    }

    private static bool SetHiraganaByImeWindow(IntPtr ime)
    {
        IntPtr result;
        // WM_IME_CONTROL: IMC_SETOPENSTATUS=0x006, IMC_SETCONVERSIONMODE=0x002.
        bool opened = SendMessageTimeout(ime, 0x283, (IntPtr)0x006, (IntPtr)1, 2, 120, out result) != IntPtr.Zero;
        bool hiragana = SendMessageTimeout(ime, 0x283, (IntPtr)0x002, (IntPtr)0x00000009, 2, 120, out result) != IntPtr.Zero;
        return opened && hiragana;
    }

    public static void Follow(WaitHandle stop)
    {
        try {
            using (var mutex = new Mutex(false, @"Local\JapaneseImeDefaultHiragana")) {
                if (!mutex.WaitOne(0)) return;
                try {
                    using (var watcher = new FileSystemWatcher(folder, "ime-disabled.flag")) {
                    watcher.Created += (s, e) => ReadEnabled();
                    watcher.Deleted += (s, e) => ReadEnabled();
                    watcher.Renamed += (s, e) => ReadEnabled();
                    watcher.EnableRaisingEvents = true;
                    ReadEnabled();
                    File.WriteAllText(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Microsoft", "PowerToys", "PowerToys Run", "Plugins", "Boss", "ime-status.txt"),
                        DateTime.Now.ToString("s") + " fast-20ms confirmed inside PowerToys Run; PID=" + Process.GetCurrentProcess().Id);
                    IntPtr prior = IntPtr.Zero;
                    int since = 0; int lastSend = 0; bool sent = false; int stable = 0;
                    bool done = false;
                    var waits = new WaitHandle[] { stop, changed };
                    while (true) {
                        int reason = WaitHandle.WaitAny(waits, enabled ? 20 : Timeout.Infinite);
                        if (reason == 0) break;
                        if (reason == 1) { prior = IntPtr.Zero; done = false; stable = 0; }
                        if (!enabled) continue;
                        IntPtr current = GetForegroundWindow();
                        uint tid = current == IntPtr.Zero ? 0 : GetWindowThreadProcessId(current, IntPtr.Zero);
                        if (tid == 0 || (GetKeyboardLayout(tid).ToInt64() & 0xffff) != 0x411) { prior = IntPtr.Zero; continue; }
                        if (current != prior) { prior = current; since = Environment.TickCount; done = false; sent = false; stable = 0; }
                        uint elapsed = unchecked((uint)(Environment.TickCount - since));
                        if (done) continue;
                        if (elapsed > 5000) { done = true; continue; }
                        IntPtr ime = ImmGetDefaultIMEWnd(current), result;
                        if (ime == IntPtr.Zero || GetForegroundWindow() != current) continue;
                        if (SendMessageTimeout(ime, 0x283, (IntPtr)5, IntPtr.Zero, 2, 120, out result) == IntPtr.Zero) continue;
                        IntPtr conversion = IntPtr.Zero;
                        bool conversionKnown = SendMessageTimeout(ime, 0x283, (IntPtr)1, IntPtr.Zero, 2, 120, out conversion) != IntPtr.Zero;
                        bool hira = conversionKnown && ((conversion.ToInt64() & 0x00000009) == 0x00000009) && ((conversion.ToInt64() & 0x00000002) == 0);
                        // Firefox and several web editors may report the new IME
                        // state before the focused editor is ready. Keep a short
                        // stabilization window and require repeated confirmation.
                        uint age = elapsed;
                        if (hira && age >= 600) {
                            if (++stable >= 5) { done = true; continue; }
                            continue;
                        }
                        stable = 0;
                        if (result == IntPtr.Zero || !hira || age < 600) {
                            if (GetAsyncKeyState(0x10) < 0 || GetAsyncKeyState(0x11) < 0 || GetAsyncKeyState(0x12) < 0 || GetAsyncKeyState(0x5b) < 0 || GetAsyncKeyState(0x5c) < 0) continue;
                            if (GetForegroundWindow() != current) continue;
                            if (sent && unchecked((uint)(Environment.TickCount - lastSend)) < 80) continue;
                            lastSend = Environment.TickCount; sent = true;
                            // Prefer IMM32 state changes; the key event remains a fallback
                            // for IMEs that do not expose a usable context immediately.
                            SetHiraganaByImeWindow(ime);
                            SetHiragana(current);
                            // VK_DBE_HIRAGANA (0x80) is the Japanese keyboard's
                            // direct Hiragana command; some Firefox web controls
                            // ignore IMM32 state changes but accept this key.
                            keybd_event(0x80, 0, 0, UIntPtr.Zero);
                            keybd_event(0x80, 0, 2, UIntPtr.Zero);
                            keybd_event(0x16, 0, 0, UIntPtr.Zero);
                            keybd_event(0x16, 0, 2, UIntPtr.Zero);
                            continue; // Confirm the IME opened before completing this transition.
                        }
                        done = true;
                    }
                    }
                } finally { mutex.ReleaseMutex(); }
            }
        } catch (Exception ex) {
            try { File.WriteAllText(Path.Combine(Path.GetTempPath(), "Boss-ime-error.txt"), ex.ToString()); } catch { }
        }
    }
}
