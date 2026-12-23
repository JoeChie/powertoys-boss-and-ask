# 2.0 installation and changes

[中文](v2-install.zh-CN.md) · [Release](https://github.com/JoeChie/powertoys-boss-and-ask/releases/tag/v2.0.0)

Install PowerToys Run on Windows x64. This bundle was built against PowerToys 0.103.3551.0; other versions need validation. Download and extract the release ZIP, and compare its SHA-256 with SHA256SUMS.txt.

Restore hidden windows and exit PowerToys from its tray menu. Remove the old 0.1 boss plugins first to avoid competing hotkeys. In the extracted folder run:

    .\Install.ps1

Use -Components Boss,AskCodex,AskWorkBuddy to select components. If replacing existing plugins, explicitly use -Replace. Old directories are moved to %LOCALAPPDATA%\PowerToysCommunity\Backups. Boss hotkeys reset to 2.0 defaults on replacement; apps.ini is retained. Ask settings.ini is retained. Restart PowerToys and enable the plugins in PowerToys Run settings.

Open Boss settings with Alt+Space then boss. If cold launch cannot locate an app, set its absolute .exe or .lnk in the installed Boss/apps.ini. Blank paths try a unique matching Start-menu shortcut. Packaged app IDs are configurable there. Ask plugins use their own settings.ini for AppPath and AppId.

Default shortcuts are Alt+E/X/C/F for Codex, Telegram, Phone Link and UU Remote. Alt+R/Q/W/F1 launch WorkBuddy, QQ, WeChat and QQ Music only when not running. Alt+F2/F3 adjust volume with repeat. Ctrl+Alt+S cycles minimizing windows and restores the cycle at the desktop. Ctrl+Alt+D restores the last minimized window or toggles maximize/windowed state. Alt+Space offers Ask Codex and Ask WorkBuddy, also available with gpt and wb. Drafts require your confirmation to send.

The Japanese helper can be switched off. Optional Widgets cleanup is off by default. When enabled it terminates verified Windows Widgets processes after idle time; restart PowerToys after changing it. Test input and window behavior on your machine. Windows foreground restrictions, application versions and privilege boundaries can affect shortcuts. Do not disable anti-cheat protections.

Optional Keyboard Manager mappings can be previewed with .\Install-KeyboardMappings.ps1 and merged with -Apply after quitting PowerToys. Conflicts stop the merge and existing settings are backed up. These mappings include Ctrl+OEM3 variants, Win+Q to Win+N and Firefox Shift+Space to PageUp. Win+W remains native.

## Changes from 0.1

The integrated Boss adds UU Remote, launch-only shortcuts, repeat volume controls, window cycling and maximize/restore, Japanese input assistance and optional Widgets cleanup. Foreground and hidden-window handling was refined, Telegram notification windows are filtered, and the DWM-based automatic Telegram relaunch fallback was removed. Codex uses best-effort direct editor focus after Alt release. The settings window supports switches and scrolling. The bundle adds configurable app paths, backup and conflict checks. Ask DeepSeek is excluded from the 2.0 bundle; its old source remains available.

To uninstall, restore hidden windows, quit PowerToys and remove the corresponding Boss, AskCodex and AskWorkBuddy plugin folders. Undo optional mappings separately in Keyboard Manager. Logs stay in the local plugin folder; review them before sharing.

Build and automated checks do not verify real-window interaction on every machine. Test foreground restoration, games and IME behavior on the target computer.
