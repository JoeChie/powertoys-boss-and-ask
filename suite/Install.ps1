[CmdletBinding()]
param(
    [ValidateSet('Boss','AskCodex','AskWorkBuddy')][string[]]$Components = @('Boss','AskCodex','AskWorkBuddy'),
    [switch]$Replace
)
$ErrorActionPreference='Stop'
if (Get-Process -Name PowerToys.PowerLauncher -ErrorAction SilentlyContinue) {
    throw 'Exit PowerToys from the system tray before installing.'
}
$source=Join-Path $PSScriptRoot 'plugins'
$destRoot=Join-Path $env:LOCALAPPDATA 'Microsoft\PowerToys\PowerToys Run\Plugins'
$backupRoot=Join-Path $env:LOCALAPPDATA ('PowerToysCommunity\Backups\v0.2-'+(Get-Date -Format 'yyyyMMdd-HHmmss-fff'))
$legacy=@('BossCodex','BossTelegram','BossPhoneLink','BossDeepSeek')
if ('Boss' -in $Components) {
    foreach ($name in $legacy) {
        if (Test-Path -LiteralPath (Join-Path $destRoot $name)) {
            throw "Legacy $name is installed. Restore its window, quit PowerToys and uninstall that old boss plugin first."
        }
    }
}
foreach ($name in $Components) {
    $manifest=Join-Path $source "$name\plugin.json"
    if (!(Test-Path -LiteralPath $manifest)) { throw "Missing package: $name" }
    $id=(Get-Content -Raw -LiteralPath $manifest | ConvertFrom-Json).ID
    if (Test-Path -LiteralPath $destRoot) {
        foreach ($dir in Get-ChildItem -LiteralPath $destRoot -Directory) {
            $other=Join-Path $dir.FullName 'plugin.json'
            if ((Test-Path -LiteralPath $other) -and $dir.Name -ne $name -and
                (Get-Content -Raw -LiteralPath $other | ConvertFrom-Json).ID -eq $id) {
                throw "Plugin ID already installed in $($dir.Name). Resolve the duplicate first."
            }
        }
    }
    if ((Test-Path -LiteralPath (Join-Path $destRoot $name)) -and !$Replace) {
        throw "$name already exists. Use -Replace to back it up and replace it."
    }
}
New-Item -ItemType Directory -Path $destRoot -Force | Out-Null
foreach ($name in $Components) {
    $dest=Join-Path $destRoot $name
    $backup=Join-Path $backupRoot $name
    $hadOld=Test-Path -LiteralPath $dest
    if ($hadOld) {
        New-Item -ItemType Directory -Path $backupRoot -Force | Out-Null
        Move-Item -LiteralPath $dest -Destination $backup
        Write-Output "Backup: $backup"
    }
    try {
        Copy-Item -LiteralPath (Join-Path $source $name) -Destination $dest -Recurse
        if ($hadOld) {
            $keep=if ($name -eq 'Boss') {'apps.ini'} else {'settings.ini'}
            if (Test-Path -LiteralPath (Join-Path $backup $keep)) {
                Copy-Item -LiteralPath (Join-Path $backup $keep) -Destination (Join-Path $dest $keep) -Force
            }
        }
        Write-Output "Installed: $name"
    } catch {
        if (Test-Path -LiteralPath $dest) {
            $partial=Join-Path $backupRoot ($name+'-partial')
            New-Item -ItemType Directory -Path $backupRoot -Force | Out-Null
            Move-Item -LiteralPath $dest -Destination $partial
        }
        if ($hadOld) { Move-Item -LiteralPath $backup -Destination $dest }
        throw
    }
}
Write-Output 'Restart PowerToys and enable the installed plugins in PowerToys Run. Boss hotkey defaults replace old settings on upgrade; backups are listed above.'
