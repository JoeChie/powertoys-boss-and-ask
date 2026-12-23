using System;
using System.Collections.Generic;
using System.Diagnostics;
using Wox.Plugin;
using System.Threading;
using System.Runtime.InteropServices;
using System.IO;

public sealed class Main : IPlugin, IDisposable
{
    public static string PluginID { get { return "6C760A452FEA4BA59229BD80F0338CDF"; } }
    public string Name { get { return "自定义老板键"; } }
    public string Description { get { return "管理应用快捷键、逐个最小化与日语输入"; } }
    private readonly ManualResetEvent stop = new ManualResetEvent(false);
    public void Init(PluginInitContext context) {
        var worker = new Thread(() => JapaneseIme.Follow(stop));
        worker.IsBackground = true;
        worker.Name = "Boss Japanese IME";
        worker.Start();
        // Keep native Widgets lifecycle unless cleanup is explicitly enabled.
        if (!File.Exists(Path.Combine(Path.GetDirectoryName(typeof(Main).Assembly.Location), "widget-cleanup-disabled.flag"))) {
        var widgets = new Thread(() => WidgetIdleCleanup.Follow(stop));
        widgets.IsBackground = true;
        widgets.Name = "Boss Widgets Idle Cleanup";
        widgets.Start();
        }
        CodexRegisteredHotkey.Start();
        VolumeKeyboardHook.Start(Path.GetDirectoryName(typeof(Main).Assembly.Location));
    }
    public void Dispose() { stop.Set(); CodexRegisteredHotkey.Stop(); VolumeKeyboardHook.Stop(); }

    public List<Result> Query(Query query)
    {
        var results = new List<Result>();
        var term = (query.Search ?? "").Trim();
        if (!String.Equals(query.ActionKeyword, "boss", StringComparison.OrdinalIgnoreCase)
            && !String.Equals(term, "boss", StringComparison.OrdinalIgnoreCase)
            && !term.Contains("老板键"))
            return results;

        results.Add(new Result {
            Title = "自定义老板键",
            SubTitle = "管理应用老板键和日语自动平假名",
            IcoPath = "Boss.png",
            Score = 100,
            Action = _ => {
                string folder = Path.GetDirectoryName(typeof(Main).Assembly.Location);
                Process.Start(new ProcessStartInfo(Path.Combine(folder, "BossSettings.exe")) { UseShellExecute = true });
                return true;
            }
        });
        return results;
    }
}
