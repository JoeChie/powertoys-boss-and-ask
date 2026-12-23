# PowerToys Boss & Ask 0.2

[English](README.md) · [中文安装与更新说明](docs/v0.2-install.zh-CN.md) · [下载 0.2](https://github.com/JoeChie/powertoys-boss-and-ask/releases/tag/v0.2.0)

面向 Windows 的 PowerToys Run 社区扩展。综合 Boss 管理应用热键、窗口、音量和日语输入。独立 Ask 插件将问题填入 Codex 或 WorkBuddy 草稿，由你确认发送。

| 功能 | 默认快捷键 |
| --- | --- |
| 应用显隐与前置 | Alt+E Codex、Alt+X Telegram、Alt+C 手机连接、Alt+F UU远程 |
| 仅冷启动 | Alt+R WorkBuddy、Alt+Q QQ、Alt+W 微信、Alt+F1 QQ音乐 |
| 音量 | Alt+F2 / F3，长按连续调节 |
| 窗口 | Ctrl+Alt+S 逐个最小化与恢复，Ctrl+Alt+D 恢复与最大化切换 |
| 输入 | 日语平假名；可选小组件后台清理 |
| 提问 | Alt+Space 输入问题，选择问问 Codex / WorkBuddy，关键词 gpt / wb |

从 Release 下载 ZIP 和校验文件。安装和旧版升级步骤见 [中文说明](docs/v0.2-install.zh-CN.md)。

源码位于 [suite](suite/Build.ps1) 和 [src](src/)。旧版独立 Boss 与问问 DeepSeek 源码仍保留供研究，使用综合 Boss 时请勿同时启用旧版 Boss。历史说明见 [0.1 中文说明](docs/README-v0.1.zh-CN.md)。

构建需要 Windows x64、.NET Framework C# 编译器及匹配的 PowerToys 程序集：

    .\suite\Build.ps1 -PowerToysPath 'C:\path\to\PowerToys'

从干净的暂存目录制作安装包：

    .\suite\Package.ps1 -PowerToysPath 'C:\path\to\PowerToys'

本项目为社区扩展，与 PowerToys 官方项目无关联。
