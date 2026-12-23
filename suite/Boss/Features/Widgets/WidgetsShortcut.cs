using System; using System.Threading; using System.IO; using System.Runtime.InteropServices;
// Handle Win+Q only after physical keys are released. Native Win+W is tagged
// with the current Keyboard Manager shortcut marker so Win+W->Win+N is bypassed.
internal static class WidgetsShortcut {
    delegate IntPtr HookProc(int code, IntPtr message, IntPtr data);
    static readonly HookProc callback = Hook;
    static IntPtr hook;
    static bool captured;
    static int generation;
    static string folder;
    [StructLayout(LayoutKind.Sequential)] struct Key { public uint vk, scan, flags, time; public UIntPtr extra; }
    [StructLayout(LayoutKind.Sequential)] struct Keyboard { public ushort vk, scan; public uint flags,time; public UIntPtr extra; }
    [StructLayout(LayoutKind.Explicit)] struct Union { [FieldOffset(0)] public Keyboard keyboard; [FieldOffset(0)] public Mouse mouse; }
    [StructLayout(LayoutKind.Sequential)] struct Mouse { public int x,y; public uint data,flags,time; public UIntPtr extra; }
    [StructLayout(LayoutKind.Sequential)] struct Input { public uint type; public Union data; }
    [DllImport("user32.dll",SetLastError=true)] static extern IntPtr SetWindowsHookEx(int id,HookProc proc,IntPtr module,uint thread);
    [DllImport("user32.dll")] static extern bool UnhookWindowsHookEx(IntPtr hook);
    [DllImport("user32.dll")] static extern IntPtr CallNextHookEx(IntPtr hook,int code,IntPtr message,IntPtr data);
    [DllImport("user32.dll")] static extern short GetAsyncKeyState(int key);
    [DllImport("user32.dll",SetLastError=true)] static extern uint SendInput(uint count,Input[] inputs,int size);
    [DllImport("kernel32.dll",CharSet=CharSet.Unicode)] static extern IntPtr GetModuleHandle(string name);
    static bool Down(int key) { return GetAsyncKeyState(key)<0; }
    static Input Event(ushort key,uint flags) { return new Input { type=1,data=new Union { keyboard=new Keyboard {vk=key,flags=flags,extra=new UIntPtr(0x101)} } }; }
    static void Log(string line) { try {File.AppendAllText(Path.Combine(folder,"widgets-shortcut.log"),DateTime.Now.ToString("s")+" "+line+Environment.NewLine);} catch{} }
    public static void Start() {
        folder=Path.GetDirectoryName(typeof(WidgetsShortcut).Assembly.Location);
        hook=SetWindowsHookEx(13,callback,GetModuleHandle(null),0);
        Log("hook="+hook+" error="+(hook==IntPtr.Zero?Marshal.GetLastWin32Error():0));
    }
    public static void Stop() { Interlocked.Increment(ref generation); if(hook!=IntPtr.Zero) UnhookWindowsHookEx(hook); hook=IntPtr.Zero; }
    static IntPtr Hook(int code,IntPtr msg,IntPtr data) {
        try {
            if(code>=0) {
                Key key=(Key)Marshal.PtrToStructure(data,typeof(Key));
                if((key.flags & 0x10)==0) {
                    bool down=msg.ToInt64()==0x100 || msg.ToInt64()==0x104;
                    bool up=msg.ToInt64()==0x101 || msg.ToInt64()==0x105;
                    if(key.vk==81 && down && (captured || ((Down(91)||Down(92)) && !Down(16) && !Down(17) && !Down(18)))) {
                        if(!captured) {
                            captured=true; Interlocked.Increment(ref generation);
                            Input[] dummy={Event(255,0),Event(255,2)};
                            SendInput(2,dummy,Marshal.SizeOf(typeof(Input)));
                        }
                        return new IntPtr(1);
                    }
                    if(key.vk==81 && up && captured) {
                        captured=false; int ticket=generation;
                        ThreadPool.QueueUserWorkItem(_=>Open(ticket));
                        return new IntPtr(1);
                    }
                    if(down && key.vk!=91 && key.vk!=92) Interlocked.Increment(ref generation);
                }
            }
        } catch(Exception ex) {Log("hook error="+ex.GetType().Name);}
        return CallNextHookEx(hook,code,msg,data);
    }
    static void Open(int ticket) {
        try {
            for(int i=0;i<300;i++) {
                if(ticket!=generation) return;
                if(!Down(81) && !Down(91) && !Down(92)) {
                    Thread.Sleep(30);
                    if(ticket!=generation || Down(81)||Down(91)||Down(92)||Down(16)||Down(17)||Down(18)) return;
                    Input[] keys={Event(91,0),Event(87,0),Event(87,2),Event(91,2)};
                    uint sent=SendInput(4,keys,Marshal.SizeOf(typeof(Input)));
                    Log("native Win+W sent="+sent+" error="+(sent==4?0:Marshal.GetLastWin32Error()));
                    return;
                }
                Thread.Sleep(10);
            }
            Log("cancelled: physical Windows key still held");
        }catch(Exception ex){Log("open error="+ex.GetType().Name);}
    }
}