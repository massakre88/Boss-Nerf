param([Parameter(Mandatory=$true)][string]$ConfigPath)
$ErrorActionPreference = 'Stop'
$target = (Resolve-Path -LiteralPath $ConfigPath).Path
$template = Get-Content -Raw -LiteralPath (Join-Path $PSScriptRoot 'SPT_Runtime\user\mods\BossNerf\config.json') | ConvertFrom-Json
$config = Get-Content -Raw -LiteralPath $target | ConvertFrom-Json
if ($null -eq $config.roles -or $null -eq $config.enabled) { throw 'Config inválido: falta roles ou enabled.' }
if ($config.PSObject.Properties['schemaVersion'] -and $config.schemaVersion -ne 1 -and $config.schemaVersion -ne 2) { throw 'schemaVersion desconhecido.' }
$backup = "$target.backup-$(Get-Date -Format 'yyyyMMdd-HHmmssfff')"
Copy-Item -LiteralPath $target -Destination $backup
foreach ($role in @('bosspovadyr','followerpovadyr','followerpovadyrphantom')) {
    if (-not $config.roles.PSObject.Properties[$role]) {
        $config.roles | Add-Member -NotePropertyName $role -NotePropertyValue $template.roles.PSObject.Properties[$role].Value
    }
}
$config | Add-Member -NotePropertyName schemaVersion -NotePropertyValue 2 -Force
$encoded = $config | ConvertTo-Json -Depth 20
[System.IO.File]::WriteAllText($target, $encoded + [Environment]::NewLine, [System.Text.UTF8Encoding]::new($false))
Write-Host "Config atualizado. Backup: $backup"
