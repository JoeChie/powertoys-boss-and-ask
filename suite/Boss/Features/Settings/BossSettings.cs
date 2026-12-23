using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Web.Script.Serialization;
using System.Windows.Forms;

internal sealed class BossSettings : Form
{
    private readonly string boss = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Boss.exe");
    private readonly string profile = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), @"Microsoft\PowerToys\Keyboard Manager\default.json");
    private readonly CheckBox enabled = new CheckBox { Text = "启用老板键", AutoSize = true };
    private readonly ComboBox app = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 320 };
    private sealed class AppChoice
    {
        public string ProcessName;
        public string Label;
        public override string ToString() { return Label; }
    }
    private readonly ComboBox letter = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 90 };
    private readonly JavaScriptSerializer json = new JavaScriptSerializer { MaxJsonLength = 4194304 };
    private readonly string codexHotkey = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), @"Microsoft\PowerToys\PowerToys Run\Plugins\Boss\codex-hotkey.txt");
    private readonly string minimizePath=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),@"Microsoft\PowerToys\PowerToys Run\Plugins\Boss\minimize-hotkey.txt");
    private readonly ToggleSwitch minimizeToggle=new ToggleSwitch {AccessibleName="当前窗口最小化与恢复开关"};
    private readonly CheckBox minimizeCtrl=new CheckBox {Text="Ctrl",AutoSize=true}, minimizeAlt=new CheckBox {Text="Alt",AutoSize=true}, minimizeShift=new CheckBox {Text="Shift",AutoSize=true}, minimizeWin=new CheckBox {Text="Win",AutoSize=true};
    private readonly ComboBox minimizeLetter=new ComboBox {DropDownStyle=ComboBoxStyle.DropDownList,Width=70,AccessibleName="最小化快捷键字母"};
    private readonly Label minimizeStatus=new Label {AutoSize=true,Margin=new Padding(0,8,0,5)};
    [System.Runtime.InteropServices.DllImport("user32.dll",SetLastError=true)] private static extern bool RegisterHotKey(IntPtr window,int id,uint modifiers,uint key);
    [System.Runtime.InteropServices.DllImport("user32.dll")] private static extern bool UnregisterHotKey(IntPtr window,int id);
    private Control CreateMinimizeCard(){
        var card=new TableLayoutPanel {Dock=DockStyle.Top,AutoSize=true,ColumnCount=2,Padding=new Padding(18),BackColor=Color.FromArgb(43,46,53),Margin=new Padding(3,0,3,12)};
        card.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));card.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        card.Controls.Add(new Label {Text="当前窗口最小化／恢复",AutoSize=true,Font=new Font(Font,FontStyle.Bold),Margin=new Padding(0,3,8,8)},0,0);
        minimizeToggle.Anchor=AnchorStyles.Top|AnchorStyles.Right;card.Controls.Add(minimizeToggle,1,0);
        var hint=new Label {Text="按一次最小化当前窗口，再按恢复原窗口。\n保留位置、大小及最大化状态。",AutoSize=true,ForeColor=Color.Silver,Margin=new Padding(0,5,0,10)};
        card.Controls.Add(hint,0,1);card.SetColumnSpan(hint,2);
        var keys=new FlowLayoutPanel {AutoSize=true,Dock=DockStyle.Top,Margin=new Padding(0)};
        keys.Controls.AddRange(new Control[]{minimizeCtrl,minimizeAlt,minimizeShift,minimizeWin,minimizeLetter});
        for(char key='A';key<='Z';key++)minimizeLetter.Items.Add(key.ToString());
        card.Controls.Add(keys,0,2);card.SetColumnSpan(keys,2);
        var save=new Button {Text="保存并重载",AutoSize=true,FlatStyle=FlatStyle.Flat,ForeColor=Color.WhiteSmoke,Margin=new Padding(0,12,0,4),Padding=new Padding(8,3,8,3)};
        save.Click+=delegate {SaveMinimizeShortcut();};card.Controls.Add(save,0,3);card.SetColumnSpan(save,2);
        card.Controls.Add(minimizeStatus,0,4);card.SetColumnSpan(minimizeStatus,2);
        var value=MinimizeShortcutConfig.Read(minimizePath);
        minimizeToggle.Checked=value.Enabled;minimizeCtrl.Checked=(value.Modifiers&2)!=0;minimizeAlt.Checked=(value.Modifiers&1)!=0;minimizeShift.Checked=(value.Modifiers&4)!=0;minimizeWin.Checked=(value.Modifiers&8)!=0;minimizeLetter.SelectedIndex=value.Key-65;
        EventHandler changed=delegate {minimizeStatus.Text="更改尚未保存，请点“保存并重载”";minimizeStatus.ForeColor=Color.Goldenrod;};
        minimizeToggle.CheckedChanged+=changed;minimizeCtrl.CheckedChanged+=changed;minimizeAlt.CheckedChanged+=changed;minimizeShift.CheckedChanged+=changed;minimizeWin.CheckedChanged+=changed;minimizeLetter.SelectedIndexChanged+=changed;
        RefreshMinimizeStatus();return card;
    }
    private void RefreshMinimizeStatus(){
        try{
            var value=MinimizeShortcutConfig.Read(minimizePath);
            if(!value.Enabled){minimizeStatus.Text="已关闭 · "+value.Display();minimizeStatus.ForeColor=Color.Silver;return;}
            string status=Path.Combine(Path.GetDirectoryName(minimizePath),"minimize-hotkey-status.txt");string record=File.Exists(status)?File.ReadAllText(status):"";
            var match=System.Text.RegularExpressions.Regex.Match(record,@"PID=(\d+)");
            bool active=false;if(match.Success){using(var process=Process.GetProcessById(int.Parse(match.Groups[1].Value))){active=process.ProcessName=="PowerToys.PowerLauncher" && !process.HasExited && process.SessionId==Process.GetCurrentProcess().SessionId;}}
            bool bound=active && record.Contains("registered=True") && record.Contains("modifiers="+value.Modifiers+" ") && record.Contains("key="+value.Key+" ");
            minimizeStatus.Text=(bound?"已开启 · ":"未加载或快捷键被占用 · ")+value.Display();minimizeStatus.ForeColor=bound?Color.LightGreen:Color.Goldenrod;
        }catch{minimizeStatus.Text="状态暂时无法读取，请刷新";minimizeStatus.ForeColor=Color.Goldenrod;}
    }
    private static bool MatchesMinimizeRule(Dictionary<string,object> rule,int modifiers,int key){
        string[] parts=Value(rule,"originalKeys").Split(';');int mods=0,letter=0;
        foreach(string part in parts){int code;if(!int.TryParse(part,out code))continue;
            if(code==17||code==162||code==163)mods|=2;else if(code==18||code==164||code==165)mods|=1;else if(code==16||code==160||code==161)mods|=4;else if(code==260||code==91||code==92)mods|=8;else letter=code;}
        return mods==modifiers && letter==key;
    }
    private void SaveMinimizeShortcut(){
        try{
            int mods=(minimizeCtrl.Checked?2:0)|(minimizeAlt.Checked?1:0)|(minimizeShift.Checked?4:0)|(minimizeWin.Checked?8:0);
            if(mods==0 || minimizeLetter.SelectedIndex<0)throw new InvalidOperationException("请至少选择一个修饰键和一个字母。");
            var value=new MinimizeShortcutConfig {Enabled=minimizeToggle.Checked,Modifiers=mods,Key=minimizeLetter.SelectedIndex+65};
            var previous=MinimizeShortcutConfig.Read(minimizePath);
            if(value.Enabled){
                if(mods==1)foreach(string name in new[]{"ChatGPT","Telegram","PhoneExperienceHost","Gemini","DeepSeek Harness"}){string path=RegisteredConfig(name);int key;if(File.Exists(path)&&int.TryParse(File.ReadAllText(path).Trim(),out key)&&key==value.Key)throw new InvalidOperationException("此快捷键已被 "+name+" 的老板键使用。");}
                if(mods==8&&value.Key==81)throw new InvalidOperationException("Win+Q 已用于小组件，请换一个组合。");
                var config=ReadProfile();foreach(string section in new[]{"remapShortcuts","remapShortcutsToText"}){var group=(Dictionary<string,object>)config[section];foreach(string scope in new[]{"global","appSpecific"})foreach(var rule in ((System.Collections.IEnumerable)group[scope]).Cast<Dictionary<string,object>>())if(MatchesMinimizeRule(rule,mods,value.Key))throw new InvalidOperationException("此快捷键已有 PowerToys 映射，请换一个组合。");}
                if(!previous.Enabled || previous.Modifiers!=mods || previous.Key!=value.Key){
                    if(!RegisterHotKey(Handle,0x6C20,0x4000|(uint)mods,(uint)value.Key))throw new InvalidOperationException("此快捷键已被系统或其他程序占用，请换一个组合。");
                    UnregisterHotKey(Handle,0x6C20);
                }
            }
            string runner=PowerToysRunner();
            if(File.Exists(minimizePath))File.Copy(minimizePath,minimizePath+".backup",true);
            File.WriteAllText(minimizePath+".pending",value.Serialize());
            if(File.Exists(minimizePath))File.Replace(minimizePath+".pending",minimizePath,null);else File.Move(minimizePath+".pending",minimizePath);
            foreach(string name in new[]{"PowerToys","PowerToys.PowerLauncher","PowerToys.KeyboardManagerEngine"})foreach(var process in Process.GetProcessesByName(name))using(process){if(process.SessionId==Process.GetCurrentProcess().SessionId){process.Kill();process.WaitForExit(3000);}}
            System.Threading.Thread.Sleep(500);Process.Start(new ProcessStartInfo(runner){UseShellExecute=true,WindowStyle=ProcessWindowStyle.Hidden});
            minimizeStatus.Text="已保存，PowerToys 正在重新加载";minimizeStatus.ForeColor=Color.LightGreen;
        }catch(Exception ex){MessageBox.Show(ex.Message,Text);}
    }
    private string RegisteredConfig(string name) {
        if (name == "ChatGPT") return codexHotkey;
        if (name == "Telegram") return Path.Combine(Path.GetDirectoryName(codexHotkey), "telegram-hotkey.txt");
        if (name == "PhoneExperienceHost") return Path.Combine(Path.GetDirectoryName(codexHotkey), "phone-hotkey.txt");
        if (name == "Gemini") return Path.Combine(Path.GetDirectoryName(codexHotkey), "gemini-hotkey.txt");
        if (name == "DeepSeek Harness") return Path.Combine(Path.GetDirectoryName(codexHotkey), "deepseek-hotkey.txt");
        if (name == "GameViewer") return Path.Combine(Path.GetDirectoryName(codexHotkey), "uuremote-hotkey.txt");
        if (name == "WorkBuddy") return Path.Combine(Path.GetDirectoryName(codexHotkey), "workbuddy-hotkey.txt");
        if (name == "QQCold") return Path.Combine(Path.GetDirectoryName(codexHotkey), "qq-cold-hotkey.txt");
        if (name == "WeChatCold") return Path.Combine(Path.GetDirectoryName(codexHotkey), "wechat-cold-hotkey.txt");
        return null;
    }

    [STAThread]
    private static void Main()
    {
        Application.EnableVisualStyles();
        Application.Run(new BossSettings());
    }

    private BossSettings()
    {
        Text = "自定义老板键";
        AutoScaleDimensions = new SizeF(96, 96);
        AutoScaleMode = AutoScaleMode.Dpi;
        ClientSize = new Size(640, 520);
        MinimumSize = new Size(500, 420);
        StartPosition = FormStartPosition.CenterScreen;
        Font = new Font("Microsoft YaHei UI", 10);
        BackColor = Color.FromArgb(32, 32, 32);
        ForeColor = Color.WhiteSmoke;
        var scroll = new Panel { Dock = DockStyle.Fill, AutoScroll = true, Padding = new Padding(24) };
        var layout = new TableLayoutPanel { Dock = DockStyle.Top, AutoSize = true, ColumnCount = 1 };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        scroll.Controls.Add(layout); Controls.Add(scroll);
        layout.Controls.Add(new Label { Text = "自定义老板键", AutoSize = true, Font = new Font(Font.FontFamily, 19, FontStyle.Bold) });
        layout.Controls.Add(new Label { Text = "选择应用，分别设置快捷键。关闭的内置应用可用快捷键启动。", AutoSize = true, Margin = new Padding(3, 8, 3, 12) });
        layout.Controls.Add(enabled);
        var appRow = new TableLayoutPanel { AutoSize = true, Dock = DockStyle.Top, ColumnCount = 2 };
        appRow.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize)); appRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        app.Dock = DockStyle.Fill;
        appRow.Controls.Add(new Label { Text = "目标应用", AutoSize = true, Padding = new Padding(0, 5, 0, 0) });
        app.Items.Add(new AppChoice { ProcessName = "PhoneExperienceHost", Label = "手机连接" });
        app.Items.Add(new AppChoice { ProcessName = "ChatGPT", Label = "Codex" });
        app.Items.Add(new AppChoice { ProcessName = "Telegram", Label = "Telegram" });
        app.Items.Add(new AppChoice { ProcessName = "Gemini", Label = "Gemini" });
        app.Items.Add(new AppChoice { ProcessName = "DeepSeek Harness", Label = "DeepSeek Harness" });
        app.Items.Add(new AppChoice { ProcessName = "GameViewer", Label = "UU远程" });
        app.Items.Add(new AppChoice { ProcessName = "WorkBuddy", Label = "WorkBuddy（仅冷启动）" });
        app.Items.Add(new AppChoice { ProcessName = "QQCold", Label = "QQ（仅冷启动）" });
        app.Items.Add(new AppChoice { ProcessName = "WeChatCold", Label = "微信（仅冷启动）" });
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "PhoneExperienceHost", "BossSettings", "PowerToys.Settings", "PowerToys.PowerLauncher", "ChatGPT", "Codex", "Telegram", "Gemini", "DeepSeek Harness", "WorkBuddy", "WorkBuddy-app", "QQ", "QQEX", "Weixin", "WeChatAppEx", "QQCold", "WeChatCold" };
        foreach (var process in Process.GetProcesses())
        {
            using (process)
            {
                try
                {
                    string name = process.ProcessName;
                    if (process.MainWindowHandle == IntPtr.Zero || !seen.Add(name)) continue;
                    if (!System.Text.RegularExpressions.Regex.IsMatch(name, @"^[A-Za-z0-9_. -]+$")) continue;
                    app.Items.Add(new AppChoice { ProcessName = name, Label = process.MainWindowTitle + " (" + name + ")" });
                }
                catch (InvalidOperationException) { }
                catch (System.ComponentModel.Win32Exception) { }
            }
        }
        app.SelectedIndex = 0;
        appRow.Controls.Add(app);
        layout.Controls.Add(appRow);
        var row = new FlowLayoutPanel { AutoSize = true };
        row.Controls.Add(new Label { Text = "快捷键   Alt +", AutoSize = true, Padding = new Padding(0, 5, 0, 0) });
        for (char key = 'A'; key <= 'Z'; key++) letter.Items.Add(key.ToString());
        row.Controls.Add(letter);
        layout.Controls.Add(row);
        var save = new Button { Text = "保存快捷键并重载", AutoSize = true, FlatStyle = FlatStyle.Flat, BackColor = Color.FromArgb(52, 57, 65), ForeColor = Color.WhiteSmoke, Padding = new Padding(12, 5, 12, 5), Margin = new Padding(3, 12, 3, 18) };
        save.Click += delegate { SaveMapping(); };
        layout.Controls.Add(save);
        app.SelectedIndexChanged += delegate { LoadSelection(save); };
        LoadSelection(save);
        layout.Controls.Add(CreateMinimizeCard());
        var imeGroup = new TableLayoutPanel { Dock = DockStyle.Top, AutoSize = true, ColumnCount = 2, Padding = new Padding(18), BackColor = Color.FromArgb(43, 46, 53), Margin = new Padding(3, 12, 3, 3) };
        imeGroup.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100)); imeGroup.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        var imeTitle = new Label { Text = "日语自动平假名", AutoSize = true, Font = new Font(Font, FontStyle.Bold), Margin = new Padding(0, 3, 10, 10) };
        imeToggle.Anchor = AnchorStyles.Top | AnchorStyles.Right;
        imeGroup.Controls.Add(imeTitle, 0, 0); imeGroup.Controls.Add(imeToggle, 1, 0);
        imeStatus.AutoSize = true; imeStatus.Margin = new Padding(0, 8, 0, 8);
        imeGroup.Controls.Add(imeStatus, 0, 1); imeGroup.SetColumnSpan(imeStatus, 2);
        var detail = new Label { Text = "切入日语输入窗口时自动进入「あ」。\n同一窗口内仍可手动切回 A。\n开关立即生效，随 PowerToys Run 运行。", AutoSize = true, Dock = DockStyle.Top, ForeColor = Color.Silver, Margin = new Padding(0, 5, 0, 0) };
        imeGroup.Controls.Add(detail, 0, 2); imeGroup.SetColumnSpan(detail, 2);
        layout.Controls.Add(imeGroup);
        string widgetsFlag = Path.Combine(Path.GetDirectoryName(codexHotkey), "widget-cleanup-disabled.flag");
        var widgetsCard = new TableLayoutPanel { Dock = DockStyle.Top, AutoSize = true, ColumnCount = 2, Padding = new Padding(18), BackColor = Color.FromArgb(43, 46, 53), Margin = new Padding(3, 12, 3, 3) };
        widgetsCard.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100)); widgetsCard.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        var widgetsToggle = new ToggleSwitch { AccessibleName = "小组件后台清理", Checked = !File.Exists(widgetsFlag), Anchor = AnchorStyles.Top | AnchorStyles.Right };
        widgetsCard.Controls.Add(new Label { Text = "小组件后台清理", AutoSize = true, Font = new Font(Font, FontStyle.Bold) }, 0, 0);
        widgetsCard.Controls.Add(widgetsToggle, 1, 0);
        var widgetsHint = new Label { Text = "空闲时结束已核实的 Windows 小组件进程。更改后请重启 PowerToys。", AutoSize = true, ForeColor = Color.Silver, Margin = new Padding(0, 8, 0, 0) };
        widgetsCard.Controls.Add(widgetsHint, 0, 1); widgetsCard.SetColumnSpan(widgetsHint, 2);
        widgetsToggle.CheckedChanged += delegate {
            try { if (widgetsToggle.Checked) { if (File.Exists(widgetsFlag)) File.Delete(widgetsFlag); } else File.WriteAllText(widgetsFlag, "disabled"); }
            catch (Exception ex) { MessageBox.Show(ex.Message, Text); }
        };
        layout.Controls.Add(widgetsCard);
        var refresh = new Button { Text = "刷新状态", AutoSize = true, FlatStyle = FlatStyle.Flat, ForeColor = Color.WhiteSmoke, Margin = new Padding(3, 14, 3, 3) };
        refresh.Click += delegate { ReloadIme(); RefreshMinimizeStatus(); }; layout.Controls.Add(refresh);
        imeToggle.CheckedChanged += delegate {
            if (loadingIme) return;
            try { if (imeToggle.Checked) { if (File.Exists(imeFlag)) File.Delete(imeFlag); } else File.WriteAllText(imeFlag, "disabled"); }
            catch (Exception ex) { MessageBox.Show(ex.Message, Text); }
            ReloadIme();
        };
        Activated += delegate { ReloadIme(); };
        Shown += delegate {
            var area = Screen.FromControl(this).WorkingArea;
            Size = new Size(Math.Min(area.Width - 32, Math.Max(MinimumSize.Width, (int)(area.Width * 0.51))), Math.Min(area.Height - 32, Math.Max(MinimumSize.Height, (int)(area.Height * 0.53))));
            CenterToScreen();
        };
        ReloadIme();
    }
    private readonly string imeFlag = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), @"Microsoft\PowerToys\PowerToys Run\Plugins\Boss\ime-disabled.flag");
    private readonly Label imeStatus = new Label();
    private readonly ToggleSwitch imeToggle = new ToggleSwitch { AccessibleName = "日语自动平假名开关" };
    private bool loadingIme;
    private void ReloadIme() {
        loadingIme = true;
        try { imeToggle.Checked = !File.Exists(imeFlag); RefreshImeStatus(imeStatus); }
        finally { loadingIme = false; }
        if (!imeToggle.Checked) { imeStatus.Text = "已关闭 · 不再检查日语输入状态"; imeStatus.ForeColor = Color.Silver; }
    }

    private void RefreshImeStatus(Label status)
    {
        status.Text = "状态：未加载，请检查 PowerToys Run 是否已开启";
        status.ForeColor = Color.Goldenrod;
        try
        {
            string path = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), @"Microsoft\PowerToys\PowerToys Run\Plugins\Boss\ime-status.txt");
            if (!File.Exists(path)) return;
            string record = File.ReadAllText(path);
            int separator = record.LastIndexOf("PID=", StringComparison.Ordinal);
            int pid;
            if (separator < 0 || !int.TryParse(record.Substring(separator + 4).Trim(), out pid)) return;
            using (var host = Process.GetProcessById(pid))
            {
                if (host.ProcessName != "PowerToys.PowerLauncher" || host.HasExited || host.SessionId != Process.GetCurrentProcess().SessionId) return;
                DateTime loaded;
                if (record.Length < 19 || !DateTime.TryParse(record.Substring(0, 19), out loaded) || host.StartTime > loaded.AddSeconds(2)) return;
                status.Text = "已开启 · 随 PowerToys Run 运行";
                status.ForeColor = Color.LightGreen;
            }
        }
        catch (Exception) { status.Text = "状态暂时无法读取，请点击刷新"; }
    }

    private void LoadSelection(Button save)
    {
        try
        {
            var name = ((AppChoice)app.SelectedItem).ProcessName;
            string registeredPath = RegisteredConfig(name);
            if (registeredPath != null && File.Exists(registeredPath)) {
                int saved;
                if (!int.TryParse(File.ReadAllText(registeredPath).Trim(), out saved)) throw new InvalidDataException("应用热键配置损坏");
                enabled.Checked = saved >= 65 && saved <= 90;
                letter.SelectedIndex = enabled.Checked ? saved - 65 : name == "Telegram" ? 23 : name == "PhoneExperienceHost" ? 2 : name == "QQCold" ? 16 : name == "WeChatCold" ? 22 : (name == "Gemini" || name == "DeepSeek Harness") ? 5 : 4;
                save.Enabled = true;
                return;
            }
            var mapping = ReadRules(ReadProfile()).FirstOrDefault(rule => IsRuleFor(rule, name));
            enabled.Checked = mapping != null;
            int key;
            if (mapping != null && int.TryParse(Value(mapping, "originalKeys").Split(';').Last(), out key) && key >= 65 && key <= 90)
                letter.SelectedIndex = key - 65;
            else
                letter.SelectedIndex = name == "ChatGPT" ? 4 : name == "Telegram" ? 23 : name == "QQCold" ? 16 : name == "WeChatCold" ? 22 : (name == "Gemini" || name == "DeepSeek Harness") ? 5 : 2;
            save.Enabled = true;
        }
        catch (Exception error)
        {
            save.Enabled = false;
            MessageBox.Show(error.Message, Text);
        }
    }

    private bool IsRuleFor(Dictionary<string, object> rule, string name)
    {
        if (!IsBossRule(rule)) return false;
        var args = Value(rule, "runProgramArgs").Split(new[] { ' ' }, 2);
        string process = args.Length == 2 ? args[1].Trim('"') : "PhoneExperienceHost";
        return String.Equals(process, name, StringComparison.OrdinalIgnoreCase);
    }
    private Dictionary<string, object> ReadProfile()
    {
        if (!File.Exists(profile)) return json.Deserialize<Dictionary<string, object>>("{\"remapKeys\":{\"inProcess\":[]},\"remapKeysToText\":{\"inProcess\":[]},\"remapShortcuts\":{\"global\":[],\"appSpecific\":[]},\"remapShortcutsToText\":{\"global\":[],\"appSpecific\":[]}}");
        return json.Deserialize<Dictionary<string, object>>(File.ReadAllText(profile));
    }

    private static string PowerToysRunner()
    {
        foreach (var p in Process.GetProcessesByName("PowerToys")) using (p) {
            try { string path = p.MainModule.FileName; if (File.Exists(path)) return path; } catch { }
        }
        foreach (var root in new[] { Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles) }) {
            string path = Path.Combine(root, @"PowerToys\PowerToys.exe"); if (File.Exists(path)) return path;
        }
        throw new FileNotFoundException("PowerToys.exe not found.");
    }

    private static Dictionary<string, object>[] ReadRules(Dictionary<string, object> config)
    {
        var shortcuts = (Dictionary<string, object>)config["remapShortcuts"];
        return ((System.Collections.IEnumerable)shortcuts["global"]).Cast<Dictionary<string, object>>().ToArray();
    }

    private static string Value(Dictionary<string, object> rule, string name)
    {
        object value;
        return rule.TryGetValue(name, out value) ? Convert.ToString(value) : "";
    }

    private bool IsBossRule(Dictionary<string, object> rule)
    {
        return String.Equals(Value(rule, "runProgramFilePath"), boss, StringComparison.OrdinalIgnoreCase);
    }

    private void SaveMapping()
    {
        try
        {
            var config = ReadProfile();
            var shortcuts = (Dictionary<string, object>)config["remapShortcuts"];
            string name = ((AppChoice)app.SelectedItem).ProcessName;
            var rules = ReadRules(config).Where(rule => !IsRuleFor(rule, name)).ToList();
            int key = letter.SelectedIndex + 65;
            int registeredKey;
            foreach (string other in new[] { "ChatGPT", "Telegram", "PhoneExperienceHost", "Gemini", "DeepSeek Harness", "GameViewer", "WorkBuddy", "QQCold", "WeChatCold" }) {
                string path = RegisteredConfig(other);
                if (other != name && enabled.Checked && File.Exists(path) && int.TryParse(File.ReadAllText(path).Trim(), out registeredKey) && registeredKey == key)
                    throw new InvalidOperationException("此快捷键已由 " + other + " 使用，请换一个字母。");
            }
            if (enabled.Checked)
            {
                var textRules = (Dictionary<string, object>)config["remapShortcutsToText"];
                var conflicts = rules.Concat(((System.Collections.IEnumerable)shortcuts["appSpecific"]).Cast<Dictionary<string, object>>())
                    .Concat(((System.Collections.IEnumerable)textRules["global"]).Cast<Dictionary<string, object>>())
                    .Concat(((System.Collections.IEnumerable)textRules["appSpecific"]).Cast<Dictionary<string, object>>());
                if (conflicts.Any(rule => new[] { "18;" + key, "164;" + key, "165;" + key }.Contains(Value(rule, "originalKeys"))))
                    throw new InvalidOperationException("此快捷键已有映射，请换一个字母。");
                if (RegisteredConfig(name) == null) rules.Add(new Dictionary<string, object> {
                    { "originalKeys", "18;" + key }, { "exactMatch", true }, { "operationType", 1 },
                    { "runProgramElevationLevel", 0 }, { "runProgramAlreadyRunningAction", 0 }, { "runProgramStartWindowType", 0 },
                    { "runProgramFilePath", boss }, { "runProgramArgs", key.ToString() + " \"" + ((AppChoice)app.SelectedItem).ProcessName + "\"" },
                    { "runProgramStartInDir", Path.GetDirectoryName(boss) }, { "unicodeText", "*Unsupported*" }
                });
            }
            shortcuts["global"] = rules.ToArray();
            var runner = PowerToysRunner();
            if (!File.Exists(runner)) throw new FileNotFoundException("找不到 PowerToys。", runner);
            var pending = profile + ".boss-pending";
            Directory.CreateDirectory(Path.GetDirectoryName(profile));
            File.WriteAllText(pending, json.Serialize(config));
            if (File.Exists(profile)) File.Replace(pending, profile, profile + ".boss-backup"); else File.Move(pending, profile);
            if (RegisteredConfig(name) != null) File.WriteAllText(RegisteredConfig(name), enabled.Checked ? key.ToString() : "0");
            foreach (var process in Process.GetProcessesByName("PowerToys"))
            {
                using (process)
                {
                    if (process.SessionId != Process.GetCurrentProcess().SessionId) continue;
                    process.Kill();
                    process.WaitForExit(3000);
                }
            }
            foreach (var process in Process.GetProcessesByName("PowerToys.PowerLauncher")) using (process) {
                if (process.SessionId == Process.GetCurrentProcess().SessionId) { process.Kill(); process.WaitForExit(3000); }
            }
            System.Threading.Thread.Sleep(800);
            Process.Start(new ProcessStartInfo(runner) { UseShellExecute = true, WindowStyle = ProcessWindowStyle.Hidden });
            MessageBox.Show("设置已保存。", Text);
        }
        catch (Exception error) { MessageBox.Show(error.Message, Text); }
    }
}

