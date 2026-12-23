using System;
using System.Collections.Generic;
using System.Diagnostics;
using Wox.Plugin;
using System.Threading;
using System.Runtime.InteropServices;
using System.IO;

static class CodexRegisteredHotkey
{
    private const uint QQMusicStateMessage = 0x8007;
    private const uint WorkBuddyStateMessage = 0x8008;
    private const uint ColdStartStateMessage = 0x8009;
    private static uint threadId;
    private static readonly int[] pendingActions = new int[11];
    [DllImport("kernel32.dll")] static extern uint GetCurrentThreadId();
    [DllImport("user32.dll", SetLastError = true)] static extern bool RegisterHotKey(IntPtr window, int id, uint modifiers, uint key);
    [DllImport("user32.dll")] static extern bool UnregisterHotKey(IntPtr window, int id);
    [DllImport("user32.dll")] static extern int GetMessage(out Message message, IntPtr window, uint min, uint max);
    [DllImport("user32.dll")] static extern bool PostThreadMessage(uint thread, uint message, UIntPtr wParam, IntPtr lParam);
    [DllImport("user32.dll")] static extern short GetAsyncKeyState(int key);
    [DllImport("user32.dll")] static extern void keybd_event(byte key, byte scan, uint flags, UIntPtr extra);
    [StructLayout(LayoutKind.Sequential)] private struct Message { public IntPtr window; public uint message; public UIntPtr wParam; public IntPtr lParam; public uint time; public int x, y; public uint reserved; }
    public static void Start() { var worker = new Thread(Run); worker.IsBackground = true; worker.SetApartmentState(ApartmentState.STA); worker.Name = "Boss Codex real hotkey"; worker.Start(); }
    public static void Stop() { if (threadId != 0) PostThreadMessage(threadId, 0x12, UIntPtr.Zero, IntPtr.Zero); }
    internal static bool QueueAction(int slot, int key, string processName, string home)
    {
        if (slot < 0 || slot >= pendingActions.Length) return false;
        // Every registered application uses the same non-blocking dispatch.
        // At most one action per application; no thread remains after it finishes.
        if (Interlocked.CompareExchange(ref pendingActions[slot], 1, 0) != 0) return false;
        try {
            var worker = new Thread(() => {
                try { Boss.RunRegistered(key, processName); }
                catch (Exception ex) { File.WriteAllText(Path.Combine(home, "registered-hotkey-error.txt"), ex.ToString()); }
                finally { Interlocked.Exchange(ref pendingActions[slot], 0); }
            });
            worker.IsBackground = true;
            worker.Name = "Boss release action " + processName;
            worker.SetApartmentState(ApartmentState.STA);
            worker.Start();
            return true;
        } catch { Interlocked.Exchange(ref pendingActions[slot], 0); throw; }
    }
    private static void Run()
    {
        string home = Path.GetDirectoryName(typeof(CodexRegisteredHotkey).Assembly.Location);
        var registrations = new Dictionary<int, Tuple<int, string>>();
        bool minimizeRegistered = false;
        var minimizeConfig = new MinimizeShortcutConfig();
        bool maximizeRegistered = false;
        var maximizeConfig = new MinimizeShortcutConfig { Enabled=true, Modifiers=3, Key=68 };
        bool qqMusicRegistered = false;
        bool workBuddyRegistered = false;
        bool qqColdRegistered = false, wechatColdRegistered = false;
        try {
            threadId = GetCurrentThreadId();
            string[] files = { "codex-hotkey", "telegram-hotkey", "phone-hotkey", "gemini-hotkey", "uuremote-hotkey", "workbuddy-hotkey", "qqmusic-hotkey", "deepseek-hotkey" };
            string[] processes = { "ChatGPT", "Telegram", "PhoneExperienceHost", "Gemini", "GameViewer", "WorkBuddy", "QQMusic", "DeepSeek Harness" };
            int qqMusicId = 0x6B08;
            qqMusicRegistered = false;
            int workBuddyId = 0x6B07;
            int workBuddyKey = ReadHotkeyLetter(home, "workbuddy-hotkey.txt", 82);
            int qqColdKey = ReadHotkeyLetter(home, "qq-cold-hotkey.txt", 81), wechatColdKey = ReadHotkeyLetter(home, "wechat-cold-hotkey.txt", 87);
            int qqColdId = 0x6B09, wechatColdId = 0x6B0A;
            workBuddyRegistered = false;
            File.WriteAllText(Path.Combine(home, "alt-dot-hotkey-status.txt"), DateTime.Now.ToString("s") + " Alt+dot mappings delegated to PowerToys Keyboard Manager");
            int qqMusicKey = ReadFunctionKey(home, "qqmusic-hotkey.txt", 0x70);
            for (int index = 0; index < files.Length; index++) {
                int key, id = index == 7 ? 0x6B0B : 0x6B02 + index;
                string file = Path.Combine(home, files[index] + ".txt");
                if (index == 5 || index == 6) { continue; }
                if (!File.Exists(file) && index == 5) key = 82;
                else if (!File.Exists(file) || !int.TryParse(File.ReadAllText(file).Trim(), out key) || !(key >= 65 && key <= 90)) continue;
                if (index == 5 && Process.GetProcessesByName("WorkBuddy").Length > 0) { File.WriteAllText(Path.Combine(home, files[index] + "-status.txt"), DateTime.Now.ToString("s") + " deferred while WorkBuddy is running PID=" + Process.GetCurrentProcess().Id); continue; }
                bool registered = RegisterHotKey(IntPtr.Zero, id, 0x4001, (uint)key);
                int error = registered ? 0 : Marshal.GetLastWin32Error();
                File.WriteAllText(Path.Combine(home, files[index] + "-status.txt"), DateTime.Now.ToString("s") + " registered=" + registered + " key=" + key + " PID=" + Process.GetCurrentProcess().Id + " error=" + error);
                if (registered) registrations.Add(id, Tuple.Create(key, processes[index]));
            }
            bool qqMusicRunningAtStart = Process.GetProcessesByName("QQMusic").Length > 0;
            if (qqMusicKey != 0 && !qqMusicRunningAtStart) qqMusicRegistered = RegisterHotKey(IntPtr.Zero, qqMusicId, 0x4001, (uint)qqMusicKey);
            WriteFunctionKeyStatus(home, "qqmusic-hotkey", qqMusicKey, qqMusicRunningAtStart, qqMusicRegistered);
            bool workBuddyRunningAtStart = IsWorkBuddyRunning();
            if (workBuddyKey != 0 && !workBuddyRunningAtStart) workBuddyRegistered = RegisterHotKey(IntPtr.Zero, workBuddyId, 0x4001, (uint)workBuddyKey);
            WriteWorkBuddyStatus(home, workBuddyKey, workBuddyRunningAtStart, workBuddyRegistered);
            if (qqColdKey != 0 && !IsAppRunning("QQ")) qqColdRegistered = RegisterHotKey(IntPtr.Zero, qqColdId, 0x4001, (uint)qqColdKey);
            if (wechatColdKey != 0 && !IsAppRunning("Weixin")) wechatColdRegistered = RegisterHotKey(IntPtr.Zero, wechatColdId, 0x4001, (uint)wechatColdKey);
            WriteColdStatus(home, "qq-cold-hotkey", qqColdKey, IsAppRunning("QQ"), qqColdRegistered);
            WriteColdStatus(home, "wechat-cold-hotkey", wechatColdKey, IsAppRunning("Weixin"), wechatColdRegistered);
            var workBuddyWatcher = new Thread(() => {
                bool qqMusicPreviouslyAbsent = Process.GetProcessesByName("QQMusic").Length == 0;
                bool workBuddyPreviouslyAbsent = !IsWorkBuddyRunning();
                string coldState = ColdState();
                while (threadId != 0) {
                    bool qqMusicAbsent = Process.GetProcessesByName("QQMusic").Length == 0;
                    if (qqMusicAbsent != qqMusicPreviouslyAbsent) { qqMusicPreviouslyAbsent = qqMusicAbsent; PostThreadMessage(threadId, QQMusicStateMessage, UIntPtr.Zero, IntPtr.Zero); }
                    bool workBuddyAbsent = !IsWorkBuddyRunning();
                    if (workBuddyAbsent != workBuddyPreviouslyAbsent) { workBuddyPreviouslyAbsent = workBuddyAbsent; PostThreadMessage(threadId, WorkBuddyStateMessage, UIntPtr.Zero, IntPtr.Zero); }
                    string currentColdState = ColdState();
                    if (currentColdState != coldState) { coldState = currentColdState; PostThreadMessage(threadId, ColdStartStateMessage, UIntPtr.Zero, IntPtr.Zero); }
                    Thread.Sleep(500);
                }
            });
            workBuddyWatcher.IsBackground = true; workBuddyWatcher.Start();
            try {
                minimizeConfig=MinimizeShortcutConfig.Read(Path.Combine(home,"minimize-hotkey.txt"));
                if(minimizeConfig.Enabled) minimizeRegistered=RegisterHotKey(IntPtr.Zero,0x6B20,0x4000|(uint)minimizeConfig.Modifiers,(uint)minimizeConfig.Key);
                int minimizeError=minimizeConfig.Enabled && !minimizeRegistered?Marshal.GetLastWin32Error():0;
                File.WriteAllText(Path.Combine(home,"minimize-hotkey-status.txt"),DateTime.Now.ToString("s")+" registered="+minimizeRegistered+" enabled="+minimizeConfig.Enabled+" modifiers="+minimizeConfig.Modifiers+" key="+minimizeConfig.Key+" PID="+Process.GetCurrentProcess().Id+" error="+minimizeError);
            }catch(Exception ex){File.WriteAllText(Path.Combine(home,"minimize-hotkey-status.txt"),DateTime.Now.ToString("s")+" registered=False error=config "+ex.Message);}
            try {
                string maximizePath=Path.Combine(home,"maximize-hotkey.txt");
                if(File.Exists(maximizePath)) maximizeConfig=MinimizeShortcutConfig.Read(maximizePath);
                if(maximizeConfig.Enabled) maximizeRegistered=RegisterHotKey(IntPtr.Zero,0x6B21,0x4000|(uint)maximizeConfig.Modifiers,(uint)maximizeConfig.Key);
                int maximizeError=maximizeConfig.Enabled&&!maximizeRegistered?Marshal.GetLastWin32Error():0;
                File.WriteAllText(Path.Combine(home,"maximize-hotkey-status.txt"),DateTime.Now.ToString("s")+" registered="+maximizeRegistered+" enabled="+maximizeConfig.Enabled+" modifiers="+maximizeConfig.Modifiers+" key="+maximizeConfig.Key+" PID="+Process.GetCurrentProcess().Id+" error="+maximizeError);
            }catch(Exception ex){File.WriteAllText(Path.Combine(home,"maximize-hotkey-status.txt"),DateTime.Now.ToString("s")+" registered=False error=config "+ex.Message);}
            if (registrations.Count == 0 && !qqMusicRegistered && qqMusicKey == 0 && !workBuddyRegistered && workBuddyKey == 0 && !qqColdRegistered && !wechatColdRegistered && qqColdKey == 0 && wechatColdKey == 0 && !minimizeRegistered && !maximizeRegistered) return;
            Message message;
            while (GetMessage(out message, IntPtr.Zero, 0, 0) > 0) {
                if (message.message == 0x312) {
                    int hotkeyId = (int)message.wParam.ToUInt64();
                    bool isMinimize = minimizeRegistered && hotkeyId == 0x6B20;
                    bool isMaximize = maximizeRegistered && hotkeyId == 0x6B21;
                    if (!isMinimize && !isMaximize) MinimizeToggle.MarkOtherAction();
                }
                if (message.message == 0x312 && minimizeRegistered && (int)message.wParam.ToUInt64() == 0x6B20) { MinimizeToggle.Queue(minimizeConfig.Key); continue; }
                if (message.message == 0x312 && maximizeRegistered && (int)message.wParam.ToUInt64() == 0x6B21) { MaximizeToggle.Queue(maximizeConfig.Key); continue; }
                if (message.message == QQMusicStateMessage) {
                    bool qqMusicRunning = Process.GetProcessesByName("QQMusic").Length > 0;
                    if (qqMusicRunning && qqMusicRegistered) { UnregisterHotKey(IntPtr.Zero, qqMusicId); qqMusicRegistered = false; }
                    else if (!qqMusicRunning && !qqMusicRegistered && qqMusicKey != 0) { qqMusicRegistered = RegisterHotKey(IntPtr.Zero, qqMusicId, 0x4001, (uint)qqMusicKey); }
                    WriteFunctionKeyStatus(home, "qqmusic-hotkey", qqMusicKey, qqMusicRunning, qqMusicRegistered);
                    continue;
                }
                if (message.message == WorkBuddyStateMessage) {
                    bool workBuddyRunning = IsWorkBuddyRunning();
                    if (workBuddyRunning && workBuddyRegistered) { UnregisterHotKey(IntPtr.Zero, workBuddyId); workBuddyRegistered = false; }
                    else if (!workBuddyRunning && !workBuddyRegistered && workBuddyKey != 0) { workBuddyRegistered = RegisterHotKey(IntPtr.Zero, workBuddyId, 0x4001, (uint)workBuddyKey); }
                    WriteWorkBuddyStatus(home, workBuddyKey, workBuddyRunning, workBuddyRegistered);
                    continue;
                }
                if (message.message == 0x312 && (int)message.wParam.ToUInt64() == qqMusicId) { QueueAction(6, qqMusicKey, "QQMusic", home); continue; }
                if (message.message == 0x312 && (int)message.wParam.ToUInt64() == workBuddyId) { QueueAction(7, workBuddyKey, "WorkBuddy", home); continue; }
                if (message.message == ColdStartStateMessage) {
                    bool qqRunning = IsAppRunning("QQ"), wechatRunning = IsAppRunning("Weixin");
                    if (qqRunning && qqColdRegistered) { UnregisterHotKey(IntPtr.Zero, qqColdId); qqColdRegistered = false; }
                    else if (!qqRunning && !qqColdRegistered && qqColdKey != 0) qqColdRegistered = RegisterHotKey(IntPtr.Zero, qqColdId, 0x4001, (uint)qqColdKey);
                    if (wechatRunning && wechatColdRegistered) { UnregisterHotKey(IntPtr.Zero, wechatColdId); wechatColdRegistered = false; }
                    else if (!wechatRunning && !wechatColdRegistered && wechatColdKey != 0) wechatColdRegistered = RegisterHotKey(IntPtr.Zero, wechatColdId, 0x4001, (uint)wechatColdKey);
                    WriteColdStatus(home, "qq-cold-hotkey", qqColdKey, qqRunning, qqColdRegistered); WriteColdStatus(home, "wechat-cold-hotkey", wechatColdKey, wechatRunning, wechatColdRegistered); continue;
                }
                if (message.message == 0x312 && (int)message.wParam.ToUInt64() == qqColdId) { QueueAction(8, qqColdKey, "QQCold", home); continue; }
                if (message.message == 0x312 && (int)message.wParam.ToUInt64() == wechatColdId) { QueueAction(9, wechatColdKey, "WeChatCold", home); continue; }
                Tuple<int, string> action;
                if (message.message == 0x312 && registrations.TryGetValue((int)message.wParam.ToUInt64(), out action)) {
                    try { int id = (int)message.wParam.ToUInt64(); QueueAction(id == 0x6B0B ? 10 : id - 0x6B02, action.Item1, action.Item2, home); }
                    catch (Exception ex) { File.WriteAllText(Path.Combine(home, "registered-hotkey-error.txt"), ex.ToString()); }
                }
            }
        } catch (Exception ex) { try { File.WriteAllText(Path.Combine(home, "registered-hotkey-error.txt"), ex.ToString()); } catch { } }
        finally { if (minimizeRegistered) UnregisterHotKey(IntPtr.Zero, 0x6B20); if (maximizeRegistered) UnregisterHotKey(IntPtr.Zero,0x6B21); if (qqMusicRegistered) UnregisterHotKey(IntPtr.Zero,0x6B08); if (workBuddyRegistered) UnregisterHotKey(IntPtr.Zero,0x6B07); if (qqColdRegistered) UnregisterHotKey(IntPtr.Zero,0x6B09); if (wechatColdRegistered) UnregisterHotKey(IntPtr.Zero,0x6B0A); foreach (int id in registrations.Keys) UnregisterHotKey(IntPtr.Zero, id); threadId = 0; }
    }
    private static bool IsAppRunning(string process) { return Process.GetProcessesByName(process).Length > 0; }
    private static string ColdState() { return IsAppRunning("QQ") + ":" + IsAppRunning("Weixin"); }
    private static void WriteColdStatus(string home,string name,int key,bool running,bool registered) { File.WriteAllText(Path.Combine(home,name+"-status.txt"),DateTime.Now.ToString("s")+" registered="+registered+" enabled="+(key!=0)+(running?" deferred while app is running":"")+" key="+(key==0?"disabled":"Alt+"+(char)key)+" mode=RegisterHotKey launch-only PID="+Process.GetCurrentProcess().Id); }
    private static bool IsWorkBuddyRunning() { return Process.GetProcessesByName("WorkBuddy").Length > 0 || Process.GetProcessesByName("WorkBuddy-app").Length > 0; }
    private static int ReadHotkeyLetter(string home, string file, int fallback) { try { int value; string path=Path.Combine(home,file); return File.Exists(path) && int.TryParse(File.ReadAllText(path).Trim(),out value) && (value==0 || (value>=65 && value<=90)) ? value : fallback; } catch { return fallback; } }
    private static void WriteWorkBuddyStatus(string home, int key, bool running, bool registered) { File.WriteAllText(Path.Combine(home,"workbuddy-hotkey-status.txt"),DateTime.Now.ToString("s")+" registered="+registered+" enabled="+(key!=0)+(running?" deferred while WorkBuddy is running":"")+" key="+(key==0?"disabled":"Alt+"+(char)key)+" mode=RegisterHotKey launch-only PID="+Process.GetCurrentProcess().Id); }
    private static int ReadFunctionKey(string home, string name, int fallback)
    {
        string path = Path.Combine(home, name); int key;
        if (!File.Exists(path)) return fallback;
        if (!int.TryParse(File.ReadAllText(path).Trim(), out key)) return fallback;
        return key == 0 || (key >= 0x70 && key <= 0x7B) ? key : fallback;
    }
    private static void WriteFunctionKeyStatus(string home, string name, int key, bool running, bool registered = false)
    {
        string text = DateTime.Now.ToString("s") + " registered=" + registered + " enabled=" + (key != 0) + (running ? " deferred while QQMusic is running" : "") + " key=" + (key == 0 ? "disabled" : "Alt+F" + (key - 0x6F)) + " PID=" + Process.GetCurrentProcess().Id;
        File.WriteAllText(Path.Combine(home, name + "-status.txt"), text);
    }
    private static void QueueAltEscape(int slot, int key, bool shift, string home)
    {
        if (Interlocked.CompareExchange(ref pendingActions[slot], 1, 0) != 0) return;
        try {
            var worker = new Thread(() => {
                try {
                    for (int i = 0; i < 2000 && GetAsyncKeyState(key) < 0; i++) Thread.Sleep(5);
                    if (GetAsyncKeyState(key) < 0) return;
                    bool addAlt = GetAsyncKeyState(0x12) >= 0;
                    bool addShift = shift && GetAsyncKeyState(0x10) >= 0;
                    if (addAlt) keybd_event(0xA4, 0, 0, UIntPtr.Zero);
                    if (addShift) keybd_event(0xA0, 0, 0, UIntPtr.Zero);
                    keybd_event(0x1B, 0, 0, UIntPtr.Zero); keybd_event(0x1B, 0, 2, UIntPtr.Zero);
                    if (addShift) keybd_event(0xA0, 0, 2, UIntPtr.Zero);
                    if (addAlt) keybd_event(0xA4, 0, 2, UIntPtr.Zero);
                    File.AppendAllText(Path.Combine(home, "alt-dot-hotkeys.log"), DateTime.Now.ToString("s") + " Alt" + (shift ? "+Shift" : "") + "+OEM3 -> Alt" + (shift ? "+Shift" : "") + "+Esc" + Environment.NewLine);
                } catch (Exception ex) { try { File.AppendAllText(Path.Combine(home, "alt-dot-hotkeys.log"), DateTime.Now.ToString("s") + " error=" + ex.GetType().Name + Environment.NewLine); } catch { } }
                finally { Interlocked.Exchange(ref pendingActions[slot], 0); }
            });
            worker.IsBackground = true; worker.Name = "Boss Alt-dot mapping"; worker.Start();
        } catch { Interlocked.Exchange(ref pendingActions[slot], 0); throw; }
    }
}
