using System;
using System.Collections.Generic;
using System.Diagnostics;
using Wox.Plugin;
using System.Threading;
using System.Runtime.InteropServices;
using System.IO;

internal static class WidgetIdleCleanup {
    delegate bool EnumProc(IntPtr hwnd, IntPtr arg);
    [DllImport("user32.dll")] static extern bool EnumWindows(EnumProc cb, IntPtr arg);
    [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr hwnd);
    [DllImport("user32.dll")] static extern bool IsIconic(IntPtr hwnd);
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr hwnd, out uint pid);
    [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr hwnd, out Rect rect);
    [DllImport("dwmapi.dll")] static extern int DwmGetWindowAttribute(IntPtr hwnd, int attr, out int value, int size);
    [StructLayout(LayoutKind.Sequential)] struct Rect { public int L,T,R,B; }
    static readonly int Session = Process.GetCurrentProcess().SessionId;
    static readonly string Root = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "WindowsApps") + Path.DirectorySeparatorChar;
    static readonly string[] Names = {"WidgetBoard","WidgetService","Widgets"};

    static bool Verified(Process p, string name) {
        try {
            if(p.SessionId != Session) return false;
            string path = p.MainModule.FileName;
            if(!path.StartsWith(Root,StringComparison.OrdinalIgnoreCase)) return false;
            string rel=path.Substring(Root.Length);
            if(name=="WidgetService")
                return rel.StartsWith("Microsoft.WidgetsPlatformRuntime_",StringComparison.OrdinalIgnoreCase)
                    && rel.EndsWith(@"\WidgetService\WidgetService.exe",StringComparison.OrdinalIgnoreCase);
            return rel.StartsWith("MicrosoftWindows.Client.WebExperience_",StringComparison.OrdinalIgnoreCase)
                && rel.EndsWith(name=="WidgetBoard" ? @"\WidgetBoard.exe" : @"\Dashboard\Widgets.exe",StringComparison.OrdinalIgnoreCase);
        } catch { return false; }
    }
    static List<Process> Find() {
        var list=new List<Process>();
        foreach(string name in Names) foreach(Process p in Process.GetProcessesByName(name))
            if(Verified(p,name)) list.Add(p); else p.Dispose();
        return list;
    }
    static bool HasVisiblePanel(List<Process> list) {
        var ids=new HashSet<uint>();
        foreach(Process p in list) if(p.ProcessName!="WidgetService") ids.Add((uint)p.Id);
        bool visible=false;
        EnumWindows(delegate(IntPtr w,IntPtr arg){
            uint id; GetWindowThreadProcessId(w,out id);
            if(!ids.Contains(id) || !IsWindowVisible(w) || IsIconic(w)) return true;
            int cloak; Rect r;
            if(DwmGetWindowAttribute(w,14,out cloak,4)==0 && cloak!=0) return true;
            if(!GetWindowRect(w,out r) || r.R-r.L<100 || r.B-r.T<100) return true;
            visible=true; return false;
        },IntPtr.Zero);
        return visible;
    }
    static void Log(string folder, string message) {
        try {
            string file=Path.Combine(folder,"widget-cleanup.log");
            if(File.Exists(file) && new FileInfo(file).Length>65536) File.WriteAllText(file,"");
            File.AppendAllText(file,DateTime.Now.ToString("s")+" "+message+Environment.NewLine);
        } catch {}
    }
    public static void Follow(WaitHandle stop) {
        if(Session==0) return;
        string folder=Path.GetDirectoryName(typeof(WidgetIdleCleanup).Assembly.Location);
        using(var mutex=new Mutex(false,@"Local\WidgetIdleCleanup-20261113")) {
            try {if(!mutex.WaitOne(0)) return;} catch(AbandonedMutexException) {}
            int idle=0;
            var history=new Queue<DateTime>();
            bool? priorVisible=null;
            Log(folder, "started inside PowerToys Run; PID="+Process.GetCurrentProcess().Id);
            while(!stop.WaitOne(0)) {
                var list=Find();
                try {
                    bool visible=HasVisiblePanel(list);
                    if(priorVisible!=visible) {Log(folder, visible?"panel visible":"no visible panel"); priorVisible=visible;}
                    if(visible || list.Count==0) idle=0; else idle++;
                    if(visible) history.Clear();
                    var now=DateTime.UtcNow;
                    while(history.Count>0 && now-history.Peek()>TimeSpan.FromMinutes(2)) history.Dequeue();
                    if(idle>=5 && history.Count<2 && !stop.WaitOne(0)) {
                        // Re-enumerate just before termination to catch a newly opened panel.
                        var fresh=Find();
                        try {
                            if(!HasVisiblePanel(fresh)) {
                                foreach(Process p in list) {
                                    try {
                                        if(!p.HasExited && Verified(p,p.ProcessName)){
                                            string target=p.ProcessName+" "+p.Id;
                                            p.Kill(); Log(folder, "stopped "+target);
                                        }
                                    } catch(Exception e) {Log(folder, "stop failed "+e.GetType().Name);}
                                }
                                history.Enqueue(now);
                            }
                        } finally {foreach(Process p in fresh) p.Dispose();}
                        idle=0;
                    }
                } catch(Exception e) {idle=0;Log(folder, "check failed "+e.GetType().Name);}
                finally {foreach(Process p in list) p.Dispose();}
                if(stop.WaitOne(2000)) return;
            }
        }
    }
}
