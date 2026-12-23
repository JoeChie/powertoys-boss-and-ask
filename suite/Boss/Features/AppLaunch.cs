using System;
using System.Diagnostics;
using System.IO;
using System.Collections.Generic;

internal static class AppLaunch
{
    private static string Home { get { return Path.GetDirectoryName(typeof(AppLaunch).Assembly.Location); } }
    internal static string Value(string key, string fallback)
    {
        string file = Path.Combine(Home, "apps.ini");
        if (File.Exists(file))
            foreach (string line in File.ReadAllLines(file))
            {
                string t = line.Trim();
                if (t.StartsWith("#") || t.StartsWith(";")) continue;
                int i = t.IndexOf('=');
                if (i > 0 && String.Equals(t.Substring(0, i).Trim(), key, StringComparison.OrdinalIgnoreCase))
                {
                    string value = t.Substring(i + 1).Trim().Trim('"');
                    return value.Length == 0 ? fallback : Environment.ExpandEnvironmentVariables(value);
                }
            }
        return fallback;
    }
    internal static string Resolve(string key)
    {
        string configured = Value(key + ".Path", "");
        if (configured.Length != 0)
        {
            if (!File.Exists(configured)) throw new FileNotFoundException("Configured " + key + ".Path not found", configured);
            return configured;
        }
        string names = key == "GameViewer" ? "UU远程|UU Remote" :
            key == "WeChatCold" ? "微信|WeChat" :
            key == "QQCold" ? "QQ|腾讯QQ" :
            key == "QQMusic" ? "QQ音乐|QQMusic" :
            key == "DeepSeek Harness" ? "DeepSeek Harness" : key;
        var matches = new List<string>();
        foreach (string root in new string[] { Environment.GetFolderPath(Environment.SpecialFolder.StartMenu), Environment.GetFolderPath(Environment.SpecialFolder.CommonStartMenu) })
        {
            if (String.IsNullOrEmpty(root) || !Directory.Exists(root)) continue;
            try
            {
                foreach (string file in Directory.GetFiles(root, "*.lnk", SearchOption.AllDirectories))
                    foreach (string name in names.Split('|'))
                        if (String.Equals(Path.GetFileNameWithoutExtension(file), name, StringComparison.OrdinalIgnoreCase))
                        { matches.Add(file); break; }
            }
            catch (UnauthorizedAccessException) { }
            catch (IOException) { }
        }
        if (matches.Count == 1) return matches[0];
        throw new FileNotFoundException("Set " + key + ".Path in apps.ini to the installed .exe or .lnk.");
    }
    internal static void Start(string key)
    {
        string path = Resolve(key);
        using (Process.Start(new ProcessStartInfo(path) { UseShellExecute = true })) { }
    }
    internal static string IconExecutable(string key)
    {
        try
        {
            string path = Resolve(key);
            if (String.Equals(Path.GetExtension(path), ".exe", StringComparison.OrdinalIgnoreCase)) return path;
        }
        catch (IOException) { }
        foreach (Process p in Process.GetProcessesByName(key))
            using (p) { try { string path = p.MainModule.FileName; if (File.Exists(path)) return path; } catch { } }
        return null;
    }
}
