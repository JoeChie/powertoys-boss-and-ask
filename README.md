# PowerToys Boss & Ask 0.2

[English installation guide](docs/v0.2-install.en.md) · [中文安装与更新说明](docs/v0.2-install.zh-CN.md) · [Download 0.2](https://github.com/JoeChie/powertoys-boss-and-ask/releases/tag/v0.2.0)

A Windows PowerToys Run community plugin suite. The integrated Boss plugin manages application shortcuts, window actions, volume and Japanese input. Separate Ask plugins prepare drafts in Codex and WorkBuddy. Nothing is sent automatically.

## Included

| Component | Default |
| --- | --- |
| Boss | Alt+E Codex, Alt+X Telegram, Alt+C Phone Link, Alt+F UU Remote |
| Launch only | Alt+R WorkBuddy, Alt+Q QQ, Alt+W WeChat, Alt+F1 QQ Music |
| Volume | Alt+F2 / F3, hold to repeat |
| Windows | Ctrl+Alt+S minimize cycle, Ctrl+Alt+D restore / maximize / window |
| Input | Japanese Hiragana helper; optional Widgets idle cleanup |
| Ask Codex / WorkBuddy | Alt+Space, type a question and choose the result; keywords gpt / wb |

Download the ZIP and SHA256SUMS.txt from the release. See the installation guides before upgrading. Optional Keyboard Manager mappings are installed separately.

## Source

The integrated implementation lives in [suite](suite/Build.ps1). Ask sources live in [src](src/). The older independent boss plugins and Ask DeepSeek source remain available for reference. Do not enable old boss plugins alongside the integrated Boss.

Build on Windows x64 with the .NET Framework C# compiler and matching PowerToys assemblies:

    .\suite\Build.ps1 -PowerToysPath 'C:\path\to\PowerToys'

To build the downloadable bundle from a fresh staging directory:

    .\suite\Package.ps1 -PowerToysPath 'C:\path\to\PowerToys'

See [the original 0.1 guide](docs/README-v0.1.en.md) for the legacy packages. This is a community project, not an official PowerToys utility.
