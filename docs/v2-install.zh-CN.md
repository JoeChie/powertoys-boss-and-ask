# 2.0 安装与更新

[English](v2-install.en.md) · [Release](https://github.com/JoeChie/powertoys-boss-and-ask/releases/tag/v2.0.0)

## 安装

1. 安装 Windows x64 版 PowerToys，启用 PowerToys Run。构建时使用 PowerToys 0.103.3551.0 的程序集，其他版本需要验证兼容性。
2. 下载 PowerToys-Boss-Ask-2.0.0-win-x64.zip，按 SHA256SUMS.txt 核对校验值，解压到普通目录。
3. 先恢复所有已隐藏的窗口，再从托盘退出 PowerToys。若装过 0.1 独立 Boss，先卸载这些 Boss 插件，避免抢占热键。
4. 在解压目录运行下列命令。默认安装 Boss、AskCodex、AskWorkBuddy，也可用 -Components 选择其中几个。

       .\Install.ps1

   如果已有同名插件，安装器会停止。确认要替换时使用 .\Install.ps1 -Replace。旧目录会备份到 %LOCALAPPDATA%\PowerToysCommunity\Backups。替换 Boss 会恢复 2.0 默认热键并保留旧 apps.ini；Ask 保留原 settings.ini。请先检查备份中的自定义配置。
5. 重启 PowerToys，在 PowerToys Run 的插件设置中启用所需插件。通过 Alt+Space 输入 boss 打开 Boss 设置。该界面是 Run 插件提供的设置窗口。
6. 如果冷启动找不到应用，在 %LOCALAPPDATA%\Microsoft\PowerToys\PowerToys Run\Plugins\Boss\apps.ini 填写对应的绝对 .exe 或 .lnk 路径。支持环境变量。留空时尝试查找唯一同名开始菜单快捷方式。Codex 和手机连接使用可配置的 AppId。Ask 插件的路径在各自 settings.ini 中。

PowerShell 拒绝执行时，请先阅读脚本，并按电脑的执行策略决定是否仅对该脚本放行。无需更改系统级策略。

## 使用和注意

* Boss 默认 Alt+E / X / C / F 分别对应 Codex、Telegram、手机连接、UU远程。目标在前台且可交互时收起；被挡住、最小化或隐藏时尝试前置；未启动时启动。松开字母键即可触发。窗口识别和前台检测为尽力判断，应用版本和权限可能影响结果。
* Alt+R / Q / W / F1 分别冷启动 WorkBuddy、QQ、微信、QQ音乐。运行后释放这些热键，让应用自行处理。
* Alt+F2 / F3 调音量，长按重复。Ctrl+Alt+S 逐窗收起，桌面状态下再次按键尝试恢复本轮窗口。Ctrl+Alt+D 优先恢复刚由 S 收起的窗口，否则切换最大化和窗口化。
* 日语辅助仅处理日语布局，允许在同一窗口手动切回 A。浏览器输入控件兼容性仍需实际测试。可在 Boss 中关闭。
* 小组件后台清理默认关闭。开启后，辅助会在确认面板不可见且空闲时结束已核实的 Windows 小组件进程。切换后需重启 PowerToys。若小组件行为异常请关闭此项。
* Alt+Space 输入问题，选择问问 Codex 或 WorkBuddy。也可输入 gpt 或 wb。插件填写草稿，不发送。WorkBuddy 的协议接口和 Codex 的 URI 依赖应用版本。
* 可选映射先运行 .\Install-KeyboardMappings.ps1 查看，再在退出 PowerToys 后运行 .\Install-KeyboardMappings.ps1 -Apply 合并。会备份现有配置，发现冲突会停止。映射包括 Ctrl+物理 OEM3 键系列、Win+Q 到 Win+N，以及 Firefox 的 Shift+Space 到 PageUp。Win+W 保持系统行为。键盘布局会影响 OEM3 的显示字符。
* 游戏或高权限应用可能受 Windows 权限和反作弊限制。不要为热键关闭安全保护。若应用以管理员运行，权限不一致可能导致映射失效。

## 相比 0.1 的增补和调整

* 四个独立老板键整合为 Boss，增加 UU远程、冷启动、音量长按、窗口管理、日语辅助和可选小组件清理。
* 改进前台、遮挡、隐藏和冷启动判断；过滤 Telegram 通知窗口。取消根据 DWM 隐藏异常自动重启 Telegram 的兜底。
* 针对 Codex 尝试直接聚焦输入框，处理 Alt 释放时机。聊天滚动位置仍取决于 Codex 客户端。
* 使用 PowerToys Run 内部热键和键盘钩子，减少独立常驻程序。设置界面增加开关和可滚动布局。
* 新增应用路径配置、安装备份、旧插件冲突检查和可选键位合并。2.0 安装包不包含问问 DeepSeek；旧源码仍保留。

卸载时先恢复隐藏窗口并退出 PowerToys，再删除 Plugins 下对应的 Boss、AskCodex、AskWorkBuddy 目录。备份可手动恢复。可选 Keyboard Manager 映射需在其设置中单独撤销。

构建和自动测试通过。实际窗口前置、游戏热键、输入法和不同应用版本需要在目标电脑复测。日志保存在本机插件目录，分享前请检查隐私。
