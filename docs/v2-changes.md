# PowerToys Boss & Ask 2.0.0

## 新增与调整

- 将原来分散的老板键整合到自定义 Boss。Alt+E/X/C/F 对应 Codex、Telegram、手机连接、UU远程。
- 增加 WorkBuddy、QQ、微信、QQ音乐的冷启动；应用启动后释放对应热键。
- 增加 Alt+F2/F3 音量长按、Ctrl+Alt+S 窗口逐个最小化和循环恢复、Ctrl+Alt+D 恢复与最大化切换。
- 增加日语平假名辅助和可选小组件空闲清理。清理默认关闭，开启后会结束已核实的小组件进程。
- Ask Codex / WorkBuddy 保留草稿填入。2.0 安装包不再包含 Ask DeepSeek，旧源码仍保留。

## 修复与改进

- 改进被其他窗口遮挡时的前置判断，隐藏与恢复尽量使用原窗口。字母键松开即可触发。
- 过滤 Telegram 通知窗口，移除基于 DWM 隐藏判断的自动重启兜底。
- Codex 恢复后尝试直接聚焦输入框，避免模拟输入快捷键导致的部分输入问题。
- Boss 设置支持开关和滚动布局，应用路径可通过 apps.ini 配置。
- 安装器支持备份与冲突检查，可选合并 Keyboard Manager 映射。

## English

The integrated Boss adds UU Remote, launch-only shortcuts, repeat volume controls, window cycling and maximize/restore, Japanese input assistance and optional Widgets cleanup. Ask Codex and Ask WorkBuddy prepare drafts without sending. Ask DeepSeek is excluded from the bundle.

Foreground recovery and Telegram notification filtering were refined. The DWM-based automatic Telegram relaunch fallback was removed. Codex editor focus is best effort. The settings UI is scrollable and app paths are configurable. Installation supports backups and conflict checks.

## Download and installation

Download **PowerToys-Boss-Ask-2.0.0-win-x64.zip** and **SHA256SUMS.txt** below. Restore hidden windows, quit PowerToys and run Install.ps1 in the extracted folder. Read the bundled Chinese or English guide before replacing an existing installation. Remove legacy standalone boss plugins first.

Built against PowerToys 0.103.3551.0 on Windows x64. Compilation, contract tests and isolated installer checks passed. Real window, game and IME behavior needs validation on each machine. Windows foreground rules and application updates can affect behavior.
