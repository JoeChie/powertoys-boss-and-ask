using System;
using System.IO;
internal sealed class MinimizeShortcutConfig {
    public bool Enabled=true;
    public int Modifiers=3, Key=68;
    public static MinimizeShortcutConfig Read(string path) {
        if(!File.Exists(path)) return new MinimizeShortcutConfig();
        string[] parts=File.ReadAllText(path).Trim().Split(';');int enabled,mods,key;
        if(parts.Length!=3 || !int.TryParse(parts[0],out enabled) || !int.TryParse(parts[1],out mods) || !int.TryParse(parts[2],out key) || (enabled!=0 && enabled!=1) || mods<1 || mods>15 || key<65 || key>90)throw new InvalidDataException("最小化快捷键配置无效，请在 Boss 中重新保存。");
        return new MinimizeShortcutConfig {Enabled=enabled==1,Modifiers=mods,Key=key};
    }
    public string Serialize(){return (Enabled?"1":"0")+";"+Modifiers+";"+Key;}
    public string Display(){return ((Modifiers&2)!=0?"Ctrl+":"")+((Modifiers&1)!=0?"Alt+":"")+((Modifiers&4)!=0?"Shift+":"")+((Modifiers&8)!=0?"Win+":"")+(char)Key;}
}