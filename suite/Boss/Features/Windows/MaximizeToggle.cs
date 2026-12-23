using System;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;

internal static class MaximizeToggle
{
    private static int pending;
    [DllImport("user32.dll")] private static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] private static extern IntPtr GetAncestor(IntPtr window, uint flags);
    [DllImport("user32.dll")] private static extern bool IsWindow(IntPtr window);
    [DllImport("user32.dll")] private static extern bool IsWindowVisible(IntPtr window);
    [DllImport("user32.dll")] private static extern bool IsIconic(IntPtr window);
    [DllImport("user32.dll")] private static extern bool IsZoomed(IntPtr window);
    [DllImport("user32.dll")] private static extern bool ShowWindowAsync(IntPtr window, int command);
    [DllImport("user32.dll")] private static extern short GetAsyncKeyState(int key);

    public static void Queue(int key)
    {
        if (Interlocked.CompareExchange(ref pending, 1, 0) != 0) return;
        IntPtr captured = GetForegroundWindow();
        try
        {
            var worker = new Thread(() =>
            {
                try
                {
                    for (int i = 0; i < 2000 && GetAsyncKeyState(key) < 0; i++) Thread.Sleep(5);
                    if (GetAsyncKeyState(key) >= 0 && GetForegroundWindow() == captured)
                    {
                        if (MinimizeToggle.RestoreRecentMinimizedWindow()) return;
                        IntPtr target = MinimizeToggle.ResolveMaximizeTarget(captured);
                        if (target != IntPtr.Zero) Maximize(target);
                    }
                }
                catch (Exception ex) { Log("error=" + ex.GetType().Name); }
                finally { Interlocked.Exchange(ref pending, 0); }
            });
            worker.IsBackground = true;
            worker.Name = "Boss maximize foreground window";
            worker.SetApartmentState(ApartmentState.STA);
            worker.Start();
        }
        catch { Interlocked.Exchange(ref pending, 0); throw; }
    }

    private static void Maximize(IntPtr captured)
    {
        if (captured == IntPtr.Zero) return;
        IntPtr window = GetAncestor(captured, 2); // GA_ROOT
        if (window == IntPtr.Zero || !IsWindow(window) || !IsWindowVisible(window)) return;
        bool minimized = IsIconic(window);
        bool maximized = IsZoomed(window);
        int command = minimized || maximized ? 9 : 3; // Restore preserves the prior windowed or maximized bounds.
        bool requested = ShowWindowAsync(window, command);
        for (int i = 0; requested && i < 30 && IsWindow(window); i++)
        {
            if (command == 9 ? !IsIconic(window) : IsZoomed(window)) break;
            Thread.Sleep(20);
        }
        Log((minimized ? "restore-minimized" : maximized ? "restore-windowed" : "maximize") + " requested=" + requested + " minimized=" + IsIconic(window) + " maximized=" + IsZoomed(window) + " hwnd=" + window);
    }

    private static void Log(string message)
    {
        try
        {
            string path = Path.Combine(Path.GetDirectoryName(typeof(MaximizeToggle).Assembly.Location), "maximize-hotkey.log");
            File.AppendAllText(path, DateTime.Now.ToString("s") + " " + message + Environment.NewLine);
        }
        catch { }
    }
}
