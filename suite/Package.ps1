[CmdletBinding()]
param([string]$PowerToysPath=(Join-Path $env:LOCALAPPDATA 'PowerToys'),[string]$StagingPath)
$ErrorActionPreference='Stop'
$root=Split-Path $PSScriptRoot -Parent
& (Join-Path $PSScriptRoot 'Build.ps1') -PowerToysPath $PowerToysPath
& (Join-Path $root 'scripts\Build.ps1') -PowerToysPath $PowerToysPath
$stage=if($StagingPath){$StagingPath}else{Join-Path $PSScriptRoot 'staging\PowerToys-Boss-Ask-0.2.0'}
$release=Join-Path $PSScriptRoot 'release'
if (Test-Path -LiteralPath $stage) { throw 'Staging already exists; use a fresh staging directory.' }
New-Item -ItemType Directory -Path (Join-Path $stage 'plugins') -Force | Out-Null
$bossDest=Join-Path $stage 'plugins\Boss'
New-Item -ItemType Directory -Path $bossDest | Out-Null
foreach ($name in @('BossRun.dll','Boss.exe','BossSettings.exe')) {
    Copy-Item -LiteralPath (Join-Path $PSScriptRoot "out\$name") -Destination $bossDest
}
Get-ChildItem -LiteralPath (Join-Path $PSScriptRoot 'Boss') -File | Where-Object { $_.Extension -in @('.txt','.flag','.json','.png','.ini') } | ForEach-Object {
    Copy-Item -LiteralPath (Join-Path $PSScriptRoot ('out\'+$_.Name)) -Destination $bossDest
}
foreach ($name in @('AskCodex','AskWorkBuddy')) {
    $dest=Join-Path $stage "plugins\$name"
    New-Item -ItemType Directory -Path $dest | Out-Null
    foreach ($file in @('plugin.json','settings.ini','icon.png',($name+'.dll'))) {
        Copy-Item -LiteralPath (Join-Path $root "out\$name\$file") -Destination $dest
    }
}
Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'Install.ps1') -Destination $stage
Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'Install-KeyboardMappings.ps1') -Destination $stage
Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'keyboard-manager.selected.json') -Destination $stage
Copy-Item -LiteralPath (Join-Path $root 'LICENSE') -Destination $stage
Copy-Item -LiteralPath (Join-Path $root 'docs\v0.2-install.zh-CN.md') -Destination (Join-Path $stage 'README.zh-CN.md')
Copy-Item -LiteralPath (Join-Path $root 'docs\v0.2-install.en.md') -Destination (Join-Path $stage 'README.md')
New-Item -ItemType Directory -Path $release -Force | Out-Null
$zip=Join-Path $release 'PowerToys-Boss-Ask-0.2.0-win-x64.zip'
if (Test-Path -LiteralPath $zip) { throw 'Release archive already exists.' }
Compress-Archive -Path (Join-Path $stage '*') -DestinationPath $zip -CompressionLevel Optimal
((Get-FileHash -LiteralPath $zip -Algorithm SHA256).Hash.ToLowerInvariant()+'  '+[IO.Path]::GetFileName($zip)) | Set-Content -LiteralPath (Join-Path $release 'SHA256SUMS.txt') -Encoding ascii
Write-Output $zip