internal sealed class ToggleSwitch : Control {
    private bool selected;
    public event EventHandler CheckedChanged;
    public bool Checked {
        get { return selected; }
        set { if (selected == value) return; selected = value; Invalidate(); AccessibilityNotifyClients(AccessibleEvents.StateChange, -1); if (CheckedChanged != null) CheckedChanged(this, EventArgs.Empty); }
    }
    public ToggleSwitch() {
        Cursor = Cursors.Hand; TabStop = true; AutoSize = true; AccessibleRole = AccessibleRole.CheckButton;
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
        Size = GetPreferredSize(Size.Empty);
    }
    public override Size GetPreferredSize(Size proposedSize) { int h = Math.Max(32, Font.Height * 2); return new Size(h * 2, h); }
    protected override void OnFontChanged(EventArgs e) { base.OnFontChanged(e); if (AutoSize) Size = GetPreferredSize(Size.Empty); }
    protected override void OnClick(EventArgs e) { Focus(); Checked = !Checked; base.OnClick(e); }
    protected override void OnKeyDown(KeyEventArgs e) { if (e.KeyCode == Keys.Space) { e.Handled = true; e.SuppressKeyPress = true; } base.OnKeyDown(e); }
    protected override void OnKeyUp(KeyEventArgs e) { if (e.KeyCode == Keys.Space) { Checked = !Checked; e.Handled = true; } base.OnKeyUp(e); }
    protected override void OnGotFocus(EventArgs e) { base.OnGotFocus(e); Invalidate(); }
    protected override void OnLostFocus(EventArgs e) { base.OnLostFocus(e); Invalidate(); }
    protected override AccessibleObject CreateAccessibilityInstance() { return new SwitchAccessibility(this); }
    private sealed class SwitchAccessibility : ControlAccessibleObject {
        private readonly ToggleSwitch owner;
        public SwitchAccessibility(ToggleSwitch control) : base(control) { owner = control; }
        public override AccessibleStates State { get { return base.State | (owner.Checked ? AccessibleStates.Checked : AccessibleStates.None); } }
        public override string DefaultAction { get { return "切换"; } }
        public override void DoDefaultAction() { owner.Checked = !owner.Checked; }
    }
    protected override void OnPaint(PaintEventArgs e) {
        e.Graphics.Clear(Parent == null ? BackColor : Parent.BackColor);
        e.Graphics.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
        float border = Math.Max(2, Height * 0.08f);
        float h = Height - border * 2, x = border, y = border, w = Width - border * 2;
        using (var path = new System.Drawing.Drawing2D.GraphicsPath()) {
            path.AddArc(x,y,h,h,90,180); path.AddArc(x+w-h,y,h,h,270,180); path.CloseFigure();
            using (var brush = new SolidBrush(Checked ? Color.FromArgb(64,158,255) : Color.FromArgb(93,98,108))) e.Graphics.FillPath(brush,path);
        }
        float pad = h * 0.12f;
        using (var knob = new SolidBrush(Color.White)) e.Graphics.FillEllipse(knob, Checked ? x+w-h+pad : x+pad,y+pad,h-pad*2,h-pad*2);
        if (Focused && ShowFocusCues) using (var pen = new Pen(Color.FromArgb(160, 200, 255), Math.Max(1, border / 2))) {
            e.Graphics.DrawRectangle(pen, 1, 1, Width - 3, Height - 3);
        }
    }
}
