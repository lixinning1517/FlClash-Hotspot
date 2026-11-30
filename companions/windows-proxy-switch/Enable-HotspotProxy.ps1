[CmdletBinding()]
param([switch]$SessionOnly)

$ErrorActionPreference = 'Stop'
$source = Join-Path $PSScriptRoot 'ProxySwitch.exe'
$installDir = Join-Path ([Environment]::GetFolderPath('LocalApplicationData')) 'Programs\ProxySwitch'
$installed = Join-Path $installDir 'ProxySwitch.exe'
$null = New-Item -Path $installDir -ItemType Directory -Force
$hash = (Get-FileHash -LiteralPath $source).Hash
if (!(Test-Path -LiteralPath $installed) -or (Get-FileHash -LiteralPath $installed).Hash -ne $hash) {
    Copy-Item -LiteralPath $source -Destination $installed -Force
}
$arguments = @('--watch')
if (!$SessionOnly) { $arguments += '--run-at-login' }
Start-Process -FilePath $installed -ArgumentList $arguments -WindowStyle Hidden
