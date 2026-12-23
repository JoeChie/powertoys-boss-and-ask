using System;
using System.IO;
using System.Threading;
using System.Runtime.InteropServices;
using System.Text;
using System.Collections.Generic;

internal static class MinimizeToggle {
    const string Marker="JoeChie.Boss.MinimizeRestore";
    const string OrderMarker="JoeChie.Boss.MinimizeRestore.Order";
    const string OldMaximizeMarker="JoeChie.Boss.MinimizeRestore.Maximized";
    static int pending;
    static long order;
    static long actionEpoch;
    static long recentMinimizedWindow;
    [StructLayout(LayoutKind.Sequential)] struct WindowEntry { public IntPtr handle; public long order; }
    [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] static extern IntPtr GetAncestor(IntPtr w,uint flags);
    [DllImport("user32.dll")] static extern bool IsWindow(IntPtr w);
    [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr w);
    [DllImport("user32.dll")] static extern bool IsIconic(IntPtr w);
    [DllImport("user32.dll")] static extern IntPtr GetShellWindow();
    delegate bool EnumWindowsProc(IntPtr w,IntPtr data);
    [DllImport("user32.dll")] static extern bool EnumWindows(EnumWindowsProc callback,IntPtr data);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern int GetClassName(IntPtr w,StringBuilder name,int count);
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr w,out uint pid);
    [DllImport("user32.dll")] static extern bool ShowWindowAsync(IntPtr w,int show);
    [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr w);
    [DllImport("user32.dll")] static extern short GetAsyncKeyState(int key);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern bool SetProp(IntPtr w,string key,IntPtr value);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern IntPtr GetProp(IntPtr w,string key);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern IntPtr RemoveProp(IntPtr w,string key);

    static void Log(string message) {
        try {
            string file=Path.Combine(Path.GetDirectoryName(typeof(MinimizeToggle).Assembly.Location),"minimize-toggle.log");
            if(File.Exists(file)&&new FileInfo(file).Length>65536) File.WriteAllText(file,"");
            File.AppendAllText(file,DateTime.Now.ToString("s")+" "+message+Environment.NewLine);
        } catch {}
    }
    static string ClassName(IntPtr w) {
        var name=new StringBuilder(256);
        GetClassName(w,name,name.Capacity);
        return name.ToString();
    }
    static bool IsShellSurface(IntPtr w) {
        if(w==IntPtr.Zero || w==GetShellWindow())return true;
        string cls=ClassName(w);
        return cls=="Progman" || cls=="WorkerW" || cls=="Shell_TrayWnd" || cls=="Shell_SecondaryTrayWnd" || cls.StartsWith("XamlExplorerHostIslandWindow",StringComparison.OrdinalIgnoreCase);
    }
    static bool HasVisibleAppWindow() {
        bool found=false;
        EnumWindows((w,data)=>{
            if(!IsWindowVisible(w) || IsIconic(w) || IsShellSurface(w))return true;
            string cls=ClassName(w);
            if(cls=="#32768")return true;
            found=true;
            return false;
        },IntPtr.Zero);
        return found;
    }
    static bool HasCycleWindow() {
        bool found=false;
        EnumWindows((w,data)=>{
            if(GetProp(w,Marker)!=IntPtr.Zero){found=true;return false;}
            return true;
        },IntPtr.Zero);
        return found;
    }
    static bool AllCycleWindowsMinimized() {
        bool found=false;
        bool active=false;
        EnumWindows((w,data)=>{
            if(GetProp(w,Marker)==IntPtr.Zero)return true;
            found=true;
            if(IsWindowVisible(w) && !IsIconic(w)){active=true;return false;}
            return true;
        },IntPtr.Zero);
        return found && !active;
    }
    static bool IsDesktopState(IntPtr w) {
        string cls=ClassName(w);
        if(w==GetShellWindow() || cls=="Progman" || cls=="WorkerW")return true;
        // After the last app window is minimized, Windows may leave the taskbar
        // as the foreground window instead of activating Progman/WorkerW.
        if((cls=="Shell_TrayWnd" || cls=="Shell_SecondaryTrayWnd") && AllCycleWindowsMinimized())return true;
        if((cls=="tooltips_class32" || cls=="#32768") && AllCycleWindowsMinimized())return true;
        // Some shells keep the last minimized HWND as foreground for a moment.
        return IsIconic(w) && AllCycleWindowsMinimized();
    }
    public static IntPtr ResolveMaximizeTarget(IntPtr foreground) {
        if(!IsDesktopState(foreground))return foreground;
        IntPtr latest=IntPtr.Zero;
        long latestOrder=long.MinValue;
        EnumWindows((w,data)=>{
            if(!IsWindow(w) || !IsWindowVisible(w) || GetProp(w,Marker)==IntPtr.Zero)return true;
            long current=GetProp(w,OrderMarker).ToInt64();
            if(current>latestOrder){latestOrder=current;latest=w;}
            return true;
        },IntPtr.Zero);
        if(latest!=IntPtr.Zero)return latest;
        // When windows were minimized outside the Boss cycle, use the first
        // eligible app window in z-order (EnumWindows returns topmost first).
        EnumWindows((w,data)=>{
            if(!IsWindow(w) || !IsWindowVisible(w) || !IsIconic(w) || IsShellSurface(w))return true;
            string cls=ClassName(w);
            if(cls=="#32768" || cls=="tooltips_class32")return true;
            latest=w;
            return false;
        },IntPtr.Zero);
        return latest;
    }
    static void RemoveMarkers(IntPtr w) {
        RemoveProp(w,Marker);
        RemoveProp(w,OrderMarker);
        RemoveProp(w,OldMaximizeMarker);
    }
    static long NextOrder() {
        long next=Interlocked.Increment(ref order);
        if(next!=1)return next;
        long max=0;
        EnumWindows((w,data)=>{
            if(GetProp(w,Marker)==IntPtr.Zero)return true;
            long value=GetProp(w,OrderMarker).ToInt64();
            if(value>max)max=value;
            return true;
        },IntPtr.Zero);
        next=max+1;
        Interlocked.Exchange(ref order,next);
        return next;
    }
    public static void Queue(int key) {
        if(Interlocked.CompareExchange(ref pending,1,0)!=0)return;
        long epoch=Interlocked.Increment(ref actionEpoch);
        Interlocked.Exchange(ref recentMinimizedWindow,0);
        IntPtr foreground=GetForegroundWindow();
        try {
            var worker=new Thread(()=>{
                try {
                    for(int i=0;i<2000 && GetAsyncKeyState(key)<0;i++)Thread.Sleep(5);
                    if(GetAsyncKeyState(key)>=0)Toggle(foreground,epoch);
                } catch(Exception ex) {Log("error="+ex.GetType().Name);}
                finally {Interlocked.Exchange(ref pending,0);}
            });
            worker.IsBackground=true;
            worker.Name="Boss minimize or restore window cycle";
            worker.SetApartmentState(ApartmentState.STA);
            worker.Start();
        } catch {
            Interlocked.Exchange(ref pending,0);
            throw;
        }
    }
    public static void MarkOtherAction() {
        Interlocked.Increment(ref actionEpoch);
        Interlocked.Exchange(ref recentMinimizedWindow,0);
    }
    public static bool RestoreRecentMinimizedWindow() {
        long handle=Interlocked.Exchange(ref recentMinimizedWindow,0);
        if(handle==0)return false;
        IntPtr window=new IntPtr(handle);
        if(!IsWindow(window) || GetProp(window,Marker)==IntPtr.Zero || !IsIconic(window)) {
            Log("recent minimize restore skipped window="+window+" valid="+IsWindow(window)+" iconic="+IsIconic(window));
            return false;
        }
        if(!ShowWindowAsync(window,9)) {
            Log("recent minimize restore request failed window="+window);
            return false;
        }
        for(int i=0;i<40 && IsWindow(window) && (IsIconic(window)||!IsWindowVisible(window));i++)Thread.Sleep(20);
        if(!IsWindow(window) || IsIconic(window) || !IsWindowVisible(window)) {
            Log("recent minimize restore did not complete window="+window);
            return false;
        }
        RemoveMarkers(window);
        for(int i=0;i<10 && GetForegroundWindow()!=window;i++) {
            SetForegroundWindow(window);
            Thread.Sleep(25);
        }
        Interlocked.Increment(ref actionEpoch);
        Log("restored immediately minimized window="+window+" foreground="+GetForegroundWindow());
        return true;
    }
    static void Toggle(IntPtr capturedForeground,long epoch) {
        IntPtr current=GetForegroundWindow();
        // The final minimize can leave Windows on a transient/owner HWND for a
        // short time instead of the desktop or taskbar. Treat the cycle as
        // complete based on the actual window set, before comparing HWNDs.
        bool cycleComplete=HasCycleWindow() && AllCycleWindowsMinimized() && !HasVisibleAppWindow();
        if(cycleComplete || IsDesktopState(current)) {
            Log("restore decision cycleComplete="+cycleComplete+" foreground="+current+" class="+ClassName(current));
            RestoreCycle();
            return;
        }
        if(current!=capturedForeground) {
            Log("foreground changed before action captured="+capturedForeground+" current="+current+" class="+ClassName(current));
            return;
        }
        MinimizeCurrent(current,epoch);
    }
    static void MinimizeCurrent(IntPtr foreground,long epoch) {
        if(foreground==IntPtr.Zero)return;
        IntPtr window=GetAncestor(foreground,3);
        if(window==IntPtr.Zero || !IsWindow(window) || !IsWindowVisible(window) || IsIconic(window))return;
        string cls=ClassName(window);
        uint pid;
        GetWindowThreadProcessId(window,out pid);
        if(cls=="Progman" || cls=="WorkerW" || cls=="Shell_TrayWnd" || cls=="Shell_SecondaryTrayWnd" || cls.StartsWith("XamlExplorerHostIslandWindow",StringComparison.OrdinalIgnoreCase) || cls=="#32768" || cls=="tooltips_class32")return;
        long next=NextOrder();
        if(!SetProp(window,Marker,new IntPtr(1)) || !SetProp(window,OrderMarker,new IntPtr(next))) {
            RemoveMarkers(window);
            Log("could not mark window for cycle window="+window);
            return;
        }
        if(!ShowWindowAsync(window,6)) {
            RemoveMarkers(window);
            Log("minimize request failed window="+window);
            return;
        }
        for(int i=0;i<30 && IsWindow(window) && !IsIconic(window);i++)Thread.Sleep(20);
        if(!IsWindow(window) || !IsIconic(window)) {
            RemoveMarkers(window);
            Log("minimize did not complete window="+window);
            return;
        }
        if(Interlocked.Read(ref actionEpoch)==epoch)Interlocked.Exchange(ref recentMinimizedWindow,window.ToInt64());
        Log("minimized window="+window+" ownerPid="+pid+" cycleOrder="+next+" nextForeground="+GetForegroundWindow());
    }
    static void RestoreCycle() {
        UndoShellMinimizeAll();
        var windows=new List<WindowEntry>();
        EnumWindows((w,data)=>{
            if(!IsWindow(w) || GetProp(w,Marker)==IntPtr.Zero)return true;
            IntPtr orderValue=GetProp(w,OrderMarker);
            windows.Add(new WindowEntry {handle=w,order=orderValue.ToInt64()});
            return true;
        },IntPtr.Zero);
        windows.Sort((a,b)=>a.order.CompareTo(b.order));
        int restored=0;
        IntPtr last=IntPtr.Zero;
        foreach(WindowEntry entry in windows) {
            IntPtr w=entry.handle;
            if(!IsWindow(w))continue;
            if(IsIconic(w) || !IsWindowVisible(w)) {
                int command=IsIconic(w)?9:5;
                if(!ShowWindowAsync(w,command)) {
                    Log("restore request failed window="+w);
                    continue;
                }
                for(int i=0;i<40 && IsWindow(w) && (IsIconic(w)||!IsWindowVisible(w));i++)Thread.Sleep(20);
                if(!IsWindow(w) || IsIconic(w) || !IsWindowVisible(w)) {
                    Log("restore did not complete window="+w+" iconic="+IsIconic(w)+" visible="+IsWindowVisible(w));
                    continue;
                }
            }
            RemoveMarkers(w);
            restored++;
            last=w;
        }
        if(last!=IntPtr.Zero) {
            for(int i=0;i<10 && GetForegroundWindow()!=last;i++) {
                SetForegroundWindow(last);
                Thread.Sleep(25);
            }
        }
        long remainingMax=0;
        EnumWindows((w,data)=>{
            if(GetProp(w,Marker)==IntPtr.Zero)return true;
            long value=GetProp(w,OrderMarker).ToInt64();
            if(value>remainingMax)remainingMax=value;
            return true;
        },IntPtr.Zero);
        Log("restored cycle windows="+restored+" remaining="+(windows.Count-restored)+" foreground="+GetForegroundWindow());
        Interlocked.Exchange(ref order,remainingMax);
    }
    static void UndoShellMinimizeAll() {
        object shell=null;
        try {
            Type type=Type.GetTypeFromProgID("Shell.Application");
            if(type==null)return;
            shell=Activator.CreateInstance(type);
            type.InvokeMember("UndoMinimizeALL",System.Reflection.BindingFlags.InvokeMethod,null,shell,null);
            Log("called Shell.UndoMinimizeALL");
        } catch(Exception ex) {Log("Shell.UndoMinimizeALL failed="+ex.GetType().Name);}
        finally {if(shell!=null && Marshal.IsComObject(shell))try{Marshal.FinalReleaseComObject(shell);}catch{}}
    }
}
