[CmdletBinding(SupportsShouldProcess=$true)]
param([switch]$Apply)
$ErrorActionPreference='Stop'
$profile=Join-Path $env:LOCALAPPDATA 'Microsoft\PowerToys\Keyboard Manager\default.json'
$selected=Get-Content -Raw -LiteralPath (Join-Path $PSScriptRoot 'keyboard-manager.selected.json') | ConvertFrom-Json
if (Test-Path -LiteralPath $profile) {
    $config=Get-Content -Raw -LiteralPath $profile | ConvertFrom-Json
} else {
    $config='{"remapKeys":{"inProcess":[]},"remapKeysToText":{"inProcess":[]},"remapShortcuts":{"global":[],"appSpecific":[]},"remapShortcutsToText":{"global":[],"appSpecific":[]}}' | ConvertFrom-Json
}
$pending=@()
foreach ($scope in @('global','appSpecific')) {
    foreach ($rule in @($selected.remapShortcuts.$scope)) {
        $matches=@()
        foreach ($section in @('remapShortcuts','remapShortcutsToText')) {
            foreach ($where in @('global','appSpecific')) {
                foreach ($existing in @($config.$section.$where)) {
                    if ($null -ne $existing -and $existing.originalKeys -eq $rule.originalKeys) {
                        if ($scope -eq 'appSpecific' -and $where -eq 'appSpecific' -and $existing.targetApp -ne $rule.targetApp) { continue }
                        $matches+= $existing
                    }
                }
            }
        }
        if ($matches.Count) {
            $same=@($matches | Where-Object {
                $_.newRemapKeys -eq $rule.newRemapKeys -and
                [string]$_.targetApp -eq [string]$rule.targetApp
            })
            if ($same.Count -ne $matches.Count) { throw "Conflicting mapping for keys $($rule.originalKeys). Resolve it in Keyboard Manager first." }
            Write-Output "Already present: $($rule.originalKeys)"
        } else {
            $pending+= [pscustomobject]@{ Scope=$scope; Rule=$rule }
            Write-Output "Proposed: $($rule.originalKeys) -> $($rule.newRemapKeys) ($scope)"
        }
    }
}
if (!$Apply) { Write-Output 'Preview only. Quit PowerToys and use -Apply to merge.'; return }
if (Get-Process -Name PowerToys,PowerToys.PowerLauncher,PowerToys.KeyboardManagerEngine -ErrorAction SilentlyContinue) {
    throw 'Quit PowerToys before applying mappings.'
}
if (!$pending.Count) { return }
if ($PSCmdlet.ShouldProcess($profile,'Merge selected PowerToys keyboard mappings')) {
    New-Item -ItemType Directory -Path (Split-Path $profile -Parent) -Force | Out-Null
    if (Test-Path -LiteralPath $profile) {
        $backup=$profile+'.backup-'+(Get-Date -Format 'yyyyMMdd-HHmmss-fff')
        Copy-Item -LiteralPath $profile -Destination $backup
        Write-Output "Backup: $backup"
    }
    foreach ($item in $pending) {
        $scope=$item.Scope
        $config.remapShortcuts.$scope=@($config.remapShortcuts.$scope)+@($item.Rule) | Where-Object { $null -ne $_ }
        $config.remapShortcuts.$scope=@($config.remapShortcuts.$scope)
    }
    $temp=$profile+'.boss-pending'
    [IO.File]::WriteAllText($temp,($config | ConvertTo-Json -Depth 100),[Text.UTF8Encoding]::new($false))
    if (Test-Path -LiteralPath $profile) { [IO.File]::Replace($temp,$profile,$backup) } else { [IO.File]::Move($temp,$profile) }
    Write-Output 'Mappings merged. Restart PowerToys.'
}
