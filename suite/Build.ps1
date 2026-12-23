[CmdletBinding()]
param(
    [string]$PowerToysPath = (Join-Path $env:LOCALAPPDATA 'PowerToys'),
    [string]$OutputPath = (Join-Path $PSScriptRoot 'out')
)
$ErrorActionPreference = 'Stop'
$source = Join-Path $PSScriptRoot 'Boss'
$csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
$names = @('System.Private.CoreLib','System.Runtime','System.Collections','System.Diagnostics.Process','System.ComponentModel.Primitives','System.Private.Uri','System.Threading','System.Threading.Thread','System.Threading.ThreadPool','System.IO.FileSystem','System.IO.FileSystem.Watcher','System.Runtime.InteropServices','UIAutomationClient','UIAutomationTypes','WindowsBase','Wox.Plugin')
$refs = @($names | ForEach-Object {
    $path = Join-Path $PowerToysPath ($_ + '.dll')
    if (!(Test-Path -LiteralPath $path)) { throw "Missing PowerToys reference $path" }
    '/r:' + $path
})
New-Item -ItemType Directory -Path $OutputPath -Force | Out-Null
$settingsDir = Join-Path $source 'Features\Settings'
$windowDir = Join-Path $source 'Features\Windows'
$files = @((Join-Path $source 'Boss.cs')) + @(Get-ChildItem -LiteralPath (Join-Path $source 'Features') -Filter '*.cs' -File -Recurse | Where-Object { $_.DirectoryName -ne $settingsDir } | ForEach-Object { $_.FullName })
& $csc /nologo /noconfig /nostdlib /codepage:65001 /target:library /optimize+ ('/out:' + (Join-Path $OutputPath 'BossRun.dll')) @refs @files
if ($LASTEXITCODE) { throw 'Boss plugin build failed' }
Get-ChildItem -LiteralPath $source -File | Where-Object { $_.Extension -in @('.txt','.flag','.json','.png','.ini') } | Copy-Item -Destination $OutputPath -Force
$settingsCompiler = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
& $settingsCompiler /nologo /codepage:65001 /target:winexe /r:System.Web.Extensions.dll /r:System.Windows.Forms.dll /r:System.Drawing.dll /r:Accessibility.dll ('/win32manifest:' + (Join-Path $settingsDir 'BossSettings.manifest')) ('/out:' + (Join-Path $OutputPath 'BossSettings.exe')) (Join-Path $settingsDir 'BossSettings.cs') (Join-Path $windowDir 'MinimizeShortcutConfig.cs')
if ($LASTEXITCODE) { throw 'Boss settings build failed' }
$wpf = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\WPF'
& $settingsCompiler /nologo /codepage:65001 /target:winexe /optimize+ ('/r:' + (Join-Path $wpf 'UIAutomationClient.dll')) ('/r:' + (Join-Path $wpf 'UIAutomationTypes.dll')) ('/r:' + (Join-Path $wpf 'WindowsBase.dll')) ('/out:' + (Join-Path $OutputPath 'Boss.exe')) (Join-Path $source 'Boss.cs') (Join-Path $source 'Features\AppLaunch.cs')
if ($LASTEXITCODE) { throw 'Boss custom application runner build failed' }
Write-Output "Built to $OutputPath"
